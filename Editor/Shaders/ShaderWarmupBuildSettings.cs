using UnityEditor;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>Per-project options, stored in ProjectSettings so they are versioned and need no asset.</summary>
    [FilePath("ProjectSettings/WagenheimerShaderWarmup.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ShaderWarmupBuildSettings : ScriptableSingleton<ShaderWarmupBuildSettings>
    {
        public bool automate;
        public bool recordInDevelopmentBuilds = true;
        [Min(0)] public int statesPerFrame = 8;

        public void Persist() => Save(true);
    }
}
