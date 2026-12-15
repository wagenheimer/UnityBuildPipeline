using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Wagenheimer.BuildPipeline.Editor;

namespace Wagenheimer.BuildPipeline.Tests
{
    public sealed class ItchProfileAdvisorTests
    {
        private ProjectBuildConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<ProjectBuildConfig>();
            _config.gameFolderName = "Game";
            _config.publishers = new List<PublisherProfile>
            {
                new PublisherProfile(Publisher.ItchIO, "itch.io", PlatformType.Windows64, false, true, false)
                {
                    id = "ItchIO",
                    bundleIdentifier = "com.gsg.game",
                    scriptingBackend = ScriptingImplementation.IL2CPP,
                    scriptingDefines = new List<string> { "ITCH_BUILD" }
                },
                new PublisherProfile(Publisher.Steam, "Steam", PlatformType.macOS, false, true, false) { id = "steam-mac" }
            };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        [Test]
        public void ItchProfile_IsNotSteam()
        {
            Assert.That(_config.publishers[0].IsItchProfile, Is.True);
            Assert.That(_config.publishers[0].IsSteamProfile, Is.False);
            Assert.That(_config.publishers[1].IsItchProfile, Is.False);
        }

        [Test]
        public void MissingDesktopPlatforms_WindowsOnly_ListsMacAndLinux()
        {
            Assert.That(ItchProfileAdvisor.MissingDesktopPlatforms(_config),
                Is.EqualTo(new[] { PlatformType.macOS, PlatformType.Linux64 }));
        }

        [Test]
        public void MissingDesktopPlatforms_IgnoresHiddenProfiles()
        {
            _config.publishers[0].hidden = true;
            Assert.That(ItchProfileAdvisor.MissingDesktopPlatforms(_config), Has.Member(PlatformType.Windows64));
        }

        [Test]
        public void Create_CopiesTheExistingProfileWithMonoAndItchId()
        {
            var mac = ItchProfileAdvisor.Create(_config, PlatformType.macOS);

            Assert.That(mac.publisher, Is.EqualTo(Publisher.ItchIO));
            Assert.That(mac.isSteam, Is.False);
            Assert.That(mac.platform, Is.EqualTo(PlatformType.macOS));
            Assert.That(mac.id, Is.EqualTo("itch-mac"));
            Assert.That(mac.scriptingBackend, Is.EqualTo(ScriptingImplementation.Mono2x));
            Assert.That(mac.bundleIdentifier, Is.EqualTo("com.gsg.game"));
            Assert.That(mac.scriptingDefines, Is.EqualTo(new[] { "ITCH_BUILD" }));
        }

        [Test]
        public void Create_WithoutTemplate_StartsFromDefaultItchProfile()
        {
            _config.publishers.RemoveAt(0);
            var linux = ItchProfileAdvisor.Create(_config, PlatformType.Linux64);

            Assert.That(linux.publisher, Is.EqualTo(Publisher.ItchIO));
            Assert.That(linux.id, Is.EqualTo("itch-linux"));
            Assert.That(linux.outputSubfolder, Is.EqualTo("Publishers/ItchIO/{GameFolder}/"));
        }

        [Test]
        public void ItchProfiles_GetPlatformSubfolders()
        {
            var windows = _config.publishers[0];
            var mac = ItchProfileAdvisor.Create(_config, PlatformType.macOS);

            Assert.That(ProfileOutputPaths.EffectiveSubfolder(windows, PlatformType.Windows64, _config),
                Is.EqualTo("Publishers/ItchIO/Game/Windows"));
            Assert.That(ProfileOutputPaths.EffectiveSubfolder(mac, PlatformType.macOS, _config),
                Is.EqualTo("Publishers/ItchIO/Game/Mac"));
        }

        [Test]
        public void AutoDefines_ItchProfileDisablesSteamworks()
        {
            var defines = DefineEnvironment.AutoDefines(_config.publishers[0], steamworksPresent: true);

            Assert.That(defines.Count, Is.EqualTo(1));
            Assert.That(defines[0].Symbol, Is.EqualTo(DefineEnvironment.DisableSteamworksDefine));
            Assert.That(defines[0].Removes, Is.False);
        }

        [TestCase("https://greensaucegames.itch.io/santas-holiday", "greensaucegames", "santas-holiday")]
        [TestCase("greensaucegames.itch.io/santas-holiday/", "greensaucegames", "santas-holiday")]
        [TestCase("https://GreenSauceGames.itch.io/Santas-Holiday?secret=1#x", "greensaucegames", "santas-holiday")]
        public void TryParsePageUrl_ReadsUserAndGame(string url, string user, string game)
        {
            Assert.That(ItchUploadConfig.TryParsePageUrl(url, out string parsedUser, out string parsedGame), Is.True);
            Assert.That(parsedUser, Is.EqualTo(user));
            Assert.That(parsedGame, Is.EqualTo(game));
        }

        [TestCase("")]
        [TestCase("https://itch.io/game/edit/5610563")]
        [TestCase("https://greensaucegames.itch.io/")]
        [TestCase("https://store.steampowered.com/app/1199780")]
        public void TryParsePageUrl_RejectsOtherUrls(string url)
        {
            Assert.That(ItchUploadConfig.TryParsePageUrl(url, out _, out _), Is.False);
        }

        [Test]
        public void ChannelFor_FallsBackToItchConventions()
        {
            var upload = new ItchUploadConfig { itchUser = "u", itchGame = "g", channelMac = " " };

            Assert.That(upload.Target, Is.EqualTo("u/g"));
            Assert.That(upload.ChannelFor(PlatformType.Windows64), Is.EqualTo("windows"));
            Assert.That(upload.ChannelFor(PlatformType.macOS), Is.EqualTo("osx"));
            Assert.That(upload.ChannelFor(PlatformType.Linux64), Is.EqualTo("linux"));
            Assert.That(upload.ChannelFor(PlatformType.Android), Is.Empty);
        }
    }
}
