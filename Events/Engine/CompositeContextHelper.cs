using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal static class CompositeContextHelper
    {
        public static bool IsMounted()
        {
            TransportManager tm = GameManager.Instance?.TransportManager;
            if (tm == null)
                return false;

            TransportModes mode = tm.TransportMode;
            return mode == TransportModes.Horse || mode == TransportModes.Cart;
        }

        public static bool IsOnShip()
        {
            TransportManager tm = GameManager.Instance?.TransportManager;
            if (tm == null)
                return false;

            return tm.TransportMode == TransportModes.Ship || tm.IsOnShip();
        }

        public static bool IsInWilderness()
        {
            PlayerEnterExit enterExit = GameManager.Instance?.PlayerEnterExit;
            PlayerGPS gps = GameManager.Instance?.PlayerGPS;
            if (enterExit == null || gps == null)
                return false;

            return !enterExit.IsPlayerInside && !gps.IsPlayerInLocationRect && !IsOnShip();
        }

        public static bool IsInDungeon()
        {
            return GameManager.Instance?.PlayerEnterExit?.IsPlayerInsideDungeon ?? false;
        }

        public static bool IsInTownExterior()
        {
            PlayerEnterExit enterExit = GameManager.Instance?.PlayerEnterExit;
            PlayerGPS gps = GameManager.Instance?.PlayerGPS;
            if (enterExit == null || gps == null)
                return false;

            return !enterExit.IsPlayerInside && gps.IsPlayerInLocationRect;
        }

        public static bool IsNight()
        {
            return DaggerfallUnity.Instance?.WorldTime?.Now?.IsNight ?? false;
        }

        public static bool IsWinter()
        {
            DaggerfallDateTime now = DaggerfallUnity.Instance?.WorldTime?.Now;
            return now != null && now.SeasonValue == DaggerfallDateTime.Seasons.Winter;
        }

        public static bool IsFullMoon()
        {
            DaggerfallDateTime now = DaggerfallUnity.Instance?.WorldTime?.Now;
            if (now == null)
                return false;

            return now.MassarLunarPhase == LunarPhases.Full || now.SecundaLunarPhase == LunarPhases.Full;
        }

        public static bool IsHarshWeather()
        {
            WeatherManager wm = GameManager.Instance?.WeatherManager;
            if (wm == null)
                return false;

            return wm.IsRaining || wm.IsStorming || wm.IsSnowing;
        }

        public static bool IsOffRoad()
        {
            PlayerMotor motor = GameManager.Instance?.PlayerMotor;
            return motor != null && !motor.OnExteriorPath;
        }

        public static bool IsUnderwater()
        {
            PlayerEnterExit enterExit = GameManager.Instance?.PlayerEnterExit;
            PlayerMotor motor = GameManager.Instance?.PlayerMotor;
            return (enterExit?.IsPlayerSwimming ?? false) ||
                   (enterExit?.IsPlayerSubmerged ?? false) ||
                   (motor?.IsSwimming ?? false);
        }

        public static bool IsCrouching()
        {
            return GameManager.Instance?.PlayerMotor?.IsCrouching ?? false;
        }

        public static bool IsLowHealth(float thresholdRatio = 0.25f)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || player.MaxHealth <= 0)
                return false;

            return player.CurrentHealth > 0 &&
                   ((float)player.CurrentHealth / player.MaxHealth) <= thresholdRatio;
        }

        public static bool IsUnarmored()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return false;

            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item != null && item.ItemGroup == ItemGroups.Armor && !item.IsShield)
                    return false;
            }
            return true;
        }

        public static bool HasNoLightSource()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return false;

            if (player.LightSource != null)
                return false;

            var effectMgr = GameManager.Instance?.PlayerEffectManager;
            if (effectMgr != null && effectMgr.FindIncumbentEffect<DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects.LightNormal>() != null)
                return false;

            return true;
        }

    }
}
