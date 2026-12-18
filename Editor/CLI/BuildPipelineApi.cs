using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// API for an AI agent (or a script) to configure profiles and start a build in an Editor that is already open,
    /// without a second batch-mode Unity (the project folder allows only one Editor).
    ///
    /// Call it with the Unity CLI, e.g.
    /// <c>unity command script eval 'return Wagenheimer.BuildPipeline.Editor.BuildPipelineApi.ListProfiles();' --project-path .</c>
    ///
    /// Every method takes plain strings (a "key=value;key=value" spec), so it works from <c>script eval</c> (which has
    /// no <c>using</c> lines) and returns a JSON string, never throws. It uses the same path as <see cref="BuildCLI.Build"/>:
    /// <see cref="BuildContextFactory.Create"/> then <see cref="BuildPipelineRunner.Execute"/>.
    /// See AGENTS.md ▸ "Driving the build from an AI agent".
    /// </summary>
    public static class BuildPipelineApi
    {
        /// <summary>Where <see cref="StartBuild"/> writes the outcome (relative to the project root).</summary>
        public const string ResultFile = "Library/BuildPipelineLastResult.json";

        // ---------------------------------------------------------------- queries

        /// <summary>Lists every profile: id, publisher, platform, full/demo, language lock and the next output folder.</summary>
        public static string ListProfiles()
        {
            return Guard(() =>
            {
                var config = BuildCLI.FindOrCreateConfig();
                var sb = new StringBuilder("{\"ok\":true,\"profiles\":[");
                for (var i = 0; i < config.publishers.Count; i++)
                {
                    var p = config.publishers[i];
                    if (i > 0) sb.Append(',');
                    sb.Append("{\"id\":").Append(Q(p.EffectiveId))
                      .Append(",\"displayName\":").Append(Q(p.displayName))
                      .Append(",\"publisher\":").Append(Q(p.publisher.ToString()))
                      .Append(",\"platform\":").Append(Q(p.platform.ToString()))
                      .Append(",\"full\":").Append(p.isFullGame ? "true" : "false")
                      .Append(",\"demo\":").Append(p.isDemo ? "true" : "false")
                      .Append(",\"language\":").Append(Q(p.IsLanguageLocked ? p.lockedLanguage.ToString() : "Auto"))
                      .Append(",\"outputFolder\":").Append(Q(ProfileOutputPaths.ResolveFolder(config, p, p.platform)))
                      .Append('}');
                }

                return sb.Append("]}").ToString();
            });
        }

        /// <summary>The outcome of the last <see cref="StartBuild"/> ("running" while it has not finished).</summary>
        public static string LastResult()
        {
            return Guard(() =>
            {
                var path = Path.Combine(Directory.GetCurrentDirectory(), ResultFile);
                return File.Exists(path) ? File.ReadAllText(path) : "{\"ok\":true,\"state\":\"none\"}";
            });
        }

        // ---------------------------------------------------------------- profile upsert

        /// <summary>
        /// Creates or updates a profile in the ProjectBuildConfig (saved at once). Spec keys (all optional but one of id/publisher):
        /// <c>id</c> (match by id; new profiles get it), <c>publisher</c> (enum name, e.g. Gamigo), <c>platform</c> (Windows64, Windows32/x86,
        /// macOS, Android, iOS, Linux64, WebGL), <c>from</c> (id of a profile to clone when creating), <c>name</c> (display name),
        /// <c>full</c>/<c>demo</c> (true|false), <c>language</c> (a language such as German/de locks it; <c>auto</c> unlocks),
        /// <c>output</c> (output subfolder template), <c>splash</c> (true|false), <c>notes</c>.
        /// Without <c>id</c> the match is publisher + platform. Example:
        /// <c>"publisher=Gamigo;from=Denda;name=Gamigo;language=German;full=true"</c>.
        /// </summary>
        public static string UpsertProfile(string spec)
        {
            return Guard(() =>
            {
                var kv = ParseSpec(spec);
                var config = BuildCLI.FindOrCreateConfig();

                Publisher? publisher = null;
                if (kv.TryGetValue("publisher", out var pubText))
                {
                    if (!Enum.TryParse(pubText, true, out Publisher parsed)) return Fail("publisher '" + pubText + "' is not a Publisher name.");
                    publisher = parsed;
                }

                PlatformType? platform = null;
                if (kv.TryGetValue("platform", out var platText))
                {
                    platform = ParsePlatform(platText);
                    if (platform == null) return Fail("platform '" + platText + "' is unknown.");
                }

                kv.TryGetValue("id", out var id);
                PublisherProfile profile = null;
                if (!string.IsNullOrEmpty(id))
                    profile = config.publishers.Find(p => string.Equals(p.EffectiveId, id, StringComparison.OrdinalIgnoreCase));
                else if (publisher.HasValue)
                    profile = config.publishers.Find(p => p.publisher == publisher.Value && p.platform == (platform ?? p.platform));
                else
                    return Fail("give at least id or publisher.");

                var created = profile == null;
                if (created)
                {
                    PublisherProfile source = null;
                    if (kv.TryGetValue("from", out var from))
                    {
                        source = config.publishers.Find(p => string.Equals(p.EffectiveId, from, StringComparison.OrdinalIgnoreCase) ||
                                                              string.Equals(p.displayName, from, StringComparison.OrdinalIgnoreCase));
                        if (source == null) return Fail("from '" + from + "' is not a profile id or name.");
                    }

                    // Clone through JSON so lists (defines, presets) are not shared with the source profile.
                    profile = source != null
                        ? JsonUtility.FromJson<PublisherProfile>(JsonUtility.ToJson(source))
                        : new PublisherProfile();
                    var at = source != null ? config.publishers.IndexOf(source) + 1 : config.publishers.Count;
                    config.publishers.Insert(at, profile);
                    profile.id = id ?? "";
                }

                if (publisher.HasValue) profile.publisher = publisher.Value;
                if (platform.HasValue) profile.platform = platform.Value;
                if (kv.TryGetValue("name", out var name)) profile.displayName = name;
                else if (created && string.IsNullOrEmpty(profile.displayName)) profile.displayName = profile.publisher.ToString();
                if (kv.TryGetValue("full", out var full)) profile.isFullGame = ParseBool(full);
                if (kv.TryGetValue("demo", out var demo)) profile.isDemo = ParseBool(demo);
                if (kv.TryGetValue("splash", out var splash)) profile.requiresSplash = ParseBool(splash);
                if (kv.TryGetValue("output", out var output)) profile.outputSubfolder = output;
                if (kv.TryGetValue("notes", out var notes)) profile.notes = notes;
                if (kv.TryGetValue("language", out var lang))
                {
                    var parsed = BuildLanguageResolver.Parse(lang);
                    if (parsed == null) return Fail("language '" + lang + "' is unknown.");
                    profile.languageMode = parsed == GameLanguage.AutoDetect ? ProfileLanguageMode.Auto : ProfileLanguageMode.Locked;
                    if (parsed != GameLanguage.AutoDetect) profile.lockedLanguage = parsed.Value;
                }

                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
                return "{\"ok\":true,\"created\":" + (created ? "true" : "false") + ",\"id\":" + Q(profile.EffectiveId) +
                       ",\"platform\":" + Q(profile.platform.ToString()) +
                       ",\"language\":" + Q(profile.IsLanguageLocked ? profile.lockedLanguage.ToString() : "Auto") +
                       ",\"outputFolder\":" + Q(ProfileOutputPaths.ResolveFolder(config, profile, profile.platform)) + "}";
            });
        }

        // ---------------------------------------------------------------- build

        /// <summary>
        /// Starts a build of one profile in this Editor and returns at once ("scheduled"); the build runs on the next
        /// editor tick (it blocks the Editor for its whole duration) and writes <see cref="ResultFile"/> when done.
        /// Spec keys: <c>profile</c> (id, required), <c>platform</c> (override), <c>language</c> (one-off override),
        /// <c>cheat</c>, <c>development</c>, <c>levelEditor</c>, <c>logLevelsInfo</c> (true|false), <c>outputPath</c>.
        /// Poll with <see cref="LastResult"/>: state "running" → "done" (with success, path, size, warnings, errors).
        /// Refused while in Play mode or while another build runs.
        /// Note: like the dashboard, the pipeline leaves the profile's Publisher/GameLanguage in the GameConfig asset and some
        /// PlayerSettings; snapshot and restore them if the Editor must go back to normal afterwards.
        /// </summary>
        public static string StartBuild(string spec)
        {
            return Guard(() =>
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return Fail("Editor is in Play mode.");
                // Fully qualified: inside Wagenheimer.BuildPipeline the plain name resolves to the namespace.
                if (UnityEditor.BuildPipeline.isBuildingPlayer) return Fail("a build is already running.");

                var kv = ParseSpec(spec);
                if (!kv.TryGetValue("profile", out var profileId) || string.IsNullOrEmpty(profileId)) return Fail("give profile=<id>.");

                var config = BuildCLI.FindOrCreateConfig();
                var profile = BuildCLI.FindPublisherProfile(config, profileId, out _) ?? BuildCLI.FindDecoratedProfile(config, profileId, out _);
                if (profile == null) return Fail("profile '" + profileId + "' not found. Use ListProfiles().");

                PlatformType? platform = null;
                if (kv.TryGetValue("platform", out var platText))
                {
                    platform = ParsePlatform(platText);
                    if (platform == null) return Fail("platform '" + platText + "' is unknown.");
                }

                GameLanguage? language = null;
                if (kv.TryGetValue("language", out var langText))
                {
                    language = BuildLanguageResolver.Parse(langText);
                    if (language == null) return Fail("language '" + langText + "' is unknown.");
                }

                var options = new BuildContextFactory.Options
                {
                    Platform = platform ?? profile.platform,
                    LanguageOverride = language,
                    CheatMode = kv.TryGetValue("cheat", out var cheat) && ParseBool(cheat),
                    DevelopmentBuild = kv.TryGetValue("development", out var dev) && ParseBool(dev),
                    LevelEditor = kv.TryGetValue("levelEditor", out var le) && ParseBool(le),
                    LogLevelsInfo = kv.TryGetValue("logLevelsInfo", out var li) && ParseBool(li),
                    CustomOutputPath = kv.TryGetValue("outputPath", out var op) ? op : ""
                };

                WriteResult("{\"ok\":true,\"state\":\"running\",\"profile\":" + Q(profile.EffectiveId) + "}");

                // delayCall: the eval returns now; the build (minutes, IL2CPP) then owns the main thread.
                EditorApplication.delayCall += () =>
                {
                    try
                    {
                        var context = BuildContextFactory.Create(config, profile, options);
                        var result = BuildPipelineRunner.Execute(context);
                        WriteResult("{\"ok\":true,\"state\":\"done\",\"success\":" + (result.Success ? "true" : "false") +
                                    ",\"profile\":" + Q(profile.EffectiveId) +
                                    ",\"language\":" + Q(context.Language.ToString()) +
                                    ",\"path\":" + Q(context.ResolvedOutputFilePath) +
                                    ",\"totalSize\":" + result.TotalSize +
                                    ",\"errors\":" + result.TotalErrors + ",\"warnings\":" + result.TotalWarnings +
                                    ",\"message\":" + Q(result.ErrorMessage) + "}");
                    }
                    catch (Exception e)
                    {
                        WriteResult("{\"ok\":false,\"state\":\"done\",\"success\":false,\"message\":" + Q(e.Message) + "}");
                    }
                };

                return "{\"ok\":true,\"state\":\"scheduled\",\"profile\":" + Q(profile.EffectiveId) + ",\"result\":" + Q(ResultFile) + "}";
            });
        }

        // ---------------------------------------------------------------- helpers

        private static void WriteResult(string json) =>
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), ResultFile), json);

        /// <summary>"a=1;b=two words" → dictionary (keys case-insensitive; the first '=' splits).</summary>
        private static Dictionary<string, string> ParseSpec(string spec)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in (spec ?? "").Split(';'))
            {
                var eq = part.IndexOf('=');
                if (eq <= 0) continue;
                map[part.Substring(0, eq).Trim()] = part.Substring(eq + 1).Trim();
            }

            return map;
        }

        private static bool ParseBool(string text) =>
            text != null && (text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1" || text.Equals("yes", StringComparison.OrdinalIgnoreCase));

        /// <summary>Enum name plus the short aliases people (and agents) use: win32, x86, win64, mac, linux.</summary>
        private static PlatformType? ParsePlatform(string text)
        {
            switch ((text ?? "").Trim().ToLowerInvariant())
            {
                case "win32": case "windows32": case "x86": case "windowsx86": return PlatformType.Windows32;
                case "win64": case "windows": case "windows64": case "x64": return PlatformType.Windows64;
                case "mac": case "osx": return PlatformType.macOS;
                case "linux": return PlatformType.Linux64;
            }

            return Enum.TryParse(text, true, out PlatformType parsed) ? parsed : (PlatformType?)null;
        }

        private static string Fail(string message) => "{\"ok\":false,\"error\":" + Q(message) + "}";

        private static string Guard(Func<string> body)
        {
            try { return body(); }
            catch (Exception e) { return Fail(e.Message); }
        }

        /// <summary>JSON string literal (quotes, backslashes and control characters escaped).</summary>
        private static string Q(string value)
        {
            if (value == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (var c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            }

            return sb.Append('"').ToString();
        }
    }
}
