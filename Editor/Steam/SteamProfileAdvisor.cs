using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Checks that the project has the build profiles the Steam tab needs and creates the missing ones.
    /// One Steam profile is enough to build Windows, Mac and Linux (the platform is chosen per build and the
    /// output gets an automatic Windows/Mac/Linux subfolder), so the only hard requirement is that at least
    /// one profile is marked as Steam. Pure checks are separated from the asset writes so they can be tested.
    /// </summary>
    public static class SteamProfileAdvisor
    {
        public const string DefaultId = "steam";

        public sealed class Gap
        {
            public string Title = "";
            public string Why = "";
            public PlatformType Platform = PlatformType.Windows64;
        }

        public static List<PublisherProfile> SteamProfiles(ProjectBuildConfig config) =>
            (config?.publishers ?? new List<PublisherProfile>()).Where(p => p != null && p.isSteam).ToList();

        /// <summary>What is missing for Steam builds to work. Empty when the profiles are in place.</summary>
        public static List<Gap> FindGaps(ProjectBuildConfig config)
        {
            var gaps = new List<Gap>();
            if (config == null)
                return gaps;

            var steam = SteamProfiles(config);
            if (steam.Count == 0)
            {
                gaps.Add(new Gap
                {
                    Title = "Nenhum perfil Steam",
                    Why = "Sem um perfil marcado como Steam não há como gerar o build nem enviar para a Steam: o perfil define os defines " +
                          "(inclui o do NativeSocial), a pasta de saída (Windows/Mac/Linux) e a limpeza de arquivos Steam. " +
                          "Um único perfil Steam compila os três sistemas.",
                    Platform = PlatformType.Windows64
                });
                return gaps;
            }

            if (steam.All(p => p.hidden))
            {
                gaps.Add(new Gap
                {
                    Title = "Todos os perfis Steam estão ocultos",
                    Why = "Os perfis Steam existem mas estão marcados como ocultos, então não aparecem para build. Reative um deles em Perfis.",
                    Platform = steam[0].platform
                });
            }

            var desktop = new[] { PlatformType.Windows64, PlatformType.Windows32, PlatformType.macOS, PlatformType.Linux64 };
            if (steam.All(p => !desktop.Contains(p.platform)))
            {
                gaps.Add(new Gap
                {
                    Title = "Perfil Steam numa plataforma sem Steam",
                    Why = "Os perfis Steam apontam para uma plataforma que não é desktop. Crie um perfil Steam para Windows (o mesmo perfil gera Mac e Linux).",
                    Platform = PlatformType.Windows64
                });
            }

            foreach (var platform in MissingDesktopPlatforms(config))
            {
                gaps.Add(new Gap
                {
                    Title = $"Sem perfil Steam para {PlatformLabel(platform)}",
                    Why = $"O perfil Steam de Windows também compila {PlatformLabel(platform)}, mas sem um perfil próprio essa plataforma não aparece em " +
                          "Build Profiles nem no plano de batch. O perfil criado copia o de Windows (defines, bundle, pasta) e usa Mono.",
                    Platform = platform
                });
            }

            return gaps;
        }

        /// <summary>The Steam desktop platforms (macOS, Linux) that have no Steam profile of their own yet.</summary>
        public static List<PlatformType> MissingDesktopPlatforms(ProjectBuildConfig config)
        {
            var steam = SteamProfiles(config);
            if (steam.Count == 0 || TemplateFor(config) == null)
                return new List<PlatformType>();

            return new[] { PlatformType.macOS, PlatformType.Linux64 }
                .Where(platform => steam.All(p => p.platform != platform))
                .ToList();
        }

        public static string PlatformLabel(PlatformType platform) => platform switch
        {
            PlatformType.macOS => "macOS",
            PlatformType.Linux64 => "Linux",
            PlatformType.Windows32 => "Windows x86",
            _ => "Windows"
        };

        /// <summary>The Steam profile copied when a macOS/Linux one is missing: the visible Windows one first.</summary>
        private static PublisherProfile TemplateFor(ProjectBuildConfig config) =>
            SteamProfiles(config)
                .Where(p => p.platform is PlatformType.Windows64 or PlatformType.Windows32)
                .OrderBy(p => p.hidden)
                .ThenBy(p => p.platform == PlatformType.Windows64 ? 0 : 1)
                .FirstOrDefault();

        /// <summary>
        /// Copy of <paramref name="template"/> for another desktop platform (not yet added to the config). Keeps the
        /// publisher, defines, bundle id and output folder (Steam profiles get the Mac/Linux subfolder automatically),
        /// and uses Mono: IL2CPP for macOS needs a Mac and IL2CPP for Linux needs the Linux toolchain.
        /// </summary>
        public static PublisherProfile CreateForPlatform(ProjectBuildConfig config, PublisherProfile template, PlatformType platform)
        {
            if (template == null)
                return null;

            var clone = UnityEngine.JsonUtility.FromJson<PublisherProfile>(UnityEngine.JsonUtility.ToJson(template));
            string suffix = platform == PlatformType.macOS ? "Mac" : platform == PlatformType.Linux64 ? "Linux" : platform.ToString();

            clone.platform = platform;
            clone.hidden = false;
            clone.scriptingBackend = ScriptingImplementation.Mono2x;
            clone.id = UniqueId(config, template.EffectiveId + "-" + suffix);
            clone.displayName = $"{template.displayName} ({PlatformLabel(platform)})";
            return clone;
        }

        /// <summary>Creates the missing macOS/Linux Steam profiles in the config asset. Returns the ones created.</summary>
        public static List<PublisherProfile> AddMissingDesktopProfiles(ProjectBuildConfig config)
        {
            var created = new List<PublisherProfile>();
            var template = TemplateFor(config);
            if (template == null)
                return created;

            foreach (var platform in MissingDesktopPlatforms(config))
            {
                var profile = CreateForPlatform(config, template, platform);
                config.publishers.Add(profile);
                created.Add(profile);
            }

            if (created.Count > 0)
            {
                Save(config);
                UnityEngine.Debug.Log("[BuildPipeline] Perfis Steam criados: " +
                                      string.Join(", ", created.Select(p => $"{p.EffectiveId} ({p.platform})")) + ".");
            }

            return created;
        }

        /// <summary>Builds the profile (not yet added to the config). The id is unique among the existing profiles.</summary>
        public static PublisherProfile Create(ProjectBuildConfig config, PlatformType platform = PlatformType.Windows64)
        {
            var profile = new PublisherProfile(Publisher.Steam, "Steam", platform, false, true, false)
            {
                id = UniqueId(config),
                bundleIdentifier = BuildProfileTemplates.SuggestedBundle(config, true),
                scriptingDefines = new List<string>()
            };

            return profile;
        }

        public static string UniqueId(ProjectBuildConfig config) => UniqueId(config, DefaultId);

        public static string UniqueId(ProjectBuildConfig config, string baseId)
        {
            var taken = new HashSet<string>(
                (config?.publishers ?? new List<PublisherProfile>()).Where(p => p != null).Select(p => p.EffectiveId),
                StringComparer.OrdinalIgnoreCase);

            if (!taken.Contains(baseId))
                return baseId;

            for (int i = 2; i < 100; i++)
            {
                string candidate = baseId + "-" + i;
                if (!taken.Contains(candidate))
                    return candidate;
            }

            return baseId + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        private static void Save(ProjectBuildConfig config)
        {
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            string assetPath = AssetDatabase.GetAssetPath(config);
            if (!string.IsNullOrEmpty(assetPath))
                BuildProfileCatalog.Write(config, assetPath);
        }

        /// <summary>Creates the Steam profile in the config asset and refreshes the profile catalog. Returns it.</summary>
        public static PublisherProfile AddProfile(ProjectBuildConfig config, PlatformType platform = PlatformType.Windows64)
        {
            if (config == null)
                return null;

            config.publishers ??= new List<PublisherProfile>();
            var profile = Create(config, platform);
            config.publishers.Add(profile);
            Save(config);

            UnityEngine.Debug.Log($"[BuildPipeline] Perfil Steam criado: {profile.EffectiveId} ({profile.platform}).");
            return profile;
        }
    }
}
