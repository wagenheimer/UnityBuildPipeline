using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Compiles the player scripts of every profile with its real define stack, without building the game,
    /// so a define that breaks one platform or store shows up before the release build.
    /// Batch: -executeMethod Wagenheimer.BuildPipeline.Editor.ProfileCompileCheck.RunBatch (exit code 1 on failure).
    /// </summary>
    public static class ProfileCompileCheck
    {
        private const string Prefix = "[CompileCheck]";

        [MenuItem("Tools/Wagenheimer/Build Pipeline/Check All Profiles Compile", priority = 82)]
        public static void RunFromMenu() => Run();

        public static void RunBatch() => EditorApplication.Exit(Run() ? 0 : 1);

        /// <summary>True when every profile whose platform module is installed compiled.</summary>
        public static bool Run()
        {
            var config = LegacyGameConfigMigrator.FindProjectBuildConfig();
            if (config == null)
            {
                Debug.LogError($"{Prefix} ProjectBuildConfig não encontrado.");
                return false;
            }

            var results = new Dictionary<string, bool>();
            var report = new List<string>();
            bool ok = true;

            foreach (var profile in config.publishers.Where(p => p != null && !p.hidden))
            {
                var target = profile.platform.ToBuildTarget();
                var group = profile.platform.ToBuildTargetGroup();
                string name = $"{profile.EffectiveId} ({profile.platform})";

                if (!UnityEditor.BuildPipeline.IsBuildTargetSupported(group, target))
                {
                    report.Add($"SKIP  {name}: módulo da plataforma não instalado");
                    continue;
                }

                var defines = DefineEnvironment.StackFor(config, profile).Final;
                // Profiles with the same target and defines compile to the same thing.
                string key = target + "|" + string.Join(";", defines.OrderBy(d => d, StringComparer.Ordinal));
                if (!results.TryGetValue(key, out bool compiled))
                    results[key] = compiled = Compile(target, group, defines);

                report.Add($"{(compiled ? "OK   " : "FAIL ")} {name}");
                ok &= compiled;
            }

            string summary = $"{Prefix} {(ok ? "TODOS OK" : "FALHOU")}\n" + string.Join("\n", report);
            if (ok) Debug.Log(summary);
            else Debug.LogError(summary);
            return ok;
        }

        private static bool Compile(BuildTarget target, BuildTargetGroup group, List<string> defines)
        {
            var named = NamedBuildTarget.FromBuildTargetGroup(group);
            string original = PlayerSettings.GetScriptingDefineSymbols(named);
            // One stable folder per target, left in Temp: Bee removes outputs of earlier runs on its own and
            // deleting them here made the next compilation fail to create its folder.
            string output = Path.Combine("Temp", "CompileCheck", target.ToString());
            Directory.CreateDirectory(output);
            // A Windows or Linux editor has no macOS IL2CPP player and Unity then reports the Mac module as missing.
            // The C# being checked is the same, so compile it with Mono and restore the backend afterwards.
            var backend = PlayerSettings.GetScriptingBackend(named);
            bool useMono = target == BuildTarget.StandaloneOSX && backend == ScriptingImplementation.IL2CPP
                           && Application.platform != RuntimePlatform.OSXEditor;
            try
            {
                if (useMono) PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.Mono2x);
                // Set on PlayerSettings so removals apply too (extraScriptingDefines can only add).
                PlayerSettings.SetScriptingDefineSymbols(named, defines.ToArray());
                var result = PlayerBuildInterface.CompilePlayerScripts(
                    new ScriptCompilationSettings { target = target, group = group }, output);
                return result.assemblies != null && result.assemblies.Count > 0;
            }
            catch (Exception exception)
            {
                Debug.LogError($"{Prefix} {target}: {exception.Message}");
                return false;
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbols(named, original.Split(';'));
                if (useMono) PlayerSettings.SetScriptingBackend(named, backend);
            }
        }
    }
}
