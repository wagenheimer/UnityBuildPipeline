using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Wagenheimer.BuildPipeline.Editor;

namespace Wagenheimer.BuildPipeline.Tests
{
    public sealed class SteamAutoCloudScannerTests
    {
        private const string Company = "Green Sauce Games";
        private const string Product = "Santa's Holiday";

        // Shape used by the Green Sauce games: Roaming on Windows, persistentDataPath elsewhere.
        private const string MainBase = @"
public class MainBase
{
    public string SaveFolder;
    public static string GameNameSaveFolder = ""Santa's Holiday"";

    public string GetSaveFolder()
    {
        if (Application.isEditor || Application.platform == RuntimePlatform.WindowsPlayer)
        {
            var specialFolder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(specialFolder, ""Green Sauce Games\\"" + GameNameSaveFolder + ""\\"");
        }
        else
            return Application.persistentDataPath;
    }
}";

        private const string Main = @"
public class Main
{
    void Save() { var savePath = Path.Combine(SaveFolder, ""gamesave.sav""); File.WriteAllBytes(savePath, bytes); }
    void Log() { var file = Path.Combine(SaveFolder, ""logs.csv""); }
}";

        private static List<KeyValuePair<string, string>> Sources(params (string Path, string Text)[] files) =>
            files.Select(f => new KeyValuePair<string, string>(f.Path, f.Text)).ToList();

        [Test]
        public void Analyze_RoamingPlusPersistentDataPath_FillsAllThreeFoldersAndPattern()
        {
            var result = SteamAutoCloudScanner.Analyze(
                Sources(("Assets/MainBase.cs", MainBase), ("Assets/Main.cs", Main)), Company, Product);

            Assert.That(result.Found, Is.True);
            Assert.That(result.WindowsSubdirectory, Is.EqualTo("Green Sauce Games/Santa's Holiday"));
            Assert.That(result.MacSubdirectory, Is.EqualTo("Green Sauce Games/Santa's Holiday"));
            Assert.That(result.LinuxSubdirectory, Is.EqualTo(".config/unity3d/Green Sauce Games/Santa's Holiday"));
            Assert.That(result.FilePattern, Is.EqualTo("*.sav"));
        }

        [Test]
        public void Analyze_PersistentDataPathOnMac_WarnsToBuildThePathInCode()
        {
            var result = SteamAutoCloudScanner.Analyze(Sources(("Assets/MainBase.cs", MainBase)), Company, Product);

            Assert.That(result.Issues.Any(i => i.Code == "scan-mac-persistent" && i.IsWarning), Is.True);
        }

        [Test]
        public void Analyze_OnlyPersistentDataPath_WarnsAboutLocalLowOnWindows()
        {
            const string code = @"class SaveSystem { string SavePath => Path.Combine(Application.persistentDataPath, ""slot.sav""); }";

            var result = SteamAutoCloudScanner.Analyze(Sources(("Assets/SaveSystem.cs", code)), Company, Product);

            Assert.That(result.WindowsSubdirectory, Is.Empty);
            Assert.That(result.Issues.Any(i => i.Code == "scan-windows-locallow"), Is.True);
            Assert.That(result.LinuxSubdirectory, Is.EqualTo(".config/unity3d/Green Sauce Games/Santa's Holiday"));
        }

        [Test]
        public void Analyze_IgnoresScriptsThatAreNotAboutSaves()
        {
            const string code = @"class Sprites { void Export() { var f = Path.Combine(Application.persistentDataPath, ""sheet.png""); } }";

            var result = SteamAutoCloudScanner.Analyze(Sources(("Assets/Sprites.cs", code)), Company, Product);

            Assert.That(result.Found, Is.False);
            Assert.That(result.Issues.Any(i => i.Code == "scan-nothing"), Is.True);
        }

        [Test]
        public void Analyze_CommentedOutPath_IsIgnored()
        {
            const string code = @"class SaveFolderProvider { // Environment.SpecialFolder.ApplicationData
}";

            var result = SteamAutoCloudScanner.Analyze(Sources(("Assets/Save.cs", code)), Company, Product);

            Assert.That(result.Found, Is.False);
        }

        [Test]
        public void ApplyTo_KeepsExistingValuesForWhatWasNotFound()
        {
            var cfg = new SteamAutoCloudConfig { windowsSubdirectory = "Keep/Me", filePattern = "*.dat" };
            var result = new SteamAutoCloudScanResult { LinuxSubdirectory = ".config/x" };

            result.ApplyTo(cfg);

            Assert.That(cfg.windowsSubdirectory, Is.EqualTo("Keep/Me"));
            Assert.That(cfg.filePattern, Is.EqualTo("*.dat"));
            Assert.That(cfg.linuxSubdirectory, Is.EqualTo(".config/x"));
        }

        [Test]
        public void MigrationPrompt_CarriesEvidenceTargetsAndLegacyFolders()
        {
            var scan = SteamAutoCloudScanner.Analyze(
                Sources(("Assets/MainBase.cs", MainBase), ("Assets/Main.cs", Main)), Company, Product);

            var prompt = SteamAutoCloudMigrationPrompt.Build(scan, Company, Product, "com.gsg.santa", "Assets/Settings/ProjectBuildConfig.asset");

            Assert.That(prompt, Does.Contain("Assets/MainBase.cs:"));
            Assert.That(prompt, Does.Contain("~/Library/Application Support/Green Sauce Games/Santa's Holiday"));
            Assert.That(prompt, Does.Contain("unity.Green Sauce Games.Santa's Holiday"));
            Assert.That(prompt, Does.Contain("~/Library/Application Support/com.gsg.santa"));
            Assert.That(prompt, Does.Contain("NÃO sobrescreva"));
            Assert.That(prompt, Does.Contain("*.sav"));
        }

        [Test]
        public void MigrationPrompt_WithoutScan_FallsBackToUnityFolder()
        {
            var prompt = SteamAutoCloudMigrationPrompt.Build(null, Company, Product, "com.gsg.santa", "Assets/x.asset");

            Assert.That(prompt, Does.Contain("%APPDATA%/Green Sauce Games/Santa's Holiday"));
            Assert.That(prompt, Does.Contain("Nada conclusivo"));
        }

        [Test]
        public void AiPrompt_NamesTheConfigAssetAndUnityFolders()
        {
            var prompt = SteamAutoCloudScanner.AiPrompt(Company, Product, "Assets/Settings/ProjectBuildConfig.asset");

            Assert.That(prompt, Does.Contain("Assets/Settings/ProjectBuildConfig.asset"));
            Assert.That(prompt, Does.Contain(".config/unity3d/Green Sauce Games/Santa's Holiday"));
        }
    }
}
