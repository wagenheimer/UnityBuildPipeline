using System;
using System.Reflection;
using System.Text;
using UnityEngine;
#if WAGENHEIMER_DEBUGKIT
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Wagenheimer.DebugKit;
#endif

namespace Wagenheimer.BuildPipeline
{
#if WAGENHEIMER_DEBUGKIT
    /// <summary>
    /// "Build Pipeline" page of the shared debug overlay (com.wagenheimer.debugkit).
    /// Displays the active Publisher, FullGame status, Package / Bundle Identifier verification,
    /// Store IDs, and Build Numbers in Unity Editor and Development Builds.
    /// </summary>
    public partial class BuildDebugOverlay : DebugModule
    {
        private static readonly Color MismatchColor = new Color(0.65f, 0.22f, 0.20f);
        private static readonly Color MatchColor = new Color(0.15f, 0.55f, 0.28f);

        private Label _publisherLabel;
        private Label _fullGameLabel;
        private Label _cheatModeLabel;
        private Label _demoLabel;
        private Label _languageLabel;
        private Label _achievementsLabel;
        private Label _levelEditorLabel;
        private Label _missingConfigLabel;
        private Label _matchBanner;
        private Label _runningPkgLabel;
        private Label _expectedPkgLabel;
        private Label _gameVersionLabel;
        private Label _versionDateLabel;
        private Label _androidCodeLabel;
        private Label _iosBuildLabel;
        private Label _sceneLabel;
        private Label _resolutionLabel;
        private Label _statusLogLabel;
        private VisualElement _storeList;
        private GameConfig _storesBuiltFor;

        public BuildDebugOverlay()
        {
            toggleKey = KeyCode.F7;
        }

        public override string Title => "Build Pipeline";

        public override string Hint => "Publisher, package ID, versions and store IDs";

        public override int Order => 20;

        public override string Badge
        {
            get
            {
                var cfg = Config;
                if (cfg == null) return "NO CONFIG";
                if (!IsPackageMatch(cfg)) return "MISMATCH";
                return cfg.CheatMode ? "CHEATS" : null;
            }
        }

