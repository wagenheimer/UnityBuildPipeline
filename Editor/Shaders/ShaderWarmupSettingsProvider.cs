using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    internal static class ShaderWarmupSettingsProvider
    {
        private const string SettingsPath = "Project/Wagenheimer/Shader Warmup";

        private const string About =
@"WHY: a shader compiled the first time it is drawn freezes the game (seen as ANR / App Hang on weak devices).
Unity can compile them at startup from a 'graphics state collection' (.graphicsstate) recorded on a device.
With 'Automate' on, every build fills Project Settings > Graphics for you and restores it afterwards.";

        private const string Steps =
@"1. Turn on 'Automate' and 'Record in development builds'.
2. Make a build with Development Build AND Autoconnect Profiler ticked. Release builds cannot record.
3. Install it on a REAL device, keep the Editor open and connected, and play everything that shows new
   graphics: menus, map, every kind of level, mini games, effects, each quality option.
4. The recording is sent to Assets/ShaderTraces. If nothing arrives, copy it from the device:
   adb pull /sdcard/Android/data/<package name>/files/ShaderTraces
5. Commit the .graphicsstate files. Make a normal release build: it warms them up by itself.

ANY DEVICE? Any model, but a recording only serves the SAME platform and graphics API. Android with
Vulkan and OpenGL ES 3 needs one recording of each. iOS, macOS and Windows each need their own.
RECORD AGAIN after changing shaders, materials or effects, or upgrading Unity / the render pipeline.
Keep one recording per platform + API + quality level and delete outdated ones.
CHECK: in the Profiler, Shader.CreateGPUProgram and CreateGraphicsGraphicsPipelineImpl
should not show up during gameplay.";

        [MenuItem("Tools/Wagenheimer/Build Pipeline/Shader Warmup...", priority = 51)]
        private static void Open() => SettingsService.OpenProjectSettings(SettingsPath);

        [SettingsProvider]
        private static SettingsProvider Create() => new SettingsProvider(SettingsPath, SettingsScope.Project)
        {
            guiHandler = _ => Draw(),
            keywords = new[] { "shader", "warmup", "PSO", "stutter", "hang" }
        };

        private static void Draw()
        {
            EditorGUILayout.HelpBox(About, MessageType.Info);
            if (!ShaderWarmupBuild.IsSupported)
            {
                EditorGUILayout.HelpBox("Needs Unity 6000.5 or newer with built-in startup warmup.", MessageType.Warning);
                return;
            }

            var options = ShaderWarmupBuildSettings.instance;
            EditorGUI.BeginChangeCheck();
            options.automate = EditorGUILayout.ToggleLeft("Automate", options.automate);
            options.recordInDevelopmentBuilds =
                EditorGUILayout.ToggleLeft("Record in development builds", options.recordInDevelopmentBuilds);
            options.statesPerFrame = Mathf.Max(0, EditorGUILayout.IntField(
                new GUIContent("States per frame", "Release warmup batch. Lower = smoother, longer. 0 = all at once."),
                options.statesPerFrame));
            if (EditorGUI.EndChangeCheck()) options.Persist();

            DrawStatus();
            EditorGUILayout.HelpBox(Steps, MessageType.None);
        }

        private static void DrawStatus()
        {
#if UNITY_6000_5_OR_NEWER
            var target = EditorUserBuildSettings.activeBuildTarget;
            var found = ShaderWarmupBuild.CollectionsFor(target);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Recordings for the active platform ({target})", EditorStyles.boldLabel);
            foreach (var api in PlayerSettings.GetGraphicsAPIs(target))
            {
                var count = found.Count(c => c.graphicsDeviceType == api);
                EditorGUILayout.HelpBox(count == 0 ? $"{api}: no recording yet" : $"{api}: {count} recording(s)",
                    count == 0 ? MessageType.Warning : MessageType.Info);
            }
#endif
        }
    }
}
