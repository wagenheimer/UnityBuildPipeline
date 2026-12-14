using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Fills Unity's built-in "Collection Startup Behavior" (Project Settings > Graphics) for each build:
    /// development builds record graphics state collections, release builds warm up the matching ones.
    /// The project's values are restored after the build. See AGENTS.md, "Shader warmup".
    /// </summary>
    internal sealed class ShaderWarmupBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string BackupKey = "Wagenheimer.ShaderWarmup.Backup";

        private const string Action = "m_CollectionStartupAction";
        private const string Main = "m_GraphicsStateCollection";
        private const string Additional = "m_AdditionalWarmupCollections";
        private const string TracePath = "m_TraceSavePath";
        private const string SendToEditor = "m_TraceSendToEditor";
        private const string Async = "m_WarmupAsync";
        private const string PerFrame = "m_WarmupProgressivelyLimit";

        public int callbackOrder => 100;

        /// <summary>True on Unity versions that have the built-in startup warmup.</summary>
        public static bool IsSupported
        {
            get
            {
#if UNITY_6000_5_OR_NEWER
                return Settings().FindProperty(Action) != null;
#else
                return false;
#endif
            }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            var options = ShaderWarmupBuildSettings.instance;
            if (!options.automate) return;
            if (!IsSupported)
            {
                Debug.LogWarning("[ShaderWarmup] This Unity version has no built-in startup warmup; nothing changed.");
                return;
            }

#if UNITY_6000_5_OR_NEWER
            Restore();
            var target = report.summary.platform;
            var record = options.recordInDevelopmentBuilds
                         && (report.summary.options & BuildOptions.Development) != 0;
            var matches = record ? new List<GraphicsStateCollection>() : CollectionsFor(target);

            if (!record && matches.Count == 0)
            {
                Debug.LogWarning($"[ShaderWarmup] No recording for {target}; this build does not warm up. "
                                 + "See Project Settings > Wagenheimer > Shader Warmup.");
                return;
            }

            var settings = Settings();
            Backup(settings);

            if (record)
            {
                SetAction(settings, "Trace", 1);
                settings.FindProperty(TracePath).stringValue = $"ShaderTraces/{target}_{DateTime.Now:yyyyMMdd_HHmmss}";
                settings.FindProperty(SendToEditor).boolValue = true;
                Debug.Log("[ShaderWarmup] Development build: recording graphics states.");
            }
            else
            {
                SetAction(settings, "Warm", 2);
                settings.FindProperty(Main).objectReferenceValue = matches[0];
                var list = settings.FindProperty(Additional);
                list.arraySize = matches.Count - 1;
                for (var i = 1; i < matches.Count; i++)
                    list.GetArrayElementAtIndex(i - 1).objectReferenceValue = matches[i];
                settings.FindProperty(Async).boolValue = true;
                settings.FindProperty(PerFrame).intValue = options.statesPerFrame;
                Debug.Log($"[ShaderWarmup] Warming up {matches.Count} collection(s) on {target}.");
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            // GUI: roda quando o build (sincrono) retorna, tambem quando falha.
            EditorApplication.delayCall += Restore;
#endif
        }

        /// <summary>
        /// Restaura as configuracoes logo apos o build. Precisa existir: em `-batchmode -quit`
        /// o <c>EditorApplication.delayCall</c> do preprocess **nunca executa**, e o projeto ficaria
        /// com "Collection Startup Action = Trace" gravado, fazendo todo build seguinte tracear no
        /// startup (medido: 10,8 s por frame) e brigando com qualquer trace manual.
        /// </summary>
        public void OnPostprocessBuild(BuildReport report) => RestoreInternal(true);

#if UNITY_6000_5_OR_NEWER
        /// <summary>Every recording in the project, for any platform.</summary>
        public static List<GraphicsStateCollection> AllCollections() =>
            AssetDatabase.FindAssets("t:GraphicsStateCollection", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>)
                .Where(c => c != null)
                .ToList();

        public static List<GraphicsStateCollection> CollectionsFor(BuildTarget target)
        {
            var platform = PlatformOf(target);
            var apis = PlayerSettings.GetGraphicsAPIs(target);
            return AllCollections()
                .Where(c => c.runtimePlatform == platform && apis.Contains(c.graphicsDeviceType))
                .ToList();
        }

        public static RuntimePlatform? PlatformOf(BuildTarget target) => target switch
        {
            BuildTarget.Android => RuntimePlatform.Android,
            BuildTarget.iOS => RuntimePlatform.IPhonePlayer,
            BuildTarget.tvOS => RuntimePlatform.tvOS,
            BuildTarget.StandaloneWindows or BuildTarget.StandaloneWindows64 => RuntimePlatform.WindowsPlayer,
            BuildTarget.StandaloneOSX => RuntimePlatform.OSXPlayer,
            BuildTarget.StandaloneLinux64 => RuntimePlatform.LinuxPlayer,
            _ => null
        };
#endif

        private static SerializedObject Settings() => new SerializedObject(GraphicsSettings.GetGraphicsSettings());

        private static void SetAction(SerializedObject settings, string nameContains, int fallback)
        {
            var property = settings.FindProperty(Action);
            if (property.propertyType == SerializedPropertyType.Enum)
            {
                var index = Array.FindIndex(property.enumNames, n => n.Contains(nameContains));
                property.enumValueIndex = index >= 0 ? index : fallback;
            }
            else property.intValue = fallback;
        }

        [Serializable]
        private sealed class Snapshot
        {
            public int action;
            public string main = "";
            public List<string> additional = new List<string>();
            public string tracePath = "";
            public bool sendToEditor;
            public bool async;
            public int perFrame;
        }

        private static void Backup(SerializedObject settings)
        {
            static string Id(UnityEngine.Object o) => o == null ? "" : AssetDatabase.GetAssetPath(o);

            var list = settings.FindProperty(Additional);
            var snapshot = new Snapshot
            {
                action = settings.FindProperty(Action).intValue,
                main = Id(settings.FindProperty(Main).objectReferenceValue),
                tracePath = settings.FindProperty(TracePath).stringValue,
                sendToEditor = settings.FindProperty(SendToEditor).boolValue,
                async = settings.FindProperty(Async).boolValue,
                perFrame = settings.FindProperty(PerFrame).intValue
            };
            for (var i = 0; i < list.arraySize; i++)
                snapshot.additional.Add(Id(list.GetArrayElementAtIndex(i).objectReferenceValue));
            EditorPrefs.SetString(Key, JsonUtility.ToJson(snapshot));
        }

        private static string Key => BackupKey + "." + Application.dataPath;

        [InitializeOnLoadMethod]
        private static void RestoreAfterInterruptedBuild() => EditorApplication.delayCall += Restore;

        private static void Restore() => RestoreInternal(false);

        private static void RestoreInternal(bool force)
        {
            if (!force && UnityEditor.BuildPipeline.isBuildingPlayer) return;
            if (!EditorPrefs.HasKey(Key)) return;

            static UnityEngine.Object Load(string path) =>
                string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadMainAssetAtPath(path);

            var snapshot = JsonUtility.FromJson<Snapshot>(EditorPrefs.GetString(Key));
            var settings = Settings();
            settings.FindProperty(Action).intValue = snapshot.action;
            settings.FindProperty(Main).objectReferenceValue = Load(snapshot.main);
            var list = settings.FindProperty(Additional);
            list.arraySize = snapshot.additional.Count;
            for (var i = 0; i < list.arraySize; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = Load(snapshot.additional[i]);
            settings.FindProperty(TracePath).stringValue = snapshot.tracePath;
            settings.FindProperty(SendToEditor).boolValue = snapshot.sendToEditor;
            settings.FindProperty(Async).boolValue = snapshot.async;
            settings.FindProperty(PerFrame).intValue = snapshot.perFrame;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorPrefs.DeleteKey(Key);
        }
    }
}
