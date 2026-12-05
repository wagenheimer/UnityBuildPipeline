using UnityEngine;

namespace Wagenheimer.BuildPipeline
{
    /// <summary>
    /// One switch that hides every Wagenheimer debug overlay at once.
    /// <para>
    /// Each Wagenheimer package ships its own copy of this class so none of them has to depend on
    /// another; the copies agree only on <see cref="PrefsKey"/> and the
    /// <c>WAGENHEIMER_NO_DEBUG_OVERLAYS</c> scripting define. Package Hub's
    /// <c>Tools &gt; Wagenheimer &gt; Debug Overlays</c> menu sets both.
    /// </para>
    /// <list type="bullet">
    /// <item><see cref="PrefsKey"/> (PlayerPrefs, 1 = hidden): hides overlays live, in the Editor and in
    /// development builds. Overlays re-read it every half second, so it can be flipped mid-Play,
    /// from the menu or from game code through <see cref="SetHidden"/>.</item>
    /// <item><see cref="StripDefine"/>: no overlay is created at all, in the Editor or in builds.</item>
    /// </list>
    /// Each package's own overlay setting still applies; this is an extra "off" on top of it.
    /// </summary>
    public static class DebugOverlayGate
    {
        /// <summary>PlayerPrefs key shared by every Wagenheimer package. 1 hides the overlays.</summary>
        public const string PrefsKey = "Wagenheimer.DebugOverlays.Hidden";

        /// <summary>Scripting define that keeps every Wagenheimer debug overlay from being created.</summary>
        public const string StripDefine = "WAGENHEIMER_NO_DEBUG_OVERLAYS";

        /// <summary>How often, in seconds, the PlayerPrefs value is re-read.</summary>
        public const float PollIntervalSeconds = 0.5f;

        private static bool _cachedHidden;
        private static float _nextPollTime = float.NegativeInfinity;

        /// <summary>True when <see cref="StripDefine"/> is defined: overlays must not be created.</summary>
        public static bool IsStripped
        {
            get
            {
#if WAGENHEIMER_NO_DEBUG_OVERLAYS
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>True when the overlays must not be visible right now.</summary>
        public static bool IsHidden
        {
            get
            {
                if (IsStripped)
                    return true;

                float now = Time.realtimeSinceStartup;
                // The second test catches a clock that restarted (a new Play session without a domain reload).
                if (now >= _nextPollTime || now < _nextPollTime - PollIntervalSeconds)
                    Refresh();

                return _cachedHidden;
            }
        }

        /// <summary>Re-reads the PlayerPrefs value now instead of waiting for the next poll.</summary>
        public static void Refresh()
        {
            _cachedHidden = PlayerPrefs.GetInt(PrefsKey, 0) == 1;
            _nextPollTime = Time.realtimeSinceStartup + PollIntervalSeconds;
        }

        /// <summary>Hides or shows every Wagenheimer debug overlay. Saved in PlayerPrefs.</summary>
        public static void SetHidden(bool hidden)
        {
            if (hidden)
                PlayerPrefs.SetInt(PrefsKey, 1);
            else
                PlayerPrefs.DeleteKey(PrefsKey);

            PlayerPrefs.Save();
            Refresh();
        }
    }
}
