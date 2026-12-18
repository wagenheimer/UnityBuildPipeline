## UI Toolkit: leading-icon text
Never put an emoji/symbol inline at the start of a `Button.text` (or a lone `Label`) — on Windows the fallback glyph draws wider than it measures and the following text overlaps the icon. Use `BuildPipelineUIStyle.ApplyIconText(button, text)` (and `CreateIconLabel` for title labels) so the icon gets its own reserved box. This is the only supported way to show an icon before a label.

## Single source of truth (2.0)
- `ProjectBuildConfig` is the only source of build settings. Build contexts are created **only** by `BuildContextFactory.Create` (editor, Steam, CLI); never `new BuildContext { ... }` with hand-copied profile fields.
- Defines: `DefineStackResolver` (pure) / `DefineEnvironment.StackFor` (editor) are the only resolution path. The build step, the window, the confirmation dialog, the manifest and the catalog all use it. `BuildContext.ScriptingDefines` holds only the CLI/hook extras — the step applies the profile's presets + `scriptingDefines` itself.
- Language: `BuildLanguageResolver` (one-off override > profile lock > project default). The CLI sends `-language` only as an override.
- New `ProjectBuildConfig`/`PublisherProfile` fields that change old data need a step in `ProjectBuildConfigMigrator` (bump `CurrentSchema`). `schemaVersion` must keep initializer 0 so assets that predate it are detected.
- A package documents its defines in its own `package.json` → `"wagenheimer": { "defines": [...] }` (schema in README ▸ Defines). Never hard-code another package's symbols here.
- New window content is a section (`BuildPipelineSections` + `BuildPipelineWindow.CreateSection`), not a new `EditorWindow`. `WindowSectionsSmokeTests` builds every section; keep it green.
- Validate without opening Unity: compile with the harness (netstandard2.1 + Unity 6 managed DLLs), then run the EditMode suite in a throwaway project that references this package with `file:`.


## Shader warmup (hitches, ANR, "App Hang" inside shader compilation)

Do not write custom warmup code: Unity 6000.5+ has it built in (Project Settings > Graphics > Collection Startup Behavior).
This package only automates it. Code: `Editor/Shaders/`. Options: `ProjectSettings/WagenheimerShaderWarmup.asset`,
edited in Project Settings > Wagenheimer > Shader Warmup (menu Tools/Wagenheimer/Build Pipeline/Shader Warmup...).

- `automate` off (default): builds are untouched.
- Development build + `recordInDevelopmentBuilds`: startup action = Begin Trace, saved to `Assets/ShaderTraces`.
- Otherwise: startup action = Warmup with the `.graphicsstate` assets matching the platform and its graphics APIs.
- GraphicsSettings is restored after the build. A diff in `GraphicsSettings.asset` means a build was interrupted; reopen the project.
- Recording needs a real device, Development Build + Autoconnect Profiler, and someone playing the content. The Editor cannot record for a device.
- One recording per platform + graphics API + quality level. Android Vulkan and OpenGL ES 3 are separate.
- To enable in a project: turn on `automate`, record, commit the `.graphicsstate` files. Never invent or hand-edit them.

## Driving the build from an AI agent (Editor already open)

A project folder holds one Unity Editor, so a batch-mode `BuildCLI.Build` cannot run while the user has the project open.
Use `Editor/CLI/BuildPipelineApi.cs` through the Unity CLI instead — same path as the CLI (`BuildContextFactory.Create` → `BuildPipelineRunner.Execute`),
plain-string arguments, JSON string results, never throws:

```
unity command script eval 'return Wagenheimer.BuildPipeline.Editor.BuildPipelineApi.ListProfiles();' --project-path .
unity command script eval 'return Wagenheimer.BuildPipeline.Editor.BuildPipelineApi.UpsertProfile("publisher=Gamigo;from=Denda;name=Gamigo;language=German;full=true");' --project-path .
unity command script eval 'return Wagenheimer.BuildPipeline.Editor.BuildPipelineApi.StartBuild("profile=Gamigo");' --project-path .
unity command script eval 'return Wagenheimer.BuildPipeline.Editor.BuildPipelineApi.LastResult();' --project-path .
```

- `UpsertProfile` keys: `id`, `publisher`, `platform` (Windows64, Windows32/x86, macOS, Android, iOS, Linux64, WebGL), `from` (clone source), `name`, `full`, `demo`, `splash`, `language` (German/de locks it, `auto` unlocks), `output`, `notes`. Without `id` the match is publisher + platform.
- `StartBuild` keys: `profile` (required), `platform`, `language` (one-off override), `cheat`, `development`, `levelEditor`, `logLevelsInfo`, `outputPath`. It returns `scheduled` at once; the build blocks the Editor (IL2CPP: many minutes). Poll `LastResult()` (`state` running → done). Do not set `--timeout` for the build itself; never enter Play mode meanwhile.
- A profile is the source of truth: lock the language with `language=` on the profile (recorded in the manifest), not with a one-off override.
- The pipeline leaves the profile's `Publisher`/`GameLanguage` in the GameConfig asset and a few PlayerSettings changed. Copy those files before and restore them after if the user keeps working in the Editor.
- For a 32-bit Windows build create a second profile with `platform=Windows32` (`id=<name>-win32`); the package puts it in its own `Windows32` subfolder so it cannot overwrite the x64 build (older versions did not: also give it its own `output` template).
