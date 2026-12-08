using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Editor side of the define stack: reads the PlayerSettings globals of the profile's target group and
    /// the pipeline's automatic defines, then delegates to the pure <see cref="DefineStackResolver"/>.
    /// </summary>
    public static class DefineEnvironment
    {
        public static string TargetGroupName(PlatformType platform) => platform.ToBuildTargetGroup().ToString();

        public static List<string> GlobalDefines(PlatformType platform)
        {
            var named = NamedBuildTarget.FromBuildTargetGroup(platform.ToBuildTargetGroup());
            return DefineStackResolver.Split(new[] { PlayerSettings.GetScriptingDefineSymbols(named) }).ToList();
        }

        /// <summary>Steamworks.NET (and its SteamManager) compile to nothing with this symbol.</summary>
        public const string DisableSteamworksDefine = "DISABLESTEAMWORKS";

        /// <summary>
        /// Defines the pipeline injects for a profile, only when Steamworks.NET is in the project (so non-Steam
        /// projects never get an unused symbol): Steam profiles get UnityNativeSocial's Steam define and never
        /// DISABLESTEAMWORKS; other desktop profiles get DISABLESTEAMWORKS.
        /// </summary>
        public static List<AutoDefine> AutoDefines(PublisherProfile profile) =>
            AutoDefines(profile, profile != null && IsSteamworksPresent());

        public static List<AutoDefine> AutoDefines(PublisherProfile profile, bool steamworksPresent)
        {
            var result = new List<AutoDefine>();
            if (profile == null || !steamworksPresent)
                return result;

            if (profile.isSteam)
            {
                bool declared = DefineStackResolver.Split(profile.scriptingDefines)
                    .Any(define => string.Equals(define, PublisherProfile.NativeSocialSteamDefine, StringComparison.OrdinalIgnoreCase));

                if (!declared)
                    result.Add(new AutoDefine(PublisherProfile.NativeSocialSteamDefine, "pipeline: perfil Steam + Steamworks.NET instalado"));

                result.Add(new AutoDefine(DisableSteamworksDefine, "pipeline: perfil Steam precisa do Steamworks", removes: true));
            }
            else if (profile.platform.ToBuildTargetGroup() == BuildTargetGroup.Standalone)
            {
                // Without this the SteamManager runs in store builds, misses steam_api and quits the game on launch.
                result.Add(new AutoDefine(DisableSteamworksDefine, "pipeline: perfil desktop que não é Steam"));
            }

            return result;
        }

        public static DefineStack StackFor(ProjectBuildConfig config, PublisherProfile profile, IEnumerable<string> cliDefines = null)
        {
            var platform = profile != null ? profile.platform : PlatformType.Windows64;
            return DefineStackResolver.Resolve(config, profile, GlobalDefines(platform), AutoDefines(profile), cliDefines,
                TargetGroupName(platform));
        }

        public static bool IsSteamworksPresent()
        {
            // 1. Check assemblies in current AppDomain
            bool inAssemblies = AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
            {
                try
                {
                    return assembly.GetType("Steamworks.SteamUserStats", false) != null ||
                           assembly.GetType("Steamworks.SteamAPI", false) != null ||
                           assembly.GetType("SteamManager", false) != null;
                }
                catch (Exception) { return false; }
            });
            if (inAssemblies) return true;

            // 2. Check UPM package manifest (Packages/manifest.json)
            try
            {
                var dataPath = Application.dataPath;
                if (!string.IsNullOrEmpty(dataPath))
                {
                    var parent = Directory.GetParent(dataPath);
                    if (parent != null)
                    {
                        string manifestPath = Path.Combine(parent.FullName, "Packages", "manifest.json");
                        if (File.Exists(manifestPath) && File.ReadAllText(manifestPath).Contains("com.rlabrecque.steamworks.net"))
                            return true;
                    }
                }
            }
            catch { }

            // 3. Check assets / plugins
            try
            {
                var dataPath = Application.dataPath;
                if (!string.IsNullOrEmpty(dataPath))
                {
                    if (File.Exists(Path.Combine(dataPath, "Scripts", "Steam", "SteamManager.cs")) ||
                        File.Exists(Path.Combine(dataPath, "SteamManager.cs")) ||
                        Directory.Exists(Path.Combine(dataPath, "Plugins", "Steamworks.NET")))
                        return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>Target groups the profiles build for (Standalone, Android, iOS, WebGL), distinct.</summary>
        public static List<PlatformType> RepresentativePlatforms(ProjectBuildConfig config)
        {
            var groups = new Dictionary<BuildTargetGroup, PlatformType>();
            foreach (var profile in config?.publishers ?? new List<PublisherProfile>())
            {
                if (profile == null)
                    continue;

                var group = profile.platform.ToBuildTargetGroup();
                if (!groups.ContainsKey(group))
                    groups[group] = profile.platform;
            }

            return groups.Values.ToList();
        }
    }
}