        public override Color BadgeColor
        {
            get
            {
                var cfg = Config;
                return cfg == null || !IsPackageMatch(cfg) ? DebugUi.Red : DebugUi.Amber;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (DebugKit.DebugKit.IsStripped) return;
            if (!Debug.isDebugBuild && !Application.isEditor)
                return;

            CreateOverlay();
        }

        protected override void BuildContent(VisualElement content)
        {
            BuildPublisherSection(content);
            BuildPackageVerificationSection(content);
            BuildVersionSection(content);
            BuildStoresSection(content);
            BuildSystemSection(content);
            BuildActionsSection(content);
        }

        private void BuildPublisherSection(VisualElement content)
        {
            var card = DebugUi.Card(content, "1. Publisher & SKU Configuration");

            _publisherLabel = DebugUi.Row(card, "Active Publisher");
            _fullGameLabel = DebugUi.Row(card, "FullGame Status");
            _cheatModeLabel = DebugUi.Row(card, "Cheat Mode");
            _demoLabel = DebugUi.Row(card, "Demo Mode");
            _languageLabel = DebugUi.Row(card, "Language");
            _achievementsLabel = DebugUi.Row(card, "Achievements Enabled");
            _levelEditorLabel = DebugUi.Row(card, "Level Editor");
            _missingConfigLabel = DebugUi.Label(card, "GameConfig asset not found in memory!", 11, DebugUi.Red);
        }

        private void BuildPackageVerificationSection(VisualElement content)
        {
            var card = DebugUi.Card(content, "2. Platform & Package Verification");

            _matchBanner = DebugUi.Badge(card, "VERIFYING...", DebugUi.ButtonColor);
            _matchBanner.style.fontSize = 12;
            _matchBanner.style.alignSelf = Align.Stretch;
            _matchBanner.style.marginBottom = 6;

            DebugUi.Row(card, "Running Platform", Application.platform.ToString());
            _runningPkgLabel = DebugUi.Row(card, "Running Package ID", Application.identifier);
            _expectedPkgLabel = DebugUi.Row(card, "Expected Package ID");
        }

        private void BuildVersionSection(VisualElement content)
        {
            var card = DebugUi.Card(content, "3. Version & Build Numbers");

            DebugUi.Row(card, "Application.version", Application.version);
            _gameVersionLabel = DebugUi.Row(card, "Game Version");
            _versionDateLabel = DebugUi.Row(card, "Version Date");
            _androidCodeLabel = DebugUi.Row(card, "Android BundleVersionCode");
            _iosBuildLabel = DebugUi.Row(card, "iOS / macOS Build Number");
            DebugUi.Row(card, "Unity Version", Application.unityVersion);
            DebugUi.Row(card, "Debug Build", Debug.isDebugBuild ? "YES" : "NO");
        }

        private void BuildStoresSection(VisualElement content)
        {
            var card = DebugUi.Card(content, "4. Store Catalog & Identifiers");
            _storeList = new VisualElement();
            _storesBuiltFor = null;
            card.Add(_storeList);
        }

        private void BuildSystemSection(VisualElement content)
        {
            var card = DebugUi.Card(content, "5. Runtime Environment");

            _sceneLabel = DebugUi.Row(card, "Active Scene");
            _resolutionLabel = DebugUi.Row(card, "Screen Resolution");
            DebugUi.Row(card, "Device Model", SystemInfo.deviceModel);
            DebugUi.Row(card, "Operating System", SystemInfo.operatingSystem);
            DebugUi.Row(card, "Graphics Device", $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB)");
        }

        private void BuildActionsSection(VisualElement content)
        {
            var card = DebugUi.Card(content, "6. Diagnostics & Quick Actions");
            var buttons = DebugUi.ButtonRow(card);

            DebugUi.Button(buttons, "Copy Report", CopyReport);
            DebugUi.Button(buttons, "Log to Console", LogReport);
            DebugUi.Button(buttons, "Toggle Cheats", ToggleCheats, DebugButtonStyle.Danger);

            _statusLogLabel = DebugUi.Label(card, "Ready.", 10.5f, DebugUi.Muted);
        }

        private void CopyReport()
        {
            var cfg = Config;
            if (cfg == null) return;

            string report = GenerateReport(cfg);
            GUIUtility.systemCopyBuffer = report;
            SetStatus("Full report copied to clipboard!");
            Debug.Log($"[BuildDebugOverlay] Report copied:\n{report}");
        }

        private void LogReport()
        {
            var cfg = Config;
            if (cfg == null) return;

            Debug.Log($"[BuildDebugOverlay]\n{GenerateReport(cfg)}");
            SetStatus("Report logged to Console.");
        }

        private void ToggleCheats()
        {
            var cfg = Config;
            if (cfg == null) return;

            cfg.CheatMode = !cfg.CheatMode;
            SetStatus($"CheatMode set to: {cfg.CheatMode}");
            RefreshContent();
        }

        private void SetStatus(string message)
        {
            if (_statusLogLabel != null)
                _statusLogLabel.text = $"[{DateTime.Now:HH:mm:ss}] {message}";
        }

        protected override void RefreshContent()
        {
            _sceneLabel.text = SceneManager.GetActiveScene().name;
            _resolutionLabel.text = $"{Screen.width}x{Screen.height} @ {Screen.currentResolution.refreshRateRatio.value:0.##}Hz";

            var cfg = Config;
            bool found = cfg != null;
            _missingConfigLabel.style.display = found ? DisplayStyle.None : DisplayStyle.Flex;
            _gameVersionLabel.text = cfg?.GameVersion != null ? cfg.GameVersion.GameVersionAsText : "N/A";
            _versionDateLabel.text = cfg?.VersionDate != null ? cfg.VersionDate.AsText : "N/A";
            _androidCodeLabel.text = found ? cfg.AndroidBundleVersionCode.ToString() : "-";
            _iosBuildLabel.text = found ? cfg.iOSBuildNumber.ToString() : "-";
            RefreshStores(cfg);

            if (!found)
            {
                _publisherLabel.text = "(Config Not Found)";
                return;
            }

            _publisherLabel.text = $"{cfg.Publisher} ({(int)cfg.Publisher})";
            _demoLabel.text = YesNo(cfg.Demo);
            _languageLabel.text = cfg.GameLanguage.ToString();
            _achievementsLabel.text = YesNo(cfg.UseAchievements);
            _levelEditorLabel.text = YesNo(cfg.LevelEditor);

            _fullGameLabel.text = cfg.FullGame ? "YES (Full Game / Paid)" : "NO (Free / IAP Unlock)";
            _fullGameLabel.style.color = cfg.FullGame ? DebugUi.Green : DebugUi.Amber;
            _cheatModeLabel.text = cfg.CheatMode ? "ENABLED" : "Disabled";
            _cheatModeLabel.style.color = cfg.CheatMode ? DebugUi.Red : DebugUi.Muted;

            _expectedPkgLabel.text = GetExpectedBundleIdentifier(cfg);
            _runningPkgLabel.text = Application.identifier;

            bool isMatch = IsPackageMatch(cfg);
            DebugUi.SetBadge(_matchBanner,
                isMatch ? "PACKAGE MATCH: OK" : "PACKAGE MISMATCH: Current != Expected",
                isMatch ? MatchColor : MismatchColor);
        }

        private static string YesNo(bool value) => value ? "YES" : "NO";

        // Rebuilt only when the config changes, so the copy buttons survive the periodic refresh.
        private void RefreshStores(GameConfig cfg)
        {
            if (cfg == _storesBuiltFor) return;

            _storesBuiltFor = cfg;
            _storeList.Clear();
            if (cfg == null) return;

            AddStoreRow("Google Android Free", cfg.AndroidFree);
            AddStoreRow("Google Android Full", cfg.AndroidFull);
            AddStoreRow("Apple iOS Free", $"{cfg.IOSFree} (ID: {cfg.iOSAppIDFree})");
            AddStoreRow("Apple iOS Full", $"{cfg.IOSFull} (ID: {cfg.iOSAppIDFull})");
            AddStoreRow("Amazon Free", cfg.AmazonFree);
            AddStoreRow("Amazon Full", cfg.AmazonFull);
            AddStoreRow("Default Bundle ID", cfg.DefaultBundleIdentifier);
        }

        private void AddStoreRow(string label, string id)
        {
            bool isEmpty = string.IsNullOrEmpty(id);
            var value = DebugUi.Row(_storeList, label, isEmpty ? "(empty)" : id);
            value.style.flexGrow = 1;
            if (isEmpty)
            {
                value.style.color = DebugUi.Muted;
                return;
            }

            var copy = DebugUi.Button(value.parent, "C", () =>
            {
                GUIUtility.systemCopyBuffer = id;
                SetStatus($"Copied '{id}' to clipboard.");
            }, DebugButtonStyle.Mini);
            copy.tooltip = "Copy to clipboard";
        }
    }
#else
    /// <summary>
    /// Inert stand-in used when com.wagenheimer.debugkit is not installed: there is no in-game UI,
    /// but code and scenes that reference the overlay keep working.
    /// </summary>
    public partial class BuildDebugOverlay : MonoBehaviour
    {
        [Tooltip("Needs com.wagenheimer.debugkit.")]
        public KeyCode toggleKey = KeyCode.F7;

