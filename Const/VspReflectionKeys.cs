namespace CustomSkillFramework
{
    /// <summary>
    /// Centralized reflection type names, static property names, and compatibility
    /// setting keys for <c>Viewable Skill Progress</c> integration.
    /// </summary>
    internal static class VspReflectionKeys
    {
        internal const string MOD_NAME_COMPACT = "ViewableSkillProgress";
        internal const string MAIN_TYPE_FULL_NAME = "ViewableSkillProgress.ViewableSkillProgressMain";

        // Notification Properties
        internal const string PROP_SKILL_READY_NOTIFICATIONS = "SkillReadyNotifications";
        internal const string PROP_NOTIFICATION_CHECK_FREQUENCY = "NotificationCheckFrequency";
        internal const string PROP_ALLOW_HUD_TEXT_NOTIFICATION = "AllowHUDTextNotification";
        internal const string PROP_ALLOW_SOUND_NOTIFICATION = "AllowSoundNotification";
        internal const string PROP_NOTIFICATION_SOUND_CLIP = "NotificationSoundClip";
        internal const string PROP_SOUND_CLIP_VOLUME = "SoundClipVolume";
        internal const string PROP_NOTIFICATION_TEXT_TYPE = "NotificationTextType";

        // Progress Bar & Dialog Style Properties
        internal const string PROP_PROGRESS_DISPLAY_TYPE = "ProgressDisplayType";
        internal const string PROP_GOVERN_ATTRIBUTE_TEXT = "GovernAttributeText";
        internal const string PROP_PROGRESS_TEXT_TYPE = "ProgressTextType";
        internal const string PROP_TEXT_WITH_OR_WITHOUT_BRACKETS = "TextWithOrWithoutBrackets";
        internal const string PROP_PROGRESS_TEXT_SCALE = "ProgressTextScale";
        internal const string PROP_PROGRESS_TEXT_COLOR = "ProgressTextColor";
        internal const string PROP_PROGRESS_BAR_POS_X = "ProgressBarPosX";
        internal const string PROP_PROGRESS_BAR_POS_Y = "ProgressBarPosY";
        internal const string PROP_PROGRESS_BAR_WIDTH = "ProgressBarWidth";
        internal const string PROP_PROGRESS_BAR_OUTLINE_COLOR = "ProgressBarOutlineColor";
        internal const string PROP_PROGRESS_BAR_COLOR = "ProgressBarColor";
        internal const string PROP_READY_TO_LEVEL_BAR_COLOR = "ReadyToLevelBarColor";
        internal const string PROP_MASTERED_BAR_COLOR = "MasteredBarColor";
        internal const string PROP_MAXED_BAR_COLOR = "MaxedBarColor";

        // CSF Mod Settings Keys for Two-Column Bar Alignment
        internal const string SETTINGS_SECTION_VSP_COMPAT = "ViewableSkillProgressCompat";
        internal const string SETTINGS_KEY_MISC_BAR_OFFSET_X = "MiscBarOffsetX";
        internal const string SETTINGS_KEY_MISC_BAR_OFFSET_Y = "MiscBarOffsetY";
    }
}
