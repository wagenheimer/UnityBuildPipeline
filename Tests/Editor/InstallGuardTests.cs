using System.Collections.Generic;
using NUnit.Framework;
using Wagenheimer.BuildPipeline.Editor;
using Wagenheimer.BuildPipeline.InstallGuard;

namespace Wagenheimer.BuildPipeline.Tests
{
    /// <summary>Install guard rules: legacy GameConfig detection, the gate define and the migration command.</summary>
    public sealed class InstallGuardTests
    {
        [TestCase("public class GameConfig : ScriptableObject\n{", true)]
        [TestCase("[CreateAssetMenu] public class GameConfig:ScriptableObject {", true)]
        [TestCase("public class SantasHolidayConfig : GameConfig\n{", false)]
        [TestCase("public class GameConfigEditor : Editor", false)]
        [TestCase("", false)]
        public void DetectsTheGamesOwnGameConfig(string source, bool expected)
        {
            Assert.That(InstallGuardRules.IsLegacyGameConfigSource(source), Is.EqualTo(expected));
        }

        [TestCase("public enum Publisher { Steam }", true)]
        [TestCase("public enum GameLanguage { English }", true)]
        [TestCase("namespace MyGame\n{\n public enum Publisher { Steam }\n}", false)]
        [TestCase("public enum PublisherKind { A }", false)]
        public void GlobalPackageEnumsAlsoClash(string source, bool expected)
        {
            Assert.That(InstallGuardRules.ClashesWithPackage(source), Is.EqualTo(expected));
        }

        [TestCase("Plugins/Foo/GameConfig.cs", true)]
        [TestCase("_Game/ThirdParty/GameConfig.cs", true)]
        [TestCase("_Game/Scripts/GameConfig.cs", false)]
        [TestCase("_Game/MyPlugins/GameConfig.cs", false)]
        public void SkipsThirdPartyFoldersRelativeToAssets(string path, bool expected)
        {
            Assert.That(InstallGuardRules.IsSkippedPath(path), Is.EqualTo(expected));
        }

        [TestCase("", InstallGuardRules.Define)]
        [TestCase("A;B", "A;B;" + InstallGuardRules.Define)]
        [TestCase(" A , B ", "A;B;" + InstallGuardRules.Define)]
        [TestCase("A;" + InstallGuardRules.Define, "A;" + InstallGuardRules.Define)]
        public void AddsTheGateDefineOnce(string symbols, string expected)
        {
            Assert.That(InstallGuardRules.WithDefine(symbols), Is.EqualTo(expected));
        }

        [Test]
        public void GateDefineMatchIsExact()
        {
            Assert.That(InstallGuardRules.HasDefine("WAGENHEIMER_BUILDPIPELINE_X"), Is.False);
            Assert.That(InstallGuardRules.HasDefine("wagenheimer_buildpipeline"), Is.False);
            Assert.That(InstallGuardRules.HasDefine("A;" + InstallGuardRules.Define), Is.True);
        }

        [Test]
        public void MigrationCommandQuotesPathsWithApostrophes()
        {
            string command = InstallGuardRules.MigrationCommand(@"C:\Pkg\Tools\migrate-legacy-project.ps1", @"K:\Games\Santa's Holiday");

            Assert.That(command, Does.Contain(@"& 'C:\Pkg\Tools\migrate-legacy-project.ps1'"));
            Assert.That(command, Does.Contain(@"-ProjectPath 'K:\Games\Santa''s Holiday' -Apply"));
            Assert.That(command, Does.StartWith("[Console]::OutputEncoding"));
        }

        [Test]
        public void TypographicQuotesAreDoubledToo()
        {
            Assert.That(InstallGuardRules.QuotePowerShell("a’b"), Is.EqualTo("'a’’b'"));
        }

        [TestCase("-WAGENHEIMER_BUILDPIPELINE")]
        [TestCase("!wagenheimer_buildpipeline")]
        public void RemovalFormsAndCaseCannotDropTheGateDefine(string removal)
        {
            var profile = new PublisherProfile(Publisher.GoogleAndroidFree, "Google Free", PlatformType.Android, full: false) { id = "gp-free" };
            profile.scriptingDefines = new List<string> { removal };

            var stack = DefineStackResolver.Resolve(null, profile, new[] { InstallGuardRules.Define }, null, new[] { removal });

            Assert.That(stack.Final, Is.EqualTo(new[] { InstallGuardRules.Define }));
            Assert.That(stack.Removed, Is.Empty);
        }

        [Test]
        public void ProfilesCannotRemoveTheGateDefine()
        {
            var profile = new PublisherProfile(Publisher.GoogleAndroidFree, "Google Free", PlatformType.Android, full: false) { id = "gp-free" };
            profile.scriptingDefines = new List<string> { "!" + InstallGuardRules.Define, "!ADS" };

            var stack = DefineStackResolver.Resolve(null, profile, new[] { "ADS;" + InstallGuardRules.Define });

            Assert.That(stack.Final, Is.EqualTo(new[] { InstallGuardRules.Define }));
            Assert.That(stack.Removed, Is.EqualTo(new[] { "ADS" }));
        }
    }
}