        [Tooltip("Needs com.wagenheimer.debugkit.")]
        public bool enableInReleaseBuilds;

        /// <summary>Does nothing without com.wagenheimer.debugkit.</summary>
        public void SetOpen(bool open) { }
    }
#endif

    // Config discovery and report: available with or without the debug UI.
    [AddComponentMenu("Wagenheimer/Build Pipeline/Build Debug Overlay")]
    [DisallowMultipleComponent]
    public partial class BuildDebugOverlay
    {
        [Tooltip("Optional direct reference to GameConfig. If null, automatically discovered at runtime.")]
        public GameConfig customGameConfig;

        private GameConfig _cachedConfig;

        public GameConfig Config
        {
            get
            {
                if (customGameConfig != null)
                    return customGameConfig;

                if (_cachedConfig != null)
                    return _cachedConfig;

                // 1. Search for any loaded GameConfig in memory
                var configs = Resources.FindObjectsOfTypeAll<GameConfig>();
                if (configs != null && configs.Length > 0)
                {
                    _cachedConfig = configs[0];
                    return _cachedConfig;
                }

                // 2. Search for any MonoBehaviour with a 'Config' field of type GameConfig (e.g. Main / MainBase)
                var allMonos = FindObjectsOfType<MonoBehaviour>();
                foreach (var mono in allMonos)
                {
                    if (mono == null) continue;
                    var field = mono.GetType().GetField("Config", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null && field.FieldType == typeof(GameConfig))
                    {
                        var val = field.GetValue(mono) as GameConfig;
                        if (val != null)
                        {
                            _cachedConfig = val;
                            return _cachedConfig;
                        }
                    }
                }

                return null;
            }
        }

