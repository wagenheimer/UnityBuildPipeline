using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Wagenheimer.BuildPipeline;

namespace Wagenheimer.BuildPipeline.Editor
{
    public class BuildContext
    {
        public ProjectBuildConfig Config { get; set; }
        public PublisherProfile PublisherProfile { get; set; }
        public Publisher Publisher { get; set; }
        public GameLanguage Language { get; set; }

        /// <summary>Why <see cref="Language"/> has this value (profile lock, one-off override, project default).</summary>
        public BuildLanguageSource LanguageSource { get; set; } = BuildLanguageSource.ProjectDefault;
        public PlatformType Platform { get; set; }

        public bool CheatMode { get; set; }
        public bool DevelopmentBuild { get; set; }
        public bool Demo { get; set; }
        public bool LevelEditor { get; set; }
        public bool LogLevelsInfo { get; set; }
        public bool AppBundle { get; set; } = true;
        public bool AutoRun { get; set; } = false;

        /// <summary>
        /// Game-specific build variant id (e.g. "ce"), resolved from <see cref="GameConfig.buildVariants"/>.
        /// Applied by <see cref="ApplyBuildVariantStep"/> and appended to the output folder as its suffix.
        /// </summary>
        public string VariantId { get; set; } = "";

        /// <summary>Declared variant matching <see cref="VariantId"/>, when the game declares one.</summary>
        public BuildVariant Variant { get; set; }

        public string VariantSuffix => Variant != null ? Variant.outputSuffix ?? "" : "";

        public string VariantLabel => Variant != null ? Variant.EffectiveDisplayName : VariantId;

        public string CustomOutputPath { get; set; } = "";
        public string ResolvedOutputFilePath { get; set; } = "";
        public string ResolvedOutputDirectory { get; set; } = "";
        public List<string> ResolvedScenes { get; set; } = new List<string>();

        /// <summary>
        /// Profile id used for CI reporting (-buildProfile). Falls back to the publisher name.
        /// </summary>
        public string ProfileId { get; set; } = "";

        /// <summary>
        /// Extra define symbols ON TOP of the profile (CLI -defines, custom hooks). The profile's presets and
        /// scriptingDefines are always applied by <see cref="ApplyScriptingDefinesStep"/> from
        /// <see cref="PublisherProfile"/> itself; do not copy them here. '!X' removes X for this build.
        /// </summary>
        public List<string> ScriptingDefines { get; set; } = new List<string>();

        public BuildPlayerOptions PlayerOptions;
        public Dictionary<string, object> ExtraData { get; } = new Dictionary<string, object>();

        /// <summary>
        /// File name of a desktop player, without extension: <see cref="PublisherProfile.playerFileName"/> when the profile sets
        /// one (a store that already launches a fixed name), else <see cref="ProjectName"/>.
        /// </summary>
        public string PlayerFileName =>
            PublisherProfile != null && !string.IsNullOrWhiteSpace(PublisherProfile.playerFileName)
                ? ProjectBuildConfig.SanitizeFolderName(PublisherProfile.playerFileName)
                : ProjectName;

        public string ProjectName
        {
            get
            {
                if (Config != null && !string.IsNullOrEmpty(Config.projectName))
                    return Config.projectName;

                var s = Application.dataPath.Split('/');
                var name = s.Length >= 2 ? s[s.Length - 2] : Application.productName;
                if (Config != null && Config.gameConfig != null && !string.IsNullOrEmpty(Config.gameConfig.BuildFolderName))
                    name = Config.gameConfig.BuildFolderName;

                if (LevelEditor) name += " (Editor)";
                else if (CheatMode) name += " (Cheat)";
                return name;
            }
        }

        public string EffectiveGameName
        {
            get
            {
                if (Language == GameLanguage.Japanese && Config != null && !string.IsNullOrEmpty(Config.gameNameJapanese))
                    return Config.gameNameJapanese;

                if (Config != null && Config.gameConfig != null)
                {
                    // A game-specific edition may rename the product (e.g. "... - Collector's Edition").
                    var variantName = Config.gameConfig.GetBuildVariantGameName(VariantId);
                    if (!string.IsNullOrEmpty(variantName))
                        return variantName;

                    if (Language == GameLanguage.Japanese && !string.IsNullOrEmpty(Config.gameConfig.GameNameJapanese))
                        return Config.gameConfig.GameNameJapanese;

                    if (Platform == PlatformType.iOS && !string.IsNullOrEmpty(Config.gameConfig.iOSGameName))
                        return Config.gameConfig.iOSGameName;

                    if (!string.IsNullOrEmpty(Config.gameConfig.GameName))
                        return Config.gameConfig.GameName;
                }

                return Application.productName;
            }
        }

