using NUnit.Framework;
using UnityEngine;
using Wagenheimer.BuildPipeline;
using Wagenheimer.BuildPipeline.Editor;

namespace Wagenheimer.BuildPipeline.Tests
{
    /// <summary>The scene list of a build: a splash scene that the project does not have must never get in.</summary>
    public sealed class FilterScenesStepTests
    {
        private const string MissingSplash = "Assets/DoesNotExist/splash.unity";

        // Desktop is where it broke: phones never get the default splash.
        [TestCase(PlatformType.Windows64)]
        [TestCase(PlatformType.macOS)]
        [TestCase(PlatformType.Linux64)]
        [TestCase(PlatformType.Android)]
        public void AMissingDefaultSplashIsLeftOut(PlatformType platform)
        {
            var config = ScriptableObject.CreateInstance<ProjectBuildConfig>();
            config.defaultSplashScenePath = MissingSplash;
            var context = new BuildContext
            {
                Config = config,
                Platform = platform,
                PublisherProfile = new PublisherProfile(Publisher.Steam, "Test", platform)
            };

            new FilterScenesStep().ExecutePreBuild(context);

            Assert.That(context.ResolvedScenes, Has.No.Member(MissingSplash));
            Object.DestroyImmediate(config);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(MissingSplash)]
        public void APathWithoutASceneDoesNotExist(string path) =>
            Assert.That(FilterScenesStep.SceneExists(path), Is.False);
    }
}