        public string GetExpectedBundleIdentifier(GameConfig config)
        {
            if (config == null) return "";

            return config.Publisher switch
            {
                Publisher.GoogleAndroidFree => !string.IsNullOrEmpty(config.AndroidFree) ? config.AndroidFree : config.DefaultBundleIdentifier,
                Publisher.GoogleAndroidFull => !string.IsNullOrEmpty(config.AndroidFull) ? config.AndroidFull : config.DefaultBundleIdentifier,
                Publisher.AmazonAndroidFree => !string.IsNullOrEmpty(config.AmazonFree) ? config.AmazonFree : config.DefaultBundleIdentifier,
                Publisher.AmazonAndroidFull => !string.IsNullOrEmpty(config.AmazonFull) ? config.AmazonFull : config.DefaultBundleIdentifier,
                Publisher.SamsungFree => !string.IsNullOrEmpty(config.SamsungFree) ? config.SamsungFree : config.DefaultBundleIdentifier,
                Publisher.SamsungFull => !string.IsNullOrEmpty(config.SamsungFull) ? config.SamsungFull : config.DefaultBundleIdentifier,
                Publisher.iOSFree => !string.IsNullOrEmpty(config.IOSFree) ? config.IOSFree : config.DefaultBundleIdentifier,
                Publisher.iOSFull => !string.IsNullOrEmpty(config.IOSFull) ? config.IOSFull : config.DefaultBundleIdentifier,
                Publisher.MacAppStore or Publisher.MacAppStoreFull => !string.IsNullOrEmpty(config.IOSFree) ? config.IOSFree : config.DefaultBundleIdentifier,
                _ => config.DefaultBundleIdentifier
            };
        }

        public string GenerateReport(GameConfig config)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Unity Build Pipeline Runtime Verification Report ===");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Publisher: {config.Publisher} ({(int)config.Publisher})");
            sb.AppendLine($"FullGame: {config.FullGame}");
            sb.AppendLine($"Demo: {config.Demo}");
            sb.AppendLine($"CheatMode: {config.CheatMode}");
            sb.AppendLine($"Language: {config.GameLanguage}");
            sb.AppendLine($"Running Platform: {Application.platform}");
            sb.AppendLine($"Running Package: {Application.identifier}");
            sb.AppendLine($"Expected Package: {GetExpectedBundleIdentifier(config)}");
            sb.AppendLine($"Package Match: {string.Equals(Application.identifier, GetExpectedBundleIdentifier(config), StringComparison.OrdinalIgnoreCase)}");
            sb.AppendLine($"Game Version: {config.GameVersion?.GameVersionAsText}");
            sb.AppendLine($"Version Date: {config.VersionDate?.AsText}");
            sb.AppendLine($"Android BundleVersionCode: {config.AndroidBundleVersionCode}");
            sb.AppendLine($"iOS Build Number: {config.iOSBuildNumber}");
            sb.AppendLine($"Unity Version: {Application.unityVersion}");
            sb.AppendLine($"Is Debug Build: {Debug.isDebugBuild}");
            sb.AppendLine("=======================================================");
            return sb.ToString();
        }

        /// <summary>
        /// Programmatically instantiates a BuildDebugOverlay in the current scene if one does not exist.
        /// </summary>
        public static BuildDebugOverlay CreateOverlay()
        {
            var existing = FindObjectOfType<BuildDebugOverlay>();
            if (existing != null) return existing;

            var go = new GameObject("BuildDebugOverlay", typeof(BuildDebugOverlay));
            return go.GetComponent<BuildDebugOverlay>();
        }

        private bool IsPackageMatch(GameConfig config) =>
            string.Equals(Application.identifier, GetExpectedBundleIdentifier(config), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Global namespace alias for convenience in inspector and game scripts.
/// </summary>
public class BuildDebugOverlay : Wagenheimer.BuildPipeline.BuildDebugOverlay
{
}
