using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Wagenheimer.BuildPipeline.InstallGuard
{
    /// <summary>
    /// Runs before the rest of the package. The Runtime and Editor assemblies only compile with
    /// <see cref="InstallGuardRules.Define"/> (asmdef defineConstraints), so a game that still has its own
    /// GameConfig.cs keeps compiling right after the install and this zero-reference assembly gets to run:
    /// it applies Tools/migrate-legacy-project.ps1 and only then turns the package on. A project without a
    /// legacy GameConfig gets the define straight away.
    /// </summary>
    [InitializeOnLoad]
    internal static class BuildPipelineInstallGuard
    {
        private const string PackageName = "com.wagenheimer.buildpipeline";
        private const string ScriptRelativePath = "Tools/migrate-legacy-project.ps1";
        private const string AskedSessionKey = "Wagenheimer.BuildPipeline.InstallGuard.Asked";
        private const string Title = "Build Pipeline — instalação";
        private const int ScriptTimeoutMs = 5 * 60 * 1000;

        static BuildPipelineInstallGuard()
        {
            EditorApplication.delayCall += () =>
            {
                try { Run(force: false); }
                catch (Exception ex) { Debug.LogWarning("[BuildPipeline] Install guard: " + ex.Message); }
            };
        }

        [MenuItem("Tools/Wagenheimer/Build Pipeline/Migrate Legacy GameConfig...", priority = 131)]
        private static void RunFromMenu() => Run(force: true);

        private static void Run(bool force)
        {
            var targets = AllTargets();
            if (!force && targets.All(HasDefine))
                return;

            // Already asked this session ("Depois"): skip the scan until the next session or the menu.
            if (!force && SessionState.GetBool(AskedSessionKey, false))
                return;

            string legacy = FindLegacyGameConfig();
            if (legacy == null)
            {
                int enabled = EnableOn(targets);
                if (enabled > 0)
                    Debug.Log($"[BuildPipeline] {InstallGuardRules.Define} adicionado em {enabled} grupo(s) de build: o pacote foi ativado.");
                else if (force)
                    EditorUtility.DisplayDialog(Title, "Nada a migrar: o projeto não tem GameConfig.cs próprio e o pacote já está ativo.", "OK");
                return;
            }

            string script = MigrationScriptPath();
            if (Application.isBatchMode)
            {
                Debug.LogError($"[BuildPipeline] {legacy} é o GameConfig antigo do jogo; o pacote fica desativado até migrar. " +
                               "Com o Unity fechado: " + InstallGuardRules.ManualCommand(script ?? ScriptRelativePath, ProjectRoot()));
                return;
            }

            SessionState.SetBool(AskedSessionKey, true);

            bool migrate = EditorUtility.DisplayDialog(Title,
                $"Este projeto ainda tem o GameConfig antigo do jogo ({legacy}). Ele declara os mesmos tipos do pacote " +
                "(GameConfig, Publisher, GameLanguage), então o Build Pipeline continua desativado até migrar.\n\n" +
                "Migrar agora? Os campos só do jogo vão para uma subclasse (valores preservados), o asset passa a usá-la e " +
                "os scripts antigos são removidos com backup em temp_migration_backup/.",
                "Migrar agora", "Depois");
            if (!migrate)
            {
                Debug.LogWarning("[BuildPipeline] Pacote desativado até migrar o GameConfig antigo: " +
                                 "Tools ▸ Wagenheimer ▸ Build Pipeline ▸ Migrate Legacy GameConfig...");
                return;
            }

            Migrate(script, targets);
        }

        private static void Migrate(string script, List<NamedBuildTarget> targets)
        {
            string projectRoot = ProjectRoot();
            if (script == null)
            {
                EditorUtility.DisplayDialog(Title, $"Não achei {ScriptRelativePath} no pacote. Reinstale o pacote e tente de novo.", "OK");
                return;
            }

            AssetDatabase.SaveAssets();
            ScriptResult result;
            try
            {
                EditorUtility.DisplayProgressBar(Title, "Migrando o GameConfig antigo...", 0.5f);
                result = RunPowerShell(InstallGuardRules.MigrationCommand(script, projectRoot));
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            string manual = InstallGuardRules.ManualCommand(script, projectRoot);
            if (result == null)
            {
                Debug.LogError("[BuildPipeline] PowerShell não encontrado. Com o Unity fechado, rode: " + manual);
                EditorUtility.DisplayDialog(Title, "PowerShell não encontrado. O comando para rodar com o Unity fechado está no Console.", "OK");
                return;
            }

            Debug.Log("[BuildPipeline] Migração do GameConfig antigo:\n" + result.Output);
            string stillClashing = FindLegacyGameConfig();
            if (result.ExitCode != 0 || stillClashing != null)
            {
                string reason = result.ExitCode != 0
                    ? $"A migração falhou (código {result.ExitCode})."
                    : $"{stillClashing} ainda declara tipos do pacote (o script não migra esse arquivo): ajuste-o à mão.";
                Debug.LogError($"[BuildPipeline] {reason}\n{result.Error}\nCom o Unity fechado, rode: {manual}");
                EditorUtility.DisplayDialog(Title,
                    reason + "\n\nO pacote continua desativado. Antes de tentar de novo, confira o projeto (o backup fica em " +
                    "temp_migration_backup/) e use Tools ▸ Wagenheimer ▸ Build Pipeline ▸ Migrate Legacy GameConfig... " +
                    "Detalhes no Console.", "OK");
                return;
            }

            EnableOn(targets);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            EditorUtility.DisplayDialog(Title,
                "Migração aplicada. O Unity vai recompilar com o pacote ativo e o assistente do Build Pipeline mostra o que falta.\n\n" +
                "Se o script apontou pontos para revisar à mão, eles estão no Console.", "OK");
        }

        private static string FindLegacyGameConfig()
        {
            string assets = Application.dataPath;
            foreach (string file in Directory.EnumerateFiles(assets, "*.cs", SearchOption.AllDirectories))
            {
                string relative = file.Substring(assets.Length).TrimStart('\\', '/').Replace('\\', '/');
                if (InstallGuardRules.IsSkippedPath(relative))
                    continue;

                try
                {
                    if (InstallGuardRules.ClashesWithPackage(File.ReadAllText(file)))
                        return "Assets/" + relative;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            return null;
        }

        private static List<NamedBuildTarget> AllTargets()
        {
            var targets = new List<NamedBuildTarget>();
            foreach (BuildTargetGroup group in Enum.GetValues(typeof(BuildTargetGroup)))
            {
                if (group == BuildTargetGroup.Unknown || IsObsolete(group))
                    continue;

                try { AddIfReadable(targets, NamedBuildTarget.FromBuildTargetGroup(group)); }
                catch (Exception) { }
            }

            AddIfReadable(targets, NamedBuildTarget.Server);
            return targets;
        }

        // Only groups whose defines this editor can read and write; one odd group must not keep the guard retrying forever.
        private static void AddIfReadable(List<NamedBuildTarget> targets, NamedBuildTarget target)
        {
            if (target == NamedBuildTarget.Unknown || targets.Contains(target))
                return;

            try
            {
                PlayerSettings.GetScriptingDefineSymbols(target);
                targets.Add(target);
            }
            catch (Exception) { }
        }

        private static bool IsObsolete(BuildTargetGroup group) =>
            typeof(BuildTargetGroup).GetField(group.ToString())?.IsDefined(typeof(ObsoleteAttribute), false) ?? true;

        private static bool HasDefine(NamedBuildTarget target) =>
            InstallGuardRules.HasDefine(PlayerSettings.GetScriptingDefineSymbols(target));

        /// <summary>Adds the define where it is missing; returns how many groups changed.</summary>
        private static int EnableOn(IEnumerable<NamedBuildTarget> targets)
        {
            int changed = 0;
            foreach (var target in targets)
            {
                try
                {
                    string current = PlayerSettings.GetScriptingDefineSymbols(target);
                    if (InstallGuardRules.HasDefine(current))
                        continue;

                    PlayerSettings.SetScriptingDefineSymbols(target, InstallGuardRules.WithDefine(current));
                    changed++;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[BuildPipeline] Não consegui adicionar {InstallGuardRules.Define} em {target.TargetName}: {ex.Message}");
                }
            }

            return changed;
        }

        private static string ProjectRoot() => Path.GetDirectoryName(Application.dataPath);

        private static string MigrationScriptPath()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(BuildPipelineInstallGuard).Assembly);
            string root = info != null ? info.resolvedPath : Path.GetFullPath("Packages/" + PackageName);
            string path = Path.Combine(root, ScriptRelativePath);
            return File.Exists(path) ? path : null;
        }

        private sealed class ScriptResult
        {
            public int ExitCode;
            public string Output = "";
            public string Error = "";
        }

        /// <summary>Runs the command in Windows PowerShell or pwsh; null when neither is installed.</summary>
        private static ScriptResult RunPowerShell(string command)
        {
            var shells = Application.platform == RuntimePlatform.WindowsEditor
                ? new[] { "powershell.exe", "pwsh" }
                : new[] { "pwsh" };

            foreach (string shell in shells)
            {
                try { return RunProcess(shell, command); }
                catch (Win32Exception) { }
            }

            return null;
        }

        private static ScriptResult RunProcess(string shell, string command)
        {
            var start = new ProcessStartInfo(shell,
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + command.Replace("\"", "\\\"") + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = ProjectRoot()
            };

            var output = new StringBuilder();
            var error = new StringBuilder();
            using (var process = new Process { StartInfo = start })
            {
                process.OutputDataReceived += (_, e) => { if (e.Data != null) output.AppendLine(e.Data); };
                process.ErrorDataReceived += (_, e) => { if (e.Data != null) error.AppendLine(e.Data); };
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                if (!process.WaitForExit(ScriptTimeoutMs))
                {
                    try { process.Kill(); process.WaitForExit(); } catch (InvalidOperationException) { }
                    return new ScriptResult { ExitCode = -1, Output = output.ToString(), Error = "Tempo esgotado." };
                }

                process.WaitForExit();
                return new ScriptResult { ExitCode = process.ExitCode, Output = output.ToString(), Error = error.ToString() };
            }
        }
    }
}
