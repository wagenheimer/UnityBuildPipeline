using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Checks that the project has one itch.io profile per desktop platform (Windows, macOS, Linux) and creates the
    /// missing ones. itch.io builds are DRM-free: <see cref="DefineEnvironment.AutoDefines(PublisherProfile, bool)"/>
    /// gives every non-Steam desktop profile DISABLESTEAMWORKS, so the SteamManager never relaunches through Steam.
    /// Pure checks are separated from the asset writes so they can be tested.
    /// </summary>
    public static class ItchProfileAdvisor
    {
        public const string IdPrefix = "itch";

        public static readonly PlatformType[] DesktopPlatforms =
            { PlatformType.Windows64, PlatformType.macOS, PlatformType.Linux64 };

        public static List<PublisherProfile> ItchProfiles(ProjectBuildConfig config) =>
            (config?.publishers ?? new List<PublisherProfile>()).Where(p => p != null && p.IsItchProfile).ToList();

        /// <summary>Visible itch.io profile for a platform (Windows x86 counts for Windows only when no x64 exists).</summary>
        public static PublisherProfile ProfileFor(ProjectBuildConfig config, PlatformType platform)
        {
            var candidates = ItchProfiles(config).Where(p => !p.hidden).ToList();
            var exact = candidates.FirstOrDefault(p => p.platform == platform);
            if (exact != null || platform != PlatformType.Windows64)
                return exact;

            return candidates.FirstOrDefault(p => p.platform == PlatformType.Windows32);
        }

        /// <summary>Desktop platforms that have no visible itch.io profile yet, in Windows, macOS, Linux order.</summary>
        public static List<PlatformType> MissingDesktopPlatforms(ProjectBuildConfig config) =>
            DesktopPlatforms.Where(platform => ProfileFor(config, platform) == null).ToList();

        public static string SuggestedId(PlatformType platform) => platform switch
        {
            PlatformType.macOS => IdPrefix + "-mac",
            PlatformType.Linux64 => IdPrefix + "-linux",
            PlatformType.Windows32 => IdPrefix + "-windows32",
            _ => IdPrefix + "-windows"
        };

        /// <summary>
        /// New itch.io profile for <paramref name="platform"/> (not yet added to the config). Copies the defines,
        /// bundle and language of an existing itch.io profile when there is one, otherwise starts from the
        /// default itch.io profile. macOS and Linux use Mono: IL2CPP for macOS needs a Mac and for Linux the Linux toolchain.
        /// </summary>
        public static PublisherProfile Create(ProjectBuildConfig config, PlatformType platform)
        {
            var template = ItchProfiles(config).OrderBy(p => p.hidden).FirstOrDefault();
            PublisherProfile profile;
            if (template != null)
            {
                profile = UnityEngine.JsonUtility.FromJson<PublisherProfile>(UnityEngine.JsonUtility.ToJson(template));
            }
            else
            {
                profile = new PublisherProfile(Publisher.ItchIO, "itch.io", platform, false, true, false)
                {
                    bundleIdentifier = BuildProfileTemplates.SuggestedBundle(config, true),
                    scriptingDefines = new List<string>()
                };
            }

            profile.publisher = Publisher.ItchIO;
            profile.isSteam = false;
            profile.platform = platform;
            profile.hidden = false;
            profile.displayName = $"itch.io ({SteamProfileAdvisor.PlatformLabel(platform)})";
            profile.id = SteamProfileAdvisor.UniqueId(config, SuggestedId(platform));
            if (platform is PlatformType.macOS or PlatformType.Linux64)
                profile.scriptingBackend = ScriptingImplementation.Mono2x;

            return profile;
        }

        /// <summary>Creates the missing itch.io desktop profiles in the config asset. Returns the ones created.</summary>
        public static List<PublisherProfile> AddMissingDesktopProfiles(ProjectBuildConfig config)
        {
            var created = new List<PublisherProfile>();
            if (config == null)
                return created;

            config.publishers ??= new List<PublisherProfile>();
            foreach (var platform in MissingDesktopPlatforms(config))
            {
                var profile = Create(config, platform);
                config.publishers.Add(profile);
                created.Add(profile);
            }

            if (created.Count == 0)
                return created;

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            string assetPath = AssetDatabase.GetAssetPath(config);
            if (!string.IsNullOrEmpty(assetPath))
                BuildProfileCatalog.Write(config, assetPath);

            UnityEngine.Debug.Log("[BuildPipeline] Perfis itch.io criados: " +
                                  string.Join(", ", created.Select(p => $"{p.EffectiveId} ({p.platform})")) + ".");
            return created;
        }

        /// <summary>One line per desktop platform: profile id and butler channel, or what is missing.</summary>
        public static List<string> Describe(ProjectBuildConfig config)
        {
            var upload = config?.itchUpload ?? new ItchUploadConfig();
            return DesktopPlatforms.Select(platform =>
            {
                var profile = ProfileFor(config, platform);
                string label = SteamProfileAdvisor.PlatformLabel(platform);
                return profile == null
                    ? $"✖ {label}: sem perfil itch.io"
                    : $"✔ {label}: perfil {profile.EffectiveId} → canal {upload.ChannelFor(platform)}";
            }).ToList();
        }
    }
}
