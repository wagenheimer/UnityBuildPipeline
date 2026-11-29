using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Wagenheimer.BuildPipeline.InstallGuard
{
    /// <summary>Pure rules of the install guard (no Unity API), shared with the tests.</summary>
    public static class InstallGuardRules
    {
        /// <summary>Global define that turns the package's Runtime and Editor assemblies on (asmdef defineConstraints).</summary>
        public const string Define = "WAGENHEIMER_BUILDPIPELINE";

        // Same test as Tools/migrate-legacy-project.ps1: the game declares its own GameConfig ScriptableObject.
        private static readonly Regex LegacyGameConfig =
            new Regex(@"\bclass\s+GameConfig\s*:\s*ScriptableObject\b", RegexOptions.Compiled);

        // Same folders the migration script skips (third-party code).
        private static readonly Regex SkippedFolder =
            new Regex(@"[\\/](Plugins|ThirdParty)[\\/]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // A file without a namespace that declares one of the package's global enums also clashes (CS0433).
        private static readonly Regex GlobalPackageEnum =
            new Regex(@"\benum\s+(Publisher|GameLanguage)\b", RegexOptions.Compiled);

        private static readonly Regex NamespaceDeclaration = new Regex(@"(?m)^\s*namespace\s+\w", RegexOptions.Compiled);

        public static bool IsLegacyGameConfigSource(string text) =>
            !string.IsNullOrEmpty(text) && LegacyGameConfig.IsMatch(text);

        /// <summary>
        /// True when the file would clash with the package: the legacy GameConfig, or a global (no namespace)
        /// <c>enum Publisher</c>/<c>enum GameLanguage</c>.
        /// </summary>
        public static bool ClashesWithPackage(string text) =>
            IsLegacyGameConfigSource(text) ||
            (!string.IsNullOrEmpty(text) && GlobalPackageEnum.IsMatch(text) && !NamespaceDeclaration.IsMatch(text));

        /// <summary>Third-party folders, tested on the path relative to Assets (a project under C:\Plugins\ is not skipped).</summary>
        public static bool IsSkippedPath(string pathRelativeToAssets) =>
            !string.IsNullOrEmpty(pathRelativeToAssets) && SkippedFolder.IsMatch("/" + pathRelativeToAssets);

        public static IEnumerable<string> Split(string symbols) =>
            (symbols ?? "").Split(';', ',').Select(symbol => symbol.Trim()).Where(symbol => symbol.Length > 0);

        public static bool HasDefine(string symbols) => Split(symbols).Contains(Define, StringComparer.Ordinal);

        /// <summary>The same symbols with <see cref="Define"/> appended; unchanged when it is already there.</summary>
        public static string WithDefine(string symbols)
        {
            if (HasDefine(symbols))
                return symbols ?? "";

            return string.Join(";", Split(symbols).Concat(new[] { Define }));
        }

        /// <summary>A PowerShell single-quoted literal. PowerShell also treats ‘ ’ ‚ ‛ as single quotes, so all are doubled.</summary>
        public static string QuotePowerShell(string value)
        {
            var quoted = new System.Text.StringBuilder("'");
            foreach (char c in value ?? "")
            {
                if (c == '\'' || c == '‘' || c == '’' || c == '‚' || c == '‛')
                    quoted.Append(c);
                quoted.Append(c);
            }

            return quoted.Append('\'').ToString();
        }

        /// <summary>Script for <c>powershell -Command</c> that applies the legacy migration with UTF-8 output.</summary>
        public static string MigrationCommand(string scriptPath, string projectPath) =>
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; & " + QuotePowerShell(scriptPath) +
            " -ProjectPath " + QuotePowerShell(projectPath) + " -Apply";

        /// <summary>What to run by hand (Unity closed) when the editor cannot run PowerShell itself.</summary>
        public static string ManualCommand(string scriptPath, string projectPath) =>
            "& " + QuotePowerShell(scriptPath) + " -ProjectPath " + QuotePowerShell(projectPath) + " -Apply";
    }
}
