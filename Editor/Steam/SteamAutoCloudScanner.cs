using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>What <see cref="SteamAutoCloudScanner.Analyze"/> inferred from the game's scripts.</summary>
    public sealed class SteamAutoCloudScanResult
    {
        public string WindowsSubdirectory = "";
        public string MacSubdirectory = "";
        public string LinuxSubdirectory = "";
        public string FilePattern = "";

        /// <summary>Where each conclusion came from ("Assets/.../MainBase.cs:460 — ...").</summary>
        public readonly List<string> Evidence = new List<string>();

        /// <summary>Problems the game code has to fix for the save to be the same file on every OS.</summary>
        public readonly List<SteamAutoCloudIssue> Issues = new List<SteamAutoCloudIssue>();

        public bool Found => WindowsSubdirectory.Length > 0 || MacSubdirectory.Length > 0 || LinuxSubdirectory.Length > 0;

        /// <summary>Copies the findings into <paramref name="cfg"/> (empty findings keep what is there).</summary>
        public void ApplyTo(SteamAutoCloudConfig cfg)
        {
            if (cfg == null)
                return;

            if (WindowsSubdirectory.Length > 0) cfg.windowsSubdirectory = WindowsSubdirectory;
            if (MacSubdirectory.Length > 0) cfg.macSubdirectory = MacSubdirectory;
            if (LinuxSubdirectory.Length > 0) cfg.linuxSubdirectory = LinuxSubdirectory;
            if (FilePattern.Length > 0) cfg.filePattern = FilePattern;
        }

        public string Report()
        {
            var builder = new StringBuilder();
            builder.AppendLine($"Windows: {Show(WindowsSubdirectory)}   |   macOS: {Show(MacSubdirectory)}   |   Linux: {Show(LinuxSubdirectory)}   |   Pattern: {Show(FilePattern)}");
            foreach (var line in Evidence.Take(8))
                builder.AppendLine("• " + line);
            return builder.ToString().TrimEnd();
        }

        private static string Show(string value) => value.Length == 0 ? "(not found)" : value;
    }

    /// <summary>
    /// Reads the game's C# sources and infers where the save lives on each OS, so the Auto-Cloud card can be filled
    /// in instead of typed. Pure (sources in, result out) so it can be tested; the Editor side only collects files.
    /// <para>
    /// It understands the usual shapes: <c>Environment.SpecialFolder.ApplicationData</c> + a literal/constant folder
    /// (Roaming, what Steamworks calls WinAppDataRoaming) and <c>Application.persistentDataPath</c>, whose folder
    /// Unity derives from the company and product names (and which is not deterministic on macOS).
    /// </para>
    /// </summary>
    public static class SteamAutoCloudScanner
    {
        private const string Roaming = "SpecialFolder.ApplicationData";
        private const string LocalAppData = "SpecialFolder.LocalApplicationData";
        private const string PersistentDataPath = "Application.persistentDataPath";
        private const int ExpressionWindow = 6;

        private static readonly Regex StringConstant = new Regex(
            @"\b(?:const|static(?:\s+readonly)?)\s+string\s+(?<name>[A-Za-z_]\w*)\s*=\s*@?""(?<value>(?:[^""\\]|\\.)*)""",
            RegexOptions.Compiled);

        private static readonly Regex Token = new Regex(
            @"@""(?<verbatim>[^""]*)""|""(?<literal>(?:[^""\\]|\\.)*)""|(?<ident>[A-Za-z_]\w*)|(?<comma>,)",
            RegexOptions.Compiled);

        private static readonly Regex SaveFolderIdentifier = new Regex(
            @"save\w*(folder|path|dir|directory)|savegame|savefile", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex FileLiteral = new Regex(
            @"""(?<name>[^""/\\]*\.(?<ext>[A-Za-z0-9]{2,6}))""", RegexOptions.Compiled);

        private static readonly HashSet<string> NotSaveExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "csv", "txt", "log", "png", "jpg", "jpeg", "bytes", "meta", "cs", "asset", "prefab", "unity", "dll", "exe", "html"
        };

        /// <param name="sources">(project-relative path, file text) of the game's scripts.</param>
        /// <param name="company">PlayerSettings.companyName.</param>
        /// <param name="product">PlayerSettings.productName.</param>
        public static SteamAutoCloudScanResult Analyze(IEnumerable<KeyValuePair<string, string>> sources, string company, string product)
        {
            var result = new SteamAutoCloudScanResult();
            var files = (sources ?? Enumerable.Empty<KeyValuePair<string, string>>())
                .Where(f => !string.IsNullOrEmpty(f.Value))
                .ToList();

            var constants = CollectConstants(files);
            var saveFiles = files.Where(IsSaveRelated).ToList();
            string unityFolder = UnityFolder(company, product);

            var roaming = Rank(FindUsages(saveFiles, Roaming), null);
            var roamingFile = roaming.Count > 0 ? roaming[0].File.Key : null;
            var persistent = Rank(FindUsages(saveFiles, PersistentDataPath), roamingFile);
            var local = Rank(FindUsages(saveFiles, LocalAppData), roamingFile);

            string roamingFolder = roaming.Select(u => ResolveFolder(u.File.Value, u.Line, constants)).FirstOrDefault(f => f.Length > 0) ?? "";
            if (roaming.Count > 0 && roamingFolder.Length == 0)
                roamingFolder = unityFolder;

            if (roaming.Count > 0)
            {
                result.WindowsSubdirectory = roamingFolder;
                result.Evidence.Add($"{Where(roaming[0])} — Windows saves under %APPDATA% (Roaming): {roamingFolder}");
            }
            else if (persistent.Count > 0)
            {
                result.Issues.Add(Warn("scan-windows-locallow",
                    $"No Windows, Application.persistentDataPath é %USERPROFILE%/AppData/LocalLow/{unityFolder}, mas este card só gera a raiz " +
                    "WinAppDataRoaming. Grave o save em Environment.SpecialFolder.ApplicationData (Roaming) ou configure a raiz LocalLow à mão no Steamworks."));
            }

            if (local.Count > 0)
            {
                result.Issues.Add(Warn("scan-windows-local",
                    $"{Where(local[0])} usa SpecialFolder.LocalApplicationData (AppData/Local): a raiz certa no Steamworks seria WinAppDataLocal, não Roaming."));
            }

            if (persistent.Count > 0)
            {
                result.LinuxSubdirectory = ".config/unity3d/" + unityFolder;
                result.Evidence.Add($"{Where(persistent[0])} — macOS/Linux use Application.persistentDataPath (Linux: ~/.config/unity3d/{unityFolder})");

                result.MacSubdirectory = unityFolder;
                result.Issues.Add(Warn("scan-mac-persistent",
                    $"{Where(persistent[0])}: no macOS o Application.persistentDataPath alterna entre '~/Library/Application Support/{unityFolder}' e " +
                    $"'.../unity.{company}.{product}' conforme o build. Monte a pasta no código: " +
                    $"Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), \"Library/Application Support/{unityFolder}\"). " +
                    "O botão '🧭 Copiar prompt de migração do save' gera o pedido completo (com importação dos saves antigos)."));
            }
            else if (roaming.Count > 0)
            {
                // Only Roaming is used, on every OS: Mono maps ApplicationData to ~/.config on macOS and Linux.
                result.LinuxSubdirectory = ".config/" + roamingFolder;
                result.Issues.Add(Warn("scan-mac-roaming",
                    $"O mesmo SpecialFolder.ApplicationData roda no macOS/Linux, onde o Mono devolve ~/.config. No Linux a pasta é ~/.config/{roamingFolder}; " +
                    "no macOS ela fica fora de ~/Library/Application Support, então use um caminho próprio para o Mac."));
            }

            if (roaming.Count > 0 && persistent.Count > 0 && Leaf(roamingFolder) != Leaf(unityFolder))
            {
                result.Issues.Add(Info("scan-leaf-mismatch",
                    $"A pasta do Windows termina em '{Leaf(roamingFolder)}' e a do Mac/Linux em '{Leaf(unityFolder)}'. Funciona com Root Overrides, " +
                    "mas o mesmo nome nos três é mais simples."));
            }

            result.FilePattern = InferPattern(saveFiles.Count > 0 ? saveFiles : files, result.Evidence);

            if (!result.Found)
            {
                result.Issues.Add(Warn("scan-nothing",
                    "Não achei onde o jogo grava o save (procurei SpecialFolder.ApplicationData e Application.persistentDataPath em scripts que falam de save). " +
                    "Use o prompt para IA ou preencha à mão."));
            }

            return result;
        }

        /// <summary>Unity's folder for persistentDataPath on Linux and (usually) macOS: "&lt;company&gt;/&lt;product&gt;".</summary>
        public static string UnityFolder(string company, string product) =>
            SteamAutoCloudPlanner.Normalize($"{company?.Trim()}/{product?.Trim()}");

        /// <summary>Text to paste into an AI assistant so it reads the code and fills the card.</summary>
        public static string AiPrompt(string company, string product, string configAssetPath)
        {
            var unityFolder = UnityFolder(company, product);
            return
                "Analise este projeto Unity e descubra ONDE e COMO o jogo grava o save do jogador em cada sistema (Windows, macOS, Linux).\n" +
                $"PlayerSettings: companyName = \"{company}\", productName = \"{product}\".\n\n" +
                "1. Ache o código que monta a pasta do save (procure SpecialFolder, persistentDataPath, SaveFolder, File.WriteAll*, PlayerPrefs).\n" +
                "2. Para cada SO, diga a pasta RELATIVA a: Windows → %APPDATA% (Roaming); macOS → ~/Library/Application Support; Linux → ~.\n" +
                $"   Lembre: persistentDataPath = Windows %USERPROFILE%/AppData/LocalLow/{unityFolder}, Linux ~/.config/unity3d/{unityFolder}; no macOS ele NÃO é determinístico.\n" +
                "3. Diga o padrão de arquivo do save (ex.: *.sav). Não inclua configurações da máquina (resolução, qualidade), logs nem PlayerPrefs.\n" +
                "4. Se o jogo não grava a MESMA pasta relativa nos três SOs, proponha a correção no código (no macOS, monte o caminho em vez de usar persistentDataPath).\n" +
                $"5. Preencha em {configAssetPath} o bloco 'autoCloud': enabled: 1, filePattern, recursive: 1, windowsSubdirectory, macSubdirectory, linuxSubdirectory " +
                "(barras '/', sem barra no início/fim).\n" +
                "Mostre o trecho de código que comprova cada pasta.";
        }

        // ── Helpers ──────────────────────────────────────────────────────────────

        private readonly struct Usage
        {
            public readonly KeyValuePair<string, string> File;
            public readonly int Line;

            public Usage(KeyValuePair<string, string> file, int line)
            {
                File = file;
                Line = line;
            }
        }

        /// <summary>
        /// Most likely game save code first: the file that also builds the Windows folder, then files that name a
        /// save file ("gamesave.sav"), then the rest (e.g. a third-party tool that exports to persistentDataPath).
        /// </summary>
        private static List<Usage> Rank(List<Usage> usages, string preferredFile) =>
            usages
                .OrderBy(u => u.File.Key == preferredFile ? 0 : HasSaveFileLiteral(u.File.Value) ? 1 : 2)
                .ToList();

        private static bool HasSaveFileLiteral(string text) =>
            FileLiteral.Matches(text).Cast<Match>().Any(m => m.Groups["name"].Value.IndexOf("save", StringComparison.OrdinalIgnoreCase) >= 0);

        private static bool IsSaveRelated(KeyValuePair<string, string> file) =>
            SaveFolderIdentifier.IsMatch(file.Value) || HasSaveFileLiteral(file.Value);

        private static List<Usage> FindUsages(IEnumerable<KeyValuePair<string, string>> files, string needle)
        {
            var usages = new List<Usage>();
            foreach (var file in files)
            {
                var lines = SplitLines(file.Value);
                for (int i = 0; i < lines.Length; i++)
                {
                    var code = StripComment(lines[i]);
                    // "SpecialFolder.ApplicationData" must not match "SpecialFolder.ApplicationDataX".
                    int at = code.IndexOf(needle, StringComparison.Ordinal);
                    if (at < 0)
                        continue;
                    int end = at + needle.Length;
                    if (end < code.Length && (char.IsLetterOrDigit(code[end]) || code[end] == '_'))
                        continue;
                    usages.Add(new Usage(file, i));
                }
            }

            return usages;
        }

        private static Dictionary<string, string> CollectConstants(IEnumerable<KeyValuePair<string, string>> files)
        {
            var constants = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in files)
            {
                foreach (Match match in StringConstant.Matches(file.Value))
                {
                    var name = match.Groups["name"].Value;
                    if (!constants.ContainsKey(name))
                        constants[name] = Unescape(match.Groups["value"].Value);
                }
            }

            return constants;
        }

        /// <summary>
        /// Rebuilds the folder from the first expression after the usage that joins literals/constants
        /// (Path.Combine arguments or '+' concatenation): literals and known constants are kept, commas become '/'.
        /// </summary>
        private static string ResolveFolder(string text, int line, IReadOnlyDictionary<string, string> constants)
        {
            var lines = SplitLines(text);
            for (int i = line; i < lines.Length && i <= line + ExpressionWindow; i++)
            {
                var code = StripComment(lines[i]);
                if (code.IndexOf('"') < 0 && !constants.Keys.Any(k => Regex.IsMatch(code, $@"\b{Regex.Escape(k)}\b")))
                    continue;

                var builder = new StringBuilder();
                bool hasText = false;
                foreach (Match token in Token.Matches(code))
                {
                    if (token.Groups["comma"].Success)
                    {
                        builder.Append('/');
                    }
                    else if (token.Groups["verbatim"].Success)
                    {
                        builder.Append(token.Groups["verbatim"].Value);
                        hasText = true;
                    }
                    else if (token.Groups["literal"].Success)
                    {
                        builder.Append(Unescape(token.Groups["literal"].Value));
                        hasText = true;
                    }
                    else if (constants.TryGetValue(token.Groups["ident"].Value, out var value))
                    {
                        builder.Append(value);
                        hasText = true;
                    }
                }

                if (!hasText)
                    continue;

                var folder = SteamAutoCloudPlanner.Normalize(builder.ToString());
                // A file name at the end ("x/save.sav") is not part of the folder.
                if (Regex.IsMatch(SteamAutoCloudPlanner.Leaf(folder), @"\.[A-Za-z0-9]{2,6}$"))
                    folder = folder.Contains("/") ? folder.Substring(0, folder.LastIndexOf('/')) : "";
                if (folder.Any(char.IsLetter))
                    return folder;
            }

            return "";
        }

        private static string InferPattern(IEnumerable<KeyValuePair<string, string>> files, List<string> evidence)
        {
            var names = new List<(string Name, string Ext, string File)>();
            foreach (var file in files)
            {
                foreach (Match match in FileLiteral.Matches(file.Value))
                {
                    var ext = match.Groups["ext"].Value;
                    if (!NotSaveExtensions.Contains(ext))
                        names.Add((match.Groups["name"].Value, ext.ToLowerInvariant(), file.Key));
                }
            }

            var best = names
                .Where(n => n.Name.IndexOf("save", StringComparison.OrdinalIgnoreCase) >= 0)
                .GroupBy(n => n.Ext)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault();

            if (best == null)
                return "";

            var sample = best.First();
            evidence.Add($"{sample.File} — save file '{sample.Name}' → pattern *.{best.Key}");
            return "*." + best.Key;
        }

        private static string Where(Usage usage) => $"{usage.File.Key}:{usage.Line + 1}";

        private static string Leaf(string folder) => SteamAutoCloudPlanner.Leaf(folder);

        private static string[] SplitLines(string text) => text.Replace("\r\n", "\n").Split('\n');

        private static string StripComment(string line)
        {
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            // Keep "//" that sits inside a string literal (odd number of quotes before it).
            while (comment >= 0 && line.Substring(0, comment).Count(c => c == '"') % 2 == 1)
                comment = line.IndexOf("//", comment + 2, StringComparison.Ordinal);
            return comment < 0 ? line : line.Substring(0, comment);
        }

        private static string Unescape(string literal) =>
            literal.Replace("\\\\", "\u0001").Replace("\\\"", "\"").Replace("\u0001", "\\");

        private static SteamAutoCloudIssue Warn(string code, string message) =>
            new SteamAutoCloudIssue { Code = code, IsWarning = true, Message = message };

        private static SteamAutoCloudIssue Info(string code, string message) =>
            new SteamAutoCloudIssue { Code = code, IsWarning = false, Message = message };
    }
}
