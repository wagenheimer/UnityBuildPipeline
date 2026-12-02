using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Collects the game's own scripts for <see cref="SteamAutoCloudScanner"/>: everything under Assets except
    /// editor code, plugins and well-known third-party folders (their save paths are not the game's save).
    /// </summary>
    internal static class SteamAutoCloudSources
    {
        private const long MaxFileBytes = 512 * 1024;

        private static readonly string[] SkippedFolders =
        {
            "/Editor/", "/Plugins/", "/ThirdParty/", "/Third Party/", "/Samples/", "/Demo/", "/Demos/", "/Examples/",
            "/Rewired/", "/TextMesh Pro/", "/Steamworks.NET/", "/Tests/"
        };

        public static List<KeyValuePair<string, string>> Collect()
        {
            var sources = new List<KeyValuePair<string, string>>();
            var projectRoot = Path.GetDirectoryName(Application.dataPath) ?? "";

            foreach (var path in Directory.EnumerateFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
            {
                var relative = path.Substring(projectRoot.Length).Replace('\\', '/').TrimStart('/');
                if (SkippedFolders.Any(f => ("/" + relative).IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;

                try
                {
                    if (new FileInfo(path).Length > MaxFileBytes)
                        continue;
                    sources.Add(new KeyValuePair<string, string>(relative, File.ReadAllText(path)));
                }
                catch (IOException ex)
                {
                    Debug.LogWarning($"[BuildPipeline] Auto-Cloud scan skipped {relative}: {ex.Message}");
                }
                catch (UnauthorizedAccessException ex)
                {
                    Debug.LogWarning($"[BuildPipeline] Auto-Cloud scan skipped {relative}: {ex.Message}");
                }
            }

            return sources;
        }
    }
}
