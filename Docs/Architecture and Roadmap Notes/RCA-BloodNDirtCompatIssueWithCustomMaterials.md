# Root Cause Analysis: Blood N' Dirt Overlay Disappearing When Custom Materials Are Registered

## 1. Summary
Registering **any** custom material in `CustomSkillFramework` (`CustomMaterialRegistry.HasAnyMaterials == true`) caused `Blood N' Dirt`'s `BloodOverlay` quad to detach from active enemies and become stranded at world origin `(0, 0, 0)`.

The root cause was `CustomMaterialEquippedEffectSync.EnsureEnemyEffectManagerInitialized` calling `effMgr.SendMessage("Start", SendMessageOptions.DontRequireReceiver)` on an enemy's `EntityEffectManager` component. In Unity, `Component.SendMessage` broadcasts to **all `MonoBehaviour` components attached to the same `GameObject`**, re-invoking `BloodOverlay.Start()` a second time on the enemy.


## 2. Step-by-Step Execution Chain

1. **The Material Registration Gate (`HasAnyMaterials`):**
   * Every `0.25s`, `InventoryGuildAndBuildingPoller.Poll` calls `CustomMaterialEntityArmorSync.SyncActiveSceneEnemies()`.
   * `SyncActiveSceneEnemies()` exits immediately if `!CustomMaterialRegistry.HasAnyMaterials`.
   * As soon as at least one custom material is registered (`HasAnyMaterials == true`), `SyncActiveSceneEnemies()` iterates active scene enemies (tracking each enemy's `GameObject` instance ID once in `syncedEnemyInstanceIds`) and invokes `SyncEnemyArmorValues(enemy)` -> `CustomMaterialEquippedEffectSync.ApplyEnemyEquippedEffects(enemy)`.

2. **The Broadcast (`effMgr.SendMessage("Start")`):**
   * Inside `ApplyEnemyEquippedEffects(enemy)`, `EnsureEnemyEffectManagerInitialized(enemy, effMgr)` executed:
     ```csharp
     effMgr.SendMessage("Start", SendMessageOptions.DontRequireReceiver);
     ```
   * Because `EntityEffectManager` is attached to the root `DaggerfallEnemy` `GameObject` alongside `Blood N' Dirt`'s `BloodOverlay` component, `SendMessage("Start")` invoked `Start()` on **every** `MonoBehaviour` on that `DaggerfallEnemy` object.

3. **How `BloodOverlay.Start()` Orphaned Its Mesh:**
   * When an enemy originally spawns, Unity runs `BloodOverlay.Start()` once:
     1. It creates a child `GameObject("BloodOverlay")` and assigns `overlay` to its `MeshRenderer`.
     2. It calls `Retarget()`, which resolves `wanted` (`MobileUnitBillboard`'s `MeshRenderer`), sees `target == null != wanted`, assigns `target = wanted`, and parents `overlay.transform` under `target.transform`.
   * When `effMgr.SendMessage("Start")` re-triggered `BloodOverlay.Start()` on the same enemy:
     1. `BloodOverlay.Start()` created a **second** `GameObject("BloodOverlay")` and overwrote `overlay` with it.
     2. `BloodOverlay.Start()` called `Retarget()`.
     3. Inside `Retarget()`, `if (wanted == null || wanted == target) return;` evaluated to `true` because `target` was already assigned from the first `Start()` call.
     4. `Retarget()` returned early **before** calling `overlay.transform.SetParent(target.transform, false)`, leaving the newly created `BloodOverlay` quad unparented at world origin `(0, 0, 0)` while `BloodOverlay.LateUpdate()` continued updating `Damage`, `Dirt`, and `MaterialPropertyBlock` normally on the detached quad.

4. **Why Unregistering Materials Only Fixed Newly Spawned Enemies:**
   * Running `csf_remove_material` sets `CustomMaterialRegistry.HasAnyMaterials` back to `false`.
   * Already-spawned enemies retained their orphaned `BloodOverlay` quad at `(0, 0, 0)`, whereas enemies spawned *after* unregistering were skipped by `SyncActiveSceneEnemies()` and never received the duplicate `Start()` broadcast.


## 3. Diagnostic Confirmation (`[BloodProbe]`)
Inspecting the nearest wounded enemy via `csf_probe_blood` confirmed all state variables on `BloodOverlay` were active while its transform was stranded at world origin:
* `BloodOverlay: enabled=True, bleeds=True, Damage=0.6, Dirt=0.5`
* `overlayRenderer: active=True, enabled=True, verts=4, layer=0`
* `overlayTransform: localPos=(0.0, 0.0, 0.0), lossyScale=(1.0, 1.0, 1.0), boundsCenter=(0.0, 0.0, 0.0)`
* Even forcing `csf_probe_blood red` and `csf_probe_blood unlit` remained invisible on the enemy because `BloodOverlay.overlay` pointed to the unparented quad at `(0, 0, 0)`.


## 4. Resolution & Expected Side Effects

### Code Change (`Materials/State/Equipment/CustomMaterialEquippedEffectSync.cs`)
* Replaced `effMgr.SendMessage(MSG_UNITY_START, SendMessageOptions.DontRequireReceiver)` with a cached `MethodInfo` lookup targeting `typeof(EntityEffectManager).GetMethod("Start", ...)` and invoked `entityEffectStartMethod?.Invoke(effMgr, null)` directly on the `EntityEffectManager` instance.

### Expected Side Effects
* **Positive Compatibility Fixes:** Sibling `MonoBehaviour` components on `DaggerfallEnemy` (`BloodOverlay`, `EnemyMotor`, `EnemyAttack`, `EnemySenses`, `EnemySounds`, `EnemyBlood`, and third-party enemy AI/visual mods) no longer have their `Start()` methods re-invoked mid-combat. Specifically, `EnemyMotor.Start()` no longer resets `IsHostile`, `LastGroundedY`, `originalHeight` (if crouched in a doorway), or overwrites `TakeActionHandler` / `CanCastRangedSpellHandler` / `CanCastTouchSpellHandler` delegates installed by AI mods.
* **Synthetic Test Entity Initialization:** `EntityEffectManager.Start()` (which only subscribes `entityBehaviour.Entity.OnDeath += Entity_OnDeath`) still runs for synthetic/unit-test `EnemyEntity` objects whose `entityBehaviour.Entity` was assigned after `AddComponent<EntityEffectManager>()`.
* **`OnDeath` Idempotency:** On live scene enemies where Unity already ran `EntityEffectManager.Start()`, invoking it directly adds a duplicate `Entity_OnDeath` handler, which is idempotent (`wipeAllBundles = true` and `OnDeath -= Entity_OnDeath`).
