using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Wagenheimer.BuildPipeline.Editor;

namespace Wagenheimer.BuildPipeline.Tests
{
    public sealed class SteamProfileAdvisorDesktopTests
    {
        private ProjectBuildConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<ProjectBuildConfig>();
            _config.publishers = new List<PublisherProfile>
            {
                new PublisherProfile(Publisher.Steam, "Steam", PlatformType.Windows64, false, true, false)
                {
                    id = "Steam",
                    bundleIdentifier = "com.gsg.game",
                    scriptingBackend = ScriptingImplementation.IL2CPP,
                    scriptingDefines = new List<string> { "STEAM_BUILD" }
                }
            };
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        [Test]
        public void MissingDesktopPlatforms_WindowsOnly_ListsMacAndLinux()
        {
            Assert.That(SteamProfileAdvisor.MissingDesktopPlatforms(_config),
                Is.EqualTo(new[] { PlatformType.macOS, PlatformType.Linux64 }));
        }

        [Test]
        public void CreateForPlatform_CopiesTheWindowsProfileWithMono()
        {
            var mac = SteamProfileAdvisor.CreateForPlatform(_config, _config.publishers[0], PlatformType.macOS);

            Assert.That(mac.platform, Is.EqualTo(PlatformType.macOS));
            Assert.That(mac.id, Is.EqualTo("Steam-Mac"));
            Assert.That(mac.displayName, Is.EqualTo("Steam (macOS)"));
            Assert.That(mac.isSteam, Is.True);
            Assert.That(mac.bundleIdentifier, Is.EqualTo("com.gsg.game"));
            Assert.That(mac.scriptingDefines, Is.EqualTo(new[] { "STEAM_BUILD" }));
            Assert.That(mac.scriptingBackend, Is.EqualTo(ScriptingImplementation.Mono2x));
            Assert.That(mac.scriptingDefines, Is.Not.SameAs(_config.publishers[0].scriptingDefines));
        }

        [Test]
        public void FindGaps_WithAllThreePlatforms_HasNoDesktopGap()
        {
            _config.publishers.Add(SteamProfileAdvisor.CreateForPlatform(_config, _config.publishers[0], PlatformType.macOS));
            _config.publishers.Add(SteamProfileAdvisor.CreateForPlatform(_config, _config.publishers[0], PlatformType.Linux64));

            Assert.That(SteamProfileAdvisor.MissingDesktopPlatforms(_config), Is.Empty);
            Assert.That(SteamProfileAdvisor.FindGaps(_config), Is.Empty);
        }
    }
}
