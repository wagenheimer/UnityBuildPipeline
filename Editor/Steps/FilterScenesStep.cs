using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Wagenheimer.BuildPipeline.Editor
{
    public class FilterScenesStep : IPreBuildStep
    {
        public int Order => 40;

        public bool ExecutePreBuild(BuildContext context)
        {
            var scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToList();

            var pubSplash = context.Config != null ? context.Config.publisherSplashScenePath : "Assets/_Game/Scenes/publishersplash.unity";
            var defSplash = context.Config != null ? context.Config.defaultSplashScenePath : "Assets/_Game/Scenes/splash.unity";
            var editorScene = context.Config != null ? context.Config.levelEditorScenePath : "Assets/_Game/Scenes/editor.unity";

            scenes.Remove(pubSplash);
            scenes.Remove(defSplash);

            var needsSplash = context.PublisherProfile != null && context.PublisherProfile.requiresSplash;
            if (needsSplash)
            {
                scenes.Insert(0, pubSplash);
            }

            // Desktop builds open on the default splash. A project may not have that scene any more, and Unity refuses the
            // whole build over one path that does not exist, so the build then starts on its own first scene.
            if (context.Platform != PlatformType.iOS && context.Platform != PlatformType.Android)
            {
                if (SceneExists(defSplash))
                    scenes.Insert(needsSplash ? 1 : 0, defSplash);
                else
                    context.Log($"No default splash scene at '{defSplash}': the build starts without it.");
            }

            if (!context.LevelEditor)
            {
                scenes.Remove(editorScene);
            }

            context.ResolvedScenes = scenes;
            context.Log($"Configured {scenes.Count} scenes for build (Splash: {needsSplash}, LevelEditor: {context.LevelEditor})");
            return true;
        }

        /// <summary>True when the path is a scene of the project (an empty or stale path is not).</summary>
        internal static bool SceneExists(string path) =>
            !string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
    }
}