        public string ResolveOutputPaths()
        {
            // Resolve the declared variant before computing suffixes, so a context created with only the
            // VariantId (e.g. from CI) still gets the "_CE" folder suffix.
            if (Variant == null && !string.IsNullOrEmpty(VariantId) && Config != null && Config.gameConfig != null)
                Variant = Config.gameConfig.FindBuildVariant(VariantId);

            if (!string.IsNullOrEmpty(CustomOutputPath))
            {
                ResolvedOutputFilePath = NormalizeSeparators(Path.GetFullPath(CustomOutputPath));
                ResolvedOutputDirectory = NormalizeSeparators(Path.GetDirectoryName(ResolvedOutputFilePath));
                return ResolvedOutputFilePath;
            }

            var root = Config.GetEffectiveBuildOutputRoot(Platform);
            var versionText = Config.gameConfig != null ? Config.gameConfig.GameVersion.GameVersionAsTextWithBetaLabel : "1.0";
            var dateText = Config.gameConfig != null ? Config.gameConfig.VersionDate.AsTextNoYear : DateTime.Now.ToString("MMMdd");
            var langSuffix = Language.FolderNameLanguage();
            var variantSuffix = VariantSuffix;
            var demoSuffix = Demo ? "_Demo" : "";
            var devSuffix = DevelopmentBuild ? "_Develop" : "";
            var needSplash = PublisherProfile != null && PublisherProfile.requiresSplash;
            var pubPrefix = needSplash ? $"{Publisher}_" : "";

            // Steam and itch.io desktop builds go straight into the fixed platform folder (Windows/Mac/Linux)
            // that SteamPipe depots and butler channels point at.
            bool isSteam = PublisherProfile != null && (PublisherProfile.IsSteamProfile || PublisherProfile.IsItchProfile);

            switch (Platform)
            {
                case PlatformType.Windows64:
                case PlatformType.Windows32:
                case PlatformType.Linux64:
                    var winFolder = $"{pubPrefix}{ProjectName}_{dateText} ({versionText}){langSuffix}{variantSuffix}{demoSuffix}{devSuffix}";
                    var sub = PublisherProfile != null
                        ? ProfileOutputPaths.EffectiveSubfolder(PublisherProfile, Platform, Config)
                        : "Publishers/";
                    // Steam desktop builds output directly into the platform depot folder (Windows/Linux)
                    var targetFolder = isSteam ? Path.Combine(root, sub) : Path.Combine(root, sub, winFolder);
                    var ext = Platform == PlatformType.Linux64 ? ".x86_64" : ".exe";
                    ResolvedOutputDirectory = targetFolder;
                    ResolvedOutputFilePath = Path.Combine(targetFolder, $"{PlayerFileName}{ext}");
                    break;

                case PlatformType.macOS:
                    var macFolder = $"{pubPrefix}{ProjectName}_{dateText} ({versionText}){langSuffix}{variantSuffix}_MAC";
                    var macSub = PublisherProfile != null
                        ? ProfileOutputPaths.EffectiveSubfolder(PublisherProfile, Platform, Config)
                        : "Publishers/";
                    // Steam macOS builds output directly into the platform depot folder (Mac)
                    var macTargetFolder = isSteam ? Path.Combine(root, macSub) : Path.Combine(root, macSub, macFolder);
                    ResolvedOutputDirectory = macTargetFolder;
                    ResolvedOutputFilePath = Path.Combine(macTargetFolder, $"{PlayerFileName}.app");
                    break;

                case PlatformType.Android:
                    var debugSuffix = DevelopmentBuild ? "_DEBUG" : "";
                    var androidExt = AppBundle ? ".aab" : ".apk";
                    var androidSub = PublisherProfile != null
                        ? ProfileOutputPaths.EffectiveSubfolder(PublisherProfile, Platform, Config)
                        : "Publishers/Google/";
                    var androidDir = Path.Combine(root, androidSub);
                    var androidFileName = $"{ProjectName}_{dateText} ({versionText}){langSuffix}{variantSuffix}{debugSuffix}_bv{PlayerSettings.Android.bundleVersionCode}{androidExt}";
                    ResolvedOutputDirectory = androidDir;
                    ResolvedOutputFilePath = Path.Combine(androidDir, androidFileName);
                    break;

                case PlatformType.iOS:
                    var iosSub = PublisherProfile != null
                        ? ProfileOutputPaths.EffectiveSubfolder(PublisherProfile, Platform, Config)
                        : "Publishers/iOS/";
                    var iosDir = Path.Combine(root, iosSub, $"{ProjectName} ({(PublisherProfile != null && PublisherProfile.isFullGame ? "Full" : "Free")}){variantSuffix}");
                    ResolvedOutputDirectory = iosDir;
                    ResolvedOutputFilePath = iosDir;
                    break;

                case PlatformType.WebGL:
                    var webglFolder = $"{pubPrefix}{ProjectName}_{dateText} ({versionText}){langSuffix}{variantSuffix}{demoSuffix}{devSuffix}_WebGL";
                    var webglSub = PublisherProfile != null
                        ? ProfileOutputPaths.EffectiveSubfolder(PublisherProfile, Platform, Config)
                        : "Publishers/WebGL/";
                    var webglDir = Path.Combine(root, webglSub, webglFolder);
                    ResolvedOutputDirectory = webglDir;
                    ResolvedOutputFilePath = webglDir; // WebGL builds into a directory
                    break;
            }

            ResolvedOutputDirectory = NormalizeSeparators(ResolvedOutputDirectory);
            ResolvedOutputFilePath = NormalizeSeparators(ResolvedOutputFilePath);
            return ResolvedOutputFilePath;
        }

        /// <summary>Subfolders are declared with '/' tokens; give consumers OS-native separators.</summary>
        private static string NormalizeSeparators(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            return path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        }

        public void Log(string msg) => Debug.Log($"<color=#3498db>[BuildPipeline]</color> {msg}");
        public void LogWarning(string msg) => Debug.LogWarning($"<color=#f39c12>[BuildPipeline]</color> {msg}");
        public void LogError(string msg) => Debug.LogError($"<color=#e74c3c>[BuildPipeline]</color> {msg}");
    }
}
