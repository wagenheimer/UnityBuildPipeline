# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [3.12.1] - 2026-12-29

### Fixed
- leave a missing default splash scene out of desktop builds

## [3.12.0] - 2026-12-28

### Added
- add playerFileName to publisher profiles for stores that open a fixed file name

## [3.11.2] - 2026-12-25

### Fixed
- stop the define scan before the editor quits or reloads scripts (#1)

## [3.11.1] - 2026-12-22

### Fixed
- add missing .meta for BuildPipelineApi.cs

## [3.11.0] - 2026-12-18

### Added
- BuildPipelineApi para agentes de IA e pasta própria para builds Windows 32 bits

## [Unreleased]

### Added
- `BuildPipelineApi`: configure profiles (`UpsertProfile`) and build (`StartBuild`/`LastResult`/`ListProfiles`) from an open Editor via `unity command script eval`, for AI agents; documented in AGENTS.md

### Fixed
- a `Windows32` profile of any publisher now builds into its own `Windows32` folder; before, only Steam/itch.io profiles did and a 32-bit build overwrote its x64 sibling in place

## [3.10.2] - 2026-12-15

### Fixed
- normalize resolved output paths and update profile tests

## [3.10.1] - 2026-12-15

### Changed
- Adicionar alvo itch.io: perfis por plataforma, secao na janela e bloco itchUpload no catalogo

## [3.10.0] - 2026-12-14

### Added
- Alvo **itch.io**: `ItchUploadConfig` em `ProjectBuildConfig.itchUpload` (usuário, slug da página e um canal do butler por plataforma: `windows`, `osx`, `linux`). Sem segredo no asset: a API key fica no cofre do AppDeployHub.
- Seção **Distribute ▸ itch.io** na janela: colar a URL da página preenche usuário/slug, canais e o estado dos perfis por plataforma, com botão para criar os que faltam.
- `ItchProfileAdvisor`: um perfil itch.io por plataforma desktop (`itch-windows`, `itch-mac`, `itch-linux`), copiando defines e bundle do perfil itch.io existente; macOS e Linux em Mono.
- Catálogo: bloco `itchUpload` (destino `user/game`, URL, canais e o perfil de cada plataforma) e `isItch` em cada perfil, lidos pelo AppDeployHub para o `butler push`.
- Tag `itch` nos perfis itch.io (regras de define).

### Changed
- Perfis itch.io agora geram em pasta fixa por plataforma, como os da Steam: `Publishers/ItchIO/{GameFolder}/Windows|Mac|Linux`, sem a subpasta datada. Assim cada canal do butler aponta sempre para a mesma pasta. Builds itch.io antigos ficam na pasta datada de antes.
## [3.9.1] - 2026-12-14

## [3.9.0] - 2026-12-14

### Added
- `DevicePsoTracer` (runtime, define `WAGENHEIMER_PSO_UPLOAD` em conjunto com `WAGENHEIMER_PSO_TRACE`): depois de salvar a colecao, envia opcionalmente o `.graphicsstate` e o `Player.log` (se existir) para `POST /api/runtime-artifacts` do AppDeployHub Forge via `UnityWebRequest` multipart (timeout 20 s, 1 retry, logs claros, sem travar o jogo). A URL, a API key e o app vem de um TextAsset gerado no build (`Resources/ForgePsoUploadConfig`, chaves `WAGENHEIMER_PSO_UPLOAD_URL/KEY/APP`); se faltar alguma, apenas loga e nao envia. Permite coletar PSO em iPad instalado pelo TestFlight, sem USB/Xcode.


## [3.8.1] - 2026-12-14

### Changed
- Adicionar diagnostico de warm-up de shader e corrigir restore em build batch

## [3.8.0] - 2026-12-13

### Added
- `ShaderCompileMonitor` (runtime): mede tempo de frame por janela de loading, marca frames de engasgo (> 50 ms) e resume cada transicao de cena. Baseado em tempo de frame, nao em `ProfilerRecorder` ÔÇö medido que o recorder de marcador nao zera por frame e produz contagem falsa.
- `LoadingWarmupWindow` (runtime): janela de settle que mantem a cena recem-carregada desenhando atras do overlay preto ate os frames pararem de engasgar. Caminho util para APIs sem PSO (OpenGL ES, D3D11, WebGL) e rede de seguranca onde ha PSO.
- `ShaderInventoryReport` (Editor > Shaders): fecha o conjunto de materiais/shaders por cena de build sem abrir cena e escreve `Docs/ShaderInventory.md` + `.csv`, para decidir strip e ordem de aquecimento.
- `Tools/capture-android-log.ps1`: abre o app instalado, captura logcat + `Player.log` do aparelho e resume as linhas de warm-up.
- `DevicePsoTracer` (runtime, define `WAGENHEIMER_PSO_TRACE`): grava uma `GraphicsStateCollection` no aparelho e salva em `Application.persistentDataPath`, para puxar com `adb pull`. Resolve o `m_TraceSavePath` nativo, que e' relativo e nao e' gravavel no Android. Salva sozinho apos `TraceSeconds` e em `OnApplicationPause`, entao force-stop nao perde o trace.

### Corrigido
- `ShaderWarmupBuild` nao restaurava as configuracoes em build `-batchmode -quit`: o `EditorApplication.delayCall` do `OnPreprocessBuild` nunca executava, entao `m_CollectionStartupAction` ficava gravado como **Trace** e todo build seguinte traceava no startup (medido: 10,8 s por frame) e conflitava com trace manual (`It is invalid to call GraphicsStateCollection::BeginTrace while a collection is currently tracing`). Agora a restauracao acontece em `IPostprocessBuildWithReport`, dentro do proprio build.

### Notas de versao
- `GraphicsStateCollection`: `UnityEngine.Rendering` no 6000.7; era `UnityEngine.Experimental.Rendering` no 6000.3.
- `DEVELOPMENT_BUILD` esta deprecado como diretiva (`UAC0009`) no 6000.7 ÔÇö use `Debug.isDebugBuild` em runtime.
- `ProfilerRecorder` de marcador nao zera por frame: nao serve para contar "compilou neste frame".

## [3.7.2] - 2026-12-13

### Changed
- docs: point Buy Me a Coffee link to profile

## [3.7.1] - 2026-12-12

### Changed
- docs: add Buy Me a Coffee link

## [3.7.0] - 2026-12-11

### Added
- show the debug overlay through the shared Debug Kit

## [3.6.1] - 2026-12-11

### Fixed
- debug overlay no longer throws with the new Input System only; confirm before removing a define preset

## [3.6.0] - 2026-12-09

### Added
- automate Unity's built-in shader warmup per build

## [3.5.1] - 2026-12-08

### Fixed
- compile macOS IL2CPP profiles with Mono on non-Mac editors

## [3.5.0] - 2026-12-08

### Added
- check that every profile compiles without building

## [3.4.2] - 2026-12-08

### Fixed
- disable Steamworks on non-Steam desktop profiles

## [3.4.1] - 2026-12-06

### Fixed
- write the real App ID into the generated SteamManager

## [3.4.0] - 2026-12-05

### Added
- hide this debug overlay with the shared Wagenheimer switch

## [3.3.1] - 2026-12-03

### Fixed
- document the stale-import CS0246 after a package update
- republish so Unity re-imports the Auto-Cloud scanner scripts

## [3.3.0] - 2026-12-02

### Added
- generate a save-migration prompt for cloud-safe save folders

## [3.2.0] - 2026-12-02

### Added
- detect Auto-Cloud save folders and add macOS/Linux Steam profiles

## [3.1.0] - 2026-11-29

### Added
- auto-fix define rules and more validator findings

## [3.0.0] - 2026-11-29

### Added
- gate Runtime/Editor/Tests assemblies on WAGENHEIMER_BUILDPIPELINE
- add install guard that enables the package via WAGENHEIMER_BUILDPIPELINE

## [2.19.2] - 2026-11-28

### Changed
- chore: re-slot menu under Tools/Wagenheimer

## [Unreleased]

### Added
- install guard: a zero-reference editor assembly that runs before the rest of the package. It adds the global define `WAGENHEIMER_BUILDPIPELINE` to every build target group, or, when the game still has its own `GameConfig.cs`, asks to migrate, runs `Tools/migrate-legacy-project.ps1 -Apply` from the editor and only then adds the define. Menu: **Tools Ôû© Wagenheimer Ôû© Build Pipeline Ôû© Migrate Legacy GameConfig...**
- `WAGENHEIMER_BUILDPIPELINE` is declared in `package.json` and protected: profile/preset/CLI removals (`!WAGENHEIMER_BUILDPIPELINE`) are ignored
- auto-fix for more validator findings: required package define missing (adds it), forbidden define present (adds `!X`), ATT define on a non-iOS profile, language locked to AutoDetect, profile without name, publisher/platform mismatch, Steam-looking profile not flagged as Steam. Each *Corrigir* button explains what it does in its tooltip
- health bar: **­ƒöº Auto-fix N** chip applies every unambiguous fix at once (with Undo)
- `package.json` declares the `GameConfig`/`Publisher`/`GameLanguage`/`GameVersion` migration, so PackageHub's script conflict check hands those to the migration wizard instead of deleting the game's copy

### Changed
- **Breaking (needs the define):** the Runtime, Editor and Tests assemblies now have `defineConstraints: ["WAGENHEIMER_BUILDPIPELINE"]`, so a legacy game keeps compiling right after the install and the guard can migrate it. Projects already on the package must have the define before they get this change (the guard alone adds it in a release without the constraint)

### Fixed
- the *Matriz & valida├º├úo* tab validated without the define registry: the header showed define-rule warnings (e.g. `AMAZON_STORE` required for the Amazon profiles) that the tab listed as 0, with no fix button
- `GameConfig.cursorTexture` reads the legacy `CursorTexture` value (`FormerlySerializedAs`)
- `migrate-legacy-project.ps1` is saved with a UTF-8 BOM: Windows PowerShell 5.1 read it as cp1252 and garbled every accented message and the comments it writes into the generated `<Game>Config` subclass

### Changed
- menu: the package's items now sit on a fixed alphabetical slot under **Tools Ôû© Wagenheimer** (Package Hub first, Check for Updates last); internal order unchanged

## [2.19.1] - 2026-11-13

### Fixed
- remove orphan build.log.meta and Logs/upm.log.meta

## [2.19.0] - 2026-11-12

### Added
- add GameLanguage.AsLocalizationName for I2 language names

## [2.18.1] - 2026-11-12

### Changed
- chore: ignore Git Bash crash dumps (*.stackdump)

## [2.18.0] - 2026-11-12

### Added
- testar conexao + baixar keystore pela janela e por menu

## [2.17.1] - 2026-11-12

### Fixed
- retry com backoff quando o cofre responde 429/5xx

## [2.17.0] - 2026-11-12

### Added
- explain undocumented defines with suggested descriptions/rules, define health card, Steam profile advisor

## [2.16.0] - 2026-11-05

### Added
- Steam Ôû© **Steam Auto-Cloud** card: declares the save folder per OS and renders the exact Steamworks table
  (one WinAppDataRoaming Root Path + macOS/Linux Root Overrides with "Replace path") with copy-to-clipboard.
- `SteamAutoCloudPlanner`: checks that split the save in the cloud (empty folders, Unity's macOS
  `persistentDataPath` flip-flop, bundle-id folder, `~/Library/Caches`, broad pattern, Windows-invalid characters
  in the namespace, different leaf per OS) ÔÇö shown in the card and in `ValidateProfiles`/pre-build gate as warnings.
- "Check this machine": probes the declared folder on the OS running the Editor and lists the matching save files.
- README Ôû© Steam Auto-Cloud: the game-side path pattern, the Steamworks rows and the `testappcloudpaths` test.

## [2.15.7] - 2026-11-09

### Fixed
- resolve the vault API key on the main thread (STORM-TALE-2)

## [2.15.6] - 2026-11-05

### Fixed
- resolve -buildProfile decorated with the platform (e.g. 'GameHouse (Win32)')

## [2.15.4] - 2026-11-05

## [2.15.3] - 2026-11-05

### Fixed
- fallback automatico de IL2CPP para Mono2x no macOS Editor ao compilar Windows Standalone
- suporte ao argumento CLI -scriptingBackend

## [2.15.2] - 2026-11-05

### Fixed
- leave Unity do-not-ship folders out of the build zip

## [2.15.1] - 2026-11-05

### Fixed
- compile without Android build support

## [2.15.0] - 2026-11-05

## [2.14.0] - 2026-11-04

### Added
- publisher splash: `CopyPublisherSplashStep` reads `CW_SPLASH_FOLDER` (splash library synced by the AppDeployHub Forge agent) before the local `splashMasterFolder`, matches `splash_<publisher>` case-insensitively and accepts `.png`. Mac builds no longer ship without the publisher splash.
- catalog: each profile exports `scriptingBackend` (`Mono2x`/`IL2CPP`) so the Forge can show it and warn about Windows IL2CPP on a Mac agent.
- new UI Toolkit build confirmation dialog (`BuildConfirmationWindow`) with platform accent, summary cards, color-coded chips for flags/backend/defines (by layer), a scrollable final-define list, profile notes, copy-path action and a sticky footer. Replaces `EditorUtility.DisplayDialog`, which truncated long define lists; still synchronous through `ShowModalUtility` and falls back to the native dialog if it cannot be shown. Batch confirmation uses the same window.

## [2.13.0] - 2026-11-04

### Added
- add `PlatformType.Windows32` (Standalone Windows x86 / 32-bit) profiles: maps to `BuildTarget.StandaloneWindows`, builds a `.exe` into the profile folder, and is handled by the splash, cleanup, tags, history, matrix default and Steam platform-folder logic. The enum value is appended so existing serialized profiles keep their platform.

## [2.12.0] - 2026-11-03

### Added
- add steam-all composite profile to catalog so Forge can trigger full Steam deploy directly

## [2.11.1] - 2026-11-03

### Fixed
- add missing .meta file for SteamCmdInstaller and fix lambda closure in installBtn

## [2.11.0] - 2026-11-03

### Added
- add one-click Build All & Upload to Steam action button

## [2.10.0] - 2026-11-03

### Added
- add steamcmd auto-installer, macos support, catalog metadata, and headless cli methods

## [2.9.4] - 2026-11-03

### Fixed
- use context.PublisherProfile instead of non-existent Profile property

## [2.9.3] - 2026-11-03

### Fixed
- auto-clean conflicting backend artifacts before building player

## [2.9.2] - 2026-11-03

### Fixed
- use USS bp-subcard class instead of non-existent IStyle border shorthands

## [2.9.1] - 2026-11-03

### Fixed
- fix string literals and escape sequences in build section

## [2.9.0] - 2026-11-03

### Added
- reformat build section with structured cards and aligned language grid

## [2.8.2] - 2026-11-03

## [2.8.1] - 2026-11-03

### Fixed
- Missing `using System;` namespace import in ProjectBuildConfigMigrator and CleanupObsoleteFilesStep.

## [2.8.1] - 2026-11-03

### Fixed
- Missing `using System;` namespace import in ProjectBuildConfigMigrator and CleanupObsoleteFilesStep.

## [2.7.0] - 2026-11-03

### Added
- Clean `gameFolderName` in Project Identity with auto-generate buttons (`ÔÜí Auto (Clean)` and `ÔÜí PascalCase`) to sanitize names into clean directory paths.
- Token `{GameFolder}` and `{CleanGameName}` support across all profile output paths.
- Dedicated `­ƒôé Open Folder` buttons for each Steam depot (Windows, macOS, Linux) and next to SteamCmd executable path.
- `­ƒöä Sync Paths with Steam Profiles` button in Steam Depots card to automatically synchronize depot content roots with resolved Steam profiles.
- Automatic silent depot path detection when opening the Steam tab.

### Changed
- Standardized 100% of the UI cards, labels, buttons, tooltips, and diagnostics to English.
- Steam desktop builds now output files directly into the platform depot directory (`Publishers/Steam/{GameFolder}/{Platform}`) without nesting extra dated timestamp folders.
- Default output paths standardized to `Publishers/{Publisher}/{GameFolder}/`, eliminating duplicate `Builds/Builds/` paths when root points to a `Builds` directory.
- Bumped ProjectBuildConfig schema version to 3 with automatic migration for legacy profiles.

## [2.6.0] - 2026-11-03

### Added
- saida de build clara com preview em camadas e botao testar pasta

## [2.5.0] - 2026-11-03

### Added
- botao **Testar pasta** no perfil: cria a pasta se necessario, grava um arquivo temporario e confere permissao, disco livre, caminho e caracteres invalidos
- previa da saida em camadas (raiz ÔåÆ subpasta ÔåÆ plataforma Steam ÔåÆ pasta base) e exemplo da pasta do proximo build
- botoes **Testar raiz** e **Abrir raiz** para as raizes de Windows e macOS em Projeto ÔåÆ Raizes de saida

### Changed
- cartao **Saida** separado do cartao de **Zip**, com rotulos e explicacoes mais claras
- aviso de pasta repetida continua suprimido para perfis Steam de plataformas diferentes

## [2.4.0] - 2026-11-03

### Added
- botao **Open Folder** em cada perfil da lista de build, abrindo a pasta de saida do perfil (cria a pasta se ainda nao existir)

### Changed
- perfis Steam (Windows/Linux/Mac) podem continuar compartilhando a mesma `outputSubfolder`: cada plataforma recebe automaticamente a subpasta `Windows`, `Linux` ou `Mac`, sem aviso de pasta repetida

## [2.3.0] - 2026-11-02

### Added
- adicionar verificacao e botao para atualizar protecao de editor no SteamManager

## [2.2.2] - 2026-11-02

### Fixed
- silenciar erro do SteamManager no editor quando o cliente Steam nao estiver aberto

## [2.2.1] - 2026-11-02

### Fixed
- usar url correta com subpasta e tag do pacote git do Steamworks.NET

## [2.2.0] - 2026-11-02

### Added
- botoes rapidos para criar perfis irmaos Steam Mac e Linux

## [2.1.1] - 2026-11-02

### Fixed
- unificar diagnostico de deteccao do Steamworks.NET e injecao de defines

## [2.1.0] - 2026-11-02

## [2.0.2] - 2026-11-02

### Added
- Perfis: categoria dedicada '­ƒÄ« Steam' agrupando builds Windows, macOS e Linux da Steam com ├¡cone de plataforma.
- Perfis: contadores de perfis vis├¡veis e ocultos por categoria e no resumo da lista.
- Perfis: bot├Áes '­ƒæü Exibir todos' e '­ƒÖê Ocultar todos' para gerenciar visibilidade de perfis em lote.
- Steam: toggle principal 'Steam Ativado (S/N)' para silenciar alertas de SDKs quando o jogo n├úo usa Steam.
- Steam: checklist e diagn├│stico com 1 clique (instala├º├úo do Steamworks.NET via UPM, cria├º├úo e sincroniza├º├úo do steam_appid.txt, gera├º├úo do SteamManager.cs e inje├º├úo na cena inicial).
- Steam: atalhos r├ípidos para o painel do parceiro Steamworks (App Admin, SteamPipe Builds, Achievements & Stats).

## [2.0.1] - 2026-11-02

### Added
- Bot├úo no editor para migrar keystore Android local para o cofre do AppDeployHub com valida├º├úo de leitura (round-trip) e chaveamento autom├ítico.

## [2.0.0] - 2026-11-02

### Added
- One Build Pipeline window with a sidebar (Build ┬À History ┬À Profiles ┬À Defines ┬À Languages ┬À Project ┬À Signing ┬À Steam ┬À CLI & Forge) and an always-visible health bar.
- Per-profile language: Auto or Locked (folder suffix, `GameConfig.IsLanguageLocked`), plus a one-off override per build; the batch builds a locked profile once.
- Defines center: layered stack per profile (globals, presets, profile, auto, CLI), find usages in code (`#if`, `[Conditional]`, asmdef constraints/versionDefines, csc.rsp) with click-to-open, dead/orphan detection, code impact of removing a symbol and Free ├ù Full code diff.
- Define registry: packages declare their symbols and rules in `package.json` (`wagenheimer.defines`); the game declares its own in `ProjectBuildConfig.gameDefines`. Validator rules `define-required-missing`, `define-forbidden-present`, `define-undocumented`, `define-declared-twice`.
- Detector for changes to the PlayerSettings global defines and the list of scripts that write them.
- Explicit `PublisherProfile.isSteam` flag (migrated from the old name heuristic) and profile notes.
- Android signing from the AppDeployHub vault (`/api/v1/vault`, per-machine API key).
- Catalog schema 4 (language, Steam, notes, final defines, define stack, rule violations, globals, registry) and manifest fields `language`, `languageSource`, `defineStack`.
- Build plan table before a batch and a confirmation dialog with the language source, final defines and broken rules.
- Legacy migration: `Tools/migrate-legacy-project.ps1` (dry run by default, `-Apply` to change) moves a game off its own GameConfig.cs/GameConfigEditor.cs ÔÇö game-only fields go to a generated `<Game>Config : GameConfig` subclass (values kept, `#if` blocks kept), other types of the old file are preserved, the asset script GUID is fixed, the old scripts are backed up and removed and the package is added to the manifest.
- Migration assistant: on open, a project with a GameConfig but no ProjectBuildConfig is asked to migrate (nothing is created silently any more); the 1.x ÔåÆ 2.0 upgrade notes and the remaining checklist show in Project Ôû© Migra├º├úo and in the health bar.

### Changed
- Requires Unity 6 (6000.0).
- `ProjectBuildConfig` is the single source of truth: one `BuildContextFactory` and one `DefineStackResolver` for the editor, CLI, catalog and UI. AppDeployHub.Forge no longer sends `-defines`/`-language`.
- Menus unified under Tools Ôû© Wagenheimer Ôû© Build Pipeline; Profile Matrix, Define Presets and Steam Upload became window sections; the asset inspector is a summary with shortcuts.
- `-language` is a one-off override; `build.ps1`/`build.sh` only send it when given.

### Fixed
- Editor builds (Quick Build, Matrix, inspector, Steam) did not apply the profile's scripting defines.
- CLI matrix builds ignored define presets.
- Quick Build picked the first profile with the same publisher enum instead of the chosen profile.
- Steam builds used the first Steam profile even when several existed.
- Scripting defines and player settings were left applied in ProjectSettings when a pre-build step failed or `BuildPlayer` threw; every exit path now restores them.
- `-keystoreSource` with an unknown value was ignored silently (now warns; `RemoteVault` maps to `AppDeployHubVault`).
- Bundletool download failures were not detected (`DownloadFile` result compared to null).
- `build.ps1`/`build.sh` always sent `-language AutoDetect`, overriding the profile.

### Removed
- wagenheimer.com keystore vault client and the `-vaultUrl`, `-vaultProfile`, `-vaultToken` arguments (`RemoteVault` is now `AppDeployHubVault`).

## [1.45.3] - 2026-11-02

### Changed
- Adicionar olho para ocultar publishers da lista do editor

## [1.45.2] - 2026-11-02

### Fixed
- confirm every editor-triggered build with the resolved details

## [1.45.1] - 2026-11-02

### Changed
- chore(tools): add metas for the profile validation scripts

## [1.45.0] - 2026-11-02

### Added
- catalog validation, one-click fixes, wizard and preset editor

## [1.44.1] - 2026-11-02

### Changed
- test: EditMode suite for the profile tooling

## [1.44.0] - 2026-11-02

### Added
- define presets and profile matrix

## [1.43.0] - 2026-11-02

### Added
- duplicate Free/Full and record declared-vs-applied defines

## [1.42.0] - 2026-11-02

### Added
- machine-readable catalog and pre-build validation

## [1.41.0] - 2026-11-01

### Added
- expose -allowMissingProfile in the build runners

## [1.40.0] - 2026-11-01

### Added
- fail when an explicit -buildProfile does not resolve

## [1.39.2] - 2026-10-30

### Added
- variant controls in the build views and persistent window selections
- support removing scripting defines with a ! or - prefix

### Fixed
- remove the phantom m_Name line from the asset diff
- stop dirtying ProjectBuildConfig every time the window opens

### Changed
- chore(release): 1.39.1
- chore(config): point the default keystore vault endpoint to wagenheimer.com
- ´╗┐feat(variants): add game-specific build variants to the pipeline
- chore: add issue and pull request templates [skip ci]
- chore: add issue/PR templates and ecosystem footer [skip ci]
- docs: use a version placeholder for the install pin [skip ci]

## [1.39.1] - 2026-10-30

### Added
- The Build Pipeline window now remembers its selections between sessions (EditorPrefs, keyed by the
  ProjectBuildConfig GUID): active tab, Matrix publishers/languages/variants, the Matrix "Cheat ON/OFF"
  and "Development Build" options, the Quick Build variant and the CLI command generator parameters.

### Fixed
- Matrix Batch: ticking a checkbox no longer rebuilds the whole panel from inside the `Toggle`'s
  `ChangeEvent` (which left the other language checkboxes unresponsive/greyed out after selecting
  AutoDetect). The summary line, the total badge and the launch button now refresh in place, and
  AutoDetect is documented as combinable with specific languages.
- Opening the Build Pipeline window no longer marks `ProjectBuildConfig` dirty: the GameConfig sync in
  `LegacyGameConfigMigrator` now only writes (and calls `SetDirty`) when a value actually differs, so the
  "Changes in memory" warning no longer appears on every open.
- "View Changes" no longer reports a phantom `m_Name` diff (`ProjectBuildConfig` ÔåÆ
  `_BuildPipeline_DiffScratch_DELETE_ME`); the scratch copy's asset name is normalized before diffing.

## [1.39.0] - 2026-10-29

### Added
- `GameConfig` is now officially extensible: games derive from it to add their own serialized fields; the
  inspector renders them in a "Game-Specific Settings" card and the pipeline stores/builds them untouched.
- Build Variants: `BuildVariant` list on `GameConfig`, `ApplyBuildVariant()` / `GetBuildVariantGameName()`
  hooks, `ApplyBuildVariantStep`, variant column in Matrix Batch, variant dropdown in Quick Build,
  `-variant` / `-matrixVariants` CLI flags, `variant` in the manifest and a badge in build history.
- Variant suffix is appended to every platform output folder.
- Scripting defines support removal: prefix a symbol with `!` or `-` (`!DISABLESTEAMWORKS`) to strip it for
  that build only; the original symbols are restored in the post-build step.
- Default Remote Keystore Vault endpoint updated to `https://wagenheimer.com/api/vault/keystore` (matching the
  active Storm Tale 2 / Forgotten Tales projects).

## [1.38.1] - 2026-10-29

### Changed
- docs: update install pin and version badge to the current release

## [1.38.0] - 2026-10-23

### Added
- apply Level Up large-screen aspect ratios on Android builds

## [1.37.8] - 2026-10-19

### Fixed
- force Split Application Binary off on APK builds

## [1.37.7] - 2026-10-11

## [1.37.6] - 2026-10-11

### Fixed
- cleanup non-Steam binaries (steam_api.bundle on macOS, steam_api64.dll on Windows) from build output for non-Steam profiles

## [1.37.5] - 2026-10-08

### Fixed
- standard debug-button layout so floating buttons never overlap (bottom-right: Console, Rate, Social; bottom-left: IAP, Build, CloudSave)

## [1.37.4] - 2026-10-08

### Changed
- refactor(editor): use PackageHub EditorWindowPlacement for window placement (requires packagehub >= 1.3.7)

## [1.37.3] - 2026-10-06

### Changed
- chore: add missing AGENTS.md meta file

## [1.37.2] - 2026-10-06

### Fixed
- separate leading icons from button text

## [1.37.1] - 2026-10-05

### Fixed
- replace unicode emojis and symbols with standard ascii text

## [1.37.0] - 2026-09-29

### Added
- detailed step-by-step report for the Steam legacy import

## [1.36.1] - 2026-09-29

### Fixed
- Steam legacy import resolves .bat paths from steamcmd's folder, case-insensitive keys

## [1.36.0] - 2026-09-29

### Added
- Steam Upload shortcut tab in the main Build Pipeline window

## [1.35.0] - 2026-09-29

### Added
- Steam build card in Quick Build tab (Win/Mac/Linux, individually or all 3)

## [1.34.1] - 2026-09-29

### Fixed
- share Publishers UI between Inspector and standalone window, stop eager-saving on every edit, warn on missing Steam depots

## [1.34.0] - 2026-09-29

### Added
- card-based Publishers list, clearer Steam define scope, real diff viewer

## [1.33.0] - 2026-09-29

### Added
- confirmation dialog + live Steam status on Quick Build

## [1.32.1] - 2026-09-29

### Fixed
- add missing .meta files for the new Steam Upload scripts

## [1.32.0] - 2026-09-29

### Added
- Steam Upload dashboard ÔÇö build, generate VDFs, upload, history, import

## [1.31.0] - 2026-09-29

### Added
- add-Steam-profile button and dedicated Steam build folder control

## [1.30.2] - 2026-09-29

### Fixed
- auto-apply Steam NativeSocial define for Steam publisher profiles

## [1.30.1] - 2026-09-28

## [1.30.0] - 2026-09-28

## [1.29.0] - 2026-09-28

### Added
- **`ValidateGoogleDependenciesStep`**: Pre-build step that ensures Google dependencies (EDM4U, Play Common, Play Core, Play Review) are present and configured cleanly via Git when building for Android with `RateControl`, preventing Gradle build errors.

## [1.28.1] - 2026-09-26

### Changed
- chore: Add Dashboard... priority = 0 menu item

## [1.28.0] - 2026-09-25

### Added
- ship debug PanelSettings+theme and add zoom/maximize to BuildDebugOverlay

## [1.27.1] - 2026-09-24

## [1.27.0] - 2026-09-24

### Fixed
- **Font Overlap on Subheaders**: Removed raw Unicode emojis from `GameConfigCustomEditor` section titles (`DEVELOPMENT & TESTING TOOLS` and `FEATURES & LOCALIZATION`) to eliminate Unity's UI Toolkit font fallback glitch where the icon and text were overlapping on Windows.
- **Toggle Label Truncation**: Replaced two-column `PropertyField` with full-width `Toggle` elements in `AddDescriptiveToggle`, preventing toggle labels from being clamped to 45% width and truncated with ellipsis (`...`).
- **Removed Unused `FreeToPlay`**: Completely removed obsolete `FreeToPlay` flag from `GameConfig.cs`, `GameConfigCustomEditor.cs`, and `BuildDebugOverlay.cs`.

## [1.26.1] - 2026-09-24

## [1.26.0] - 2026-09-24

### Removed
- **Redundant `CanChangeLanguage` Field**: Removed obsolete `CanChangeLanguage` boolean from `GameConfig.cs` and `GameConfigCustomEditor`. In-game language selection is already automatically enabled whenever `GameLanguage == AutoDetect`, and locked/hidden whenever a fixed language is configured.

## [1.25.0] - 2026-09-24
## [1.24.0] - 2026-09-24

### Added
- **Default Build Language Selector**: Added `defaultLanguage` to `ProjectBuildConfig` and exposed a clean `Default Build Language` dropdown (defaulting to `Auto Detect`) in both `ProjectBuildConfigCustomEditor` and `BuildPipelineQuickBuildView`. Quick builds and single builds now use this target language.
- **Modern Tag-Based Matrix Localizations UI**: Replaced raw, vertical 13-element `ReorderableList` in `ProjectBuildConfigCustomEditor` with a collapsible "Batch Matrix Languages (Optional)" section featuring interactive side-by-side toggle chips (`[Ô£ô English]`, `[Ô£ô German]`, etc.) with quick actions ("Select All", "Select None", "Ôå║ Reset Presets") and an optional collapsed raw array for advanced customization.
- **Explanatory Guidance**: Added informative callouts explaining the distinction between modern multi-language `Auto Detect` builds and single fixed language builds.

## [1.23.0] - 2026-09-24
## [1.22.0] - 2026-09-24

### Changed
- **Categorized Extra Settings**: Restructured the "Extra Settings & Options" inspector card into two logical sub-groups: "­ƒøá Development & Testing Tools" (`LevelEditor`, `LogLevelsInfo`, `UseOnlyEditorPlayer`) and "­ƒîì Features & Localization" (`CanChangeLanguage`, `ExternalTranslation`, `NoCustomCursor`, `FreeToPlay`).
- **Descriptive Explanations**: Added permanent, clear descriptive subtitles under each setting and comprehensive field `[Tooltip]` attributes in `GameConfig.cs` detailing exact runtime behaviors, logging destinations, and developer workflows.

## [1.21.0] - 2026-09-24
## [1.20.0] - 2026-09-24

### Added
- **Manual Version & Build Number Editing**: Introduced direct, delayed input fields (`Version` text field, `Android Code` integer field, and `iOS Build #` text field) in `GameConfigCustomEditor`. Developers can now type and restore arbitrary or past versions directly, with robust parsing (`GameVersion.TryParse`) that automatically synchronizes `Major`, `Minor`, and `Build`.
- **Bidirectional Live Synchronization**: Typing into the version fields updates the status badge and `PlayerSettings` live, and clicking any stepper button (`+ Major`, `+ Minor`, `+ Build`, `Today`, `Code +1`, `iOS +1`) immediately reflects inside the input fields.

### Fixed
- **Cheat Mode Multi-Checkbox UI Glitch**: Resolved UI layout bug in `GameConfigCustomEditor` where four separate boolean flags (`CheatMode`, `FullGame`, `Demo`, `UseAchievements`) were crammed into a single flex row, causing labels to truncate to a single dot `.` and making it appear as if Cheat Mode had four checkboxes. Each flag is now rendered on its own clearly labeled row.

### Removed
- **Unused `MacAppStoreID`**: Removed legacy, unreferenced `MacAppStoreID` field from `GameConfig.cs` and the custom inspector card.

## [1.19.1] - 2026-09-24

### Fixed
- embed BuildPipelineConfigView in BuildPipelineWindow to resolve immutable package cache meta issue (v1.19.0)

## [1.19.0] - 2026-09-24

### Fixed
- **Immutable PackageCache Resolution**: Consolidated `BuildPipelineConfigView` directly inside `BuildPipelineWindow.cs`, completely eliminating separate file/meta dependencies and permanently preventing Unity's `Asset has no meta file, but it's in an immutable folder` warning and `CS0246` compilation errors.
- **TagGroup Horizontal Tabs**: Enforced strict inline flex styling (`FlexDirection.Row`, `flexGrow = 1`, `height = 30`, `border-radius: 4px`) to guarantee side-by-side pill tabs with instant visual response and dark contrast.

## [1.18.1] - 2026-09-24

## [1.18.0] - 2026-09-24

### Fixed
- **Added Missing `.meta` File**: Generated and committed `BuildPipelineConfigView.cs.meta`, fixing `error CS0246` where Roslyn ignored the new config view file in package cache and prevented assembly reload.
- **Side-by-Side TagGroup Tab Bar**: Restructured `CreateTabBar` with explicit horizontal inline flex layout (`flexDirection = Row`, `flexGrow = 1`, `height = 30`), dark pill container, and prominent active tag styling, guaranteeing side-by-side TagGroup tabs across all Unity Editor display environments.

## [1.17.1] - 2026-09-24

## [1.17.0] - 2026-09-24

### Fixed
- **Tab Bar Layout Stability**: Removed problematic `flex-basis: 0` and `justify-content: space-between` from `.bp-tab-bar` and `.bp-tab-button` USS rules, which caused Yoga layout engine in Unity to collapse all tab buttons to 0px width and overlap labels in the center. Enforced inline C# layout parameters (`FlexDirection.Row`, `flexGrow = 1`, `flexShrink = 0`, `height = 32`) to guarantee flawless horizontal distribution.
- **Save & Discard Status Bar Robustness**: Refactored `CreateSaveStatusBar` to instantiate `Ôå║ Discard Changes` and `­ƒÆ¥ Save to Disk` as permanent UI elements with instantaneous display toggling instead of recreating DOM nodes every polling cycle, eliminating any possibility of UI flicker or dropped click events.

## [1.16.1] - 2026-09-24

### Fixed
- modernize tab navigation bar, add Discard Changes action, and dedicated Project Config view (v1.16.0)

## [1.16.0] - 2026-09-24

### Added
- **Discard Changes Action**: Added `Ôå║ Discard Changes` button with safety confirmation dialog to the unsaved changes warning bar. Allows instant reverting of in-memory modifications and reloading pristine assets from disk via `AssetDatabase.ImportAsset`.
- **Live Reactive Save Status Bar**: Save status bar now tracks multiple assets simultaneously (`ProjectBuildConfig` and `GameConfig`) and auto-refreshes state dynamically every 500ms using UI Toolkit scheduling.
- **Dedicated Project Config View (`BuildPipelineConfigView`)**: Replaced raw inspector embedding with a dedicated clean UI Toolkit view. Eliminates redundant "Open Window" buttons, duplicate Quick Build runners, and nested cards inside the main window.

### Fixed
- **Horizontal Tab Navigation Toolbar**: Fixed broken CSS class binding (`bp-tab-row` -> `bp-tab-bar` and `active` -> `bp-tab-button--active`) that previously rendered the 6 tabs vertically stacked. Tabs now render as a sleek, modern segmented toolbar with equal button distribution, active accent underline, and smooth hover feedback.

## [1.15.1] - 2026-09-24

### Fixed
- Fixed `GameLanguage` string conversion in `BuildDebugOverlay` and updated `CreateRow` to accept object values.


## [1.15.0] - 2026-09-24

### Fixed
- Fixed `GameLanguage` to string conversion error in `BuildDebugOverlay` and updated `CreateRow` to accept object values.

## [1.14.0] - 2026-09-24

### Added
- **UI Toolkit In-Game Overlay (`BuildDebugOverlay`)**: Fully migrated the runtime debug HUD from legacy IMGUI (`OnGUI()`) to native UI Toolkit (`UIDocument`).
  - Sleek dark-slate design system with draggable floating window and minimize controls.
  - Interactive floating launcher badge (`­ƒö¿ BUILD DBG`) anchored at bottom-left.
  - Real-time Publisher and FullGame SKU verification with match/mismatch status banners.
  - Complete version and build code inspector (Application.version, GameVersion, AndroidBundleVersionCode, iOSBuildNumber).
  - Store package identifiers audit table with 1-click clipboard copy buttons.
  - Runtime environment stats (display resolution, refresh rate, device model, graphics memory, active scenes).
  - Quick action controls: toggle cheats live, copy full diagnostic markdown report, log to Console/Logcat.

## [1.13.1] - 2026-09-24

## [1.13.0] - 2026-09-24

## [1.12.0] - 2026-09-23

### Added
- **UI Toolkit Design System**: Modernized interface with `BuildPipelineCommon.uss` and `BuildPipelineUIStyle.cs` featuring dark theme styling, card containers, status badges (`ok`, `warn`, `fail`, `info`), and callouts.
- **Modular View Architecture**: Decomposed monolithic 1,400+ line window into dedicated views:
  - `BuildPipelineHeaderView`: Live version banner, digital stepper controls (+Major, +Minor, +Build, Today, Android bundle code, iOS build number), and dirty state tracking.
  - `BuildPipelineQuickBuildView`: Responsive desktop & mobile targets grid with 1-click execution.
  - `BuildPipelineMatrixView`: Multi-publisher x Multi-language batch generation with live progress bar.
  - `BuildPipelineHistoryView`: Recent builds table, disk size calculation, folder reveals, and ADB/bundletool install triggers.
  - `BuildPipelineVaultView`: Android keystore and remote vault connection testing, secret token status, and keystore browser.
  - `BuildPipelineCliView`: Headless CLI command generator (PowerShell, Bash, Unity `-batchmode`) with copy-to-clipboard.
- **UI Toolkit Custom Inspectors**: Converted `ProjectBuildConfigCustomEditor`, `GameConfigCustomEditor`, and `BuildDebugOverlayEditor` to native `CreateInspectorGUI()` using `SerializedObject` data binding.
- **UI Toolkit Guide Window**: Fully converted `BuildPipelineGuideWindow` from legacy `OnGUI()` to UI Toolkit `CreateGUI()` with cards and syntax-highlighted code blocks.

## [1.11.2] - 2026-09-21

### Changed
- chore(deps): bump PackageHub bootstrap to v1.0.5

## [1.11.1] - 2026-09-19

### Fixed
- add missing .meta files for BuildDebugOverlay

## [1.11.0] - 2026-09-19

## [1.10.0] - 2026-09-19

### Added
- Auto-installs `com.wagenheimer.packagehub` via git if missing, using a zero-dependency Editor bootstrap assembly (`PackageHubBootstrap`). Installing this package now pulls in PackageHub automatically, with no manual manifest edits or scoped registry required.

### Changed
- Reverted the `com.wagenheimer.packagehub` OpenUPM registry dependency added in 1.9.2: it required every consumer to configure a scoped registry manually, which defeats the "install one package, get everything" goal. The git-based auto-bootstrap replaces it.

## [1.9.2] - 2026-09-19

### Changed
- Re-added `com.wagenheimer.packagehub` as a proper semver dependency (`1.0.4`) now that it is published on the [OpenUPM registry](https://openupm.com/packages/com.wagenheimer.packagehub/). Consumers need the `com.wagenheimer` scope added to their `scopedRegistries`.

## [1.9.1] - 2026-09-18

### Fixed
- Removed `com.wagenheimer.packagehub` from `dependencies` in package.json: UPM does not support a git URL as a dependency version, which made this package fail to resolve/update in any consuming project. PackageHub must still be added directly to the consumer's manifest.json.

## [1.9.0] - 2026-09-18

## [1.8.1] - 2026-09-18

### Changed
- Standardized menu item priorities under `Tools > Wagenheimer > Build Pipeline` (base priority 110) for cohesive editor grouping and ordering.
- Updated `com.wagenheimer.packagehub` dependency to `v1.0.4`.

## [1.8.0] - 2026-09-18

## [1.7.1] - 2026-09-18

### Changed
- **Centralized Update Management**: Replaced standalone update checker with dependency on `com.wagenheimer.packagehub` (`UnityPackageHub`). Updates, changelogs, and package management are now handled centrally through the unified Wagenheimer Package Hub.

## [1.7.0] - 2026-09-18

## [1.6.1] - 2026-09-18

### Changed
- **Menu Hierarchy**: Consolidated all Build Pipeline editor menu items under `Tools > Wagenheimer > Build Pipeline` for clean grouping with other Wagenheimer packages.
- **Update Window Redesign**: Complete visual overhaul of `UpdateAvailableWindow` with modern header banner, pill badges, version diff card, rich-text markdown release notes parser (`Ô£ª Added`, `Ô£ö Fixed`, `ÔÜí Changed`, styled bullets), and fixed scrollview text truncation.
- **Multi-Version Release Notes**: Enhanced `ExtractVersionNotes` in `UpdateChecker` to extract notes across intermediate versions (e.g. 1.3.0 -> 1.6.1) and gracefully fallback to latest changelog section instead of showing empty notes.

## [1.5.0] - 2026-09-18

### Added
- **BuildDebugOverlay (`BuildDebugOverlay.cs`)**: In-game runtime verification overlay for Development Builds and Unity Editor.
  - Automatically activates in Editor and Development Builds via `[RuntimeInitializeOnLoadMethod]` (zero manual setup).
  - Floating on-screen `"BUILD DBG"` button (positioned without overlapping IAP DBG / RATE DBG) and hotkey `F7`.
  - Real-time display of active Publisher, FullGame status (Free vs Full), Demo, CheatMode, Language, and build numbers.
  - Automatic Platform & Package Verification: checks `Application.identifier` against the expected package for the active publisher and alerts of any mismatch.
  - Quick actions: Copy full diagnostic report, log to console, and toggle CheatMode at runtime.
  - Added Editor menu item: `Tools > Build Pipeline > Add Build Debug Overlay to Scene`.

### Fixed
- **CLI Platform Default in `build.ps1`**: Fixed a critical bug where `build.ps1` defaulted `-platform` to `"Windows64"`, overriding the publisher profile's platform (`Android`/`iOS`) and causing mobile builds to compile for Windows unless explicitly overridden.
- **Publisher & Profile Resolution in `BuildCLI`**: Added `FindPublisherProfile` with fuzzy matching, display name resolution, and common aliases (e.g. `GoogleFree`, `Google Play (Free)` -> `GoogleAndroidFree`), preventing silent fallbacks to `Publisher.Default`.
- Added `-buildProfile` CLI parameter support to `build.ps1`.

## [1.4.1] - 2026-09-17

### Changed
- chore(i18n): translate all UI strings, comments and docs to English


## [1.4.0] - 2026-09-17

### Added
- reorganize Build Pipeline Window header, version bar and tabs

## [1.3.0] - 2026-09-17

### Added
- add live save-status banner and visual GameConfig vs ProjectBuildConfig comparison

## [1.2.12] - 2026-09-17

### Changed
- docs: clarify GameConfig vs ProjectBuildConfig split in UI and tooltips

## [1.2.11] - 2026-09-17

### Changed
- ci: add automatic package version bump (bump + changelog + tag + release on push)

## [1.2.10] - 2026-09-17

### Fixed

- **Missing `.meta` for `ExportAndroidSymbolsStep.cs` broke every project on 1.2.9** - the new
  script had no versioned `.cs.meta`, so Unity did not import/compile it inside the git package and
  any package that referenced the type failed with `CS0103/CS0246: ExportAndroidSymbolsStep does not
  exist`. Added the `.meta` (repo-consistent 59-byte format: `fileFormatVersion` + `guid`). Every
  `.cs` in the package must ship with its `.meta`.

## [1.2.9] - 2026-09-17

### Added

- **Android native debug symbols enabled by default, and exported for Google Play** - release
  Android builds now generate native symbols and hand them to CI. The Play Console warnings
  "this release contains native code and you didn't upload debug symbols" are gone.
  - `ApplyPlayerSettingsStep` now uses the Unity 6 API
    `UnityEditor.Android.UserBuildSettings.DebugSymbols` (`level = SymbolTable`,
    `format = Zip | LegacyExtensions | IncludeInBundle`), falling back to the obsolete
    `EditorUserBuildSettings.androidCreateSymbols` on older editors. The obsolete property
    became a no-op in Unity 6000.0.23, which is why builds were producing no `*.symbols.zip` at
    all. Symbols are embedded in the `.aab` itself (Play receives them with the bundle, no extra
    upload) and also written as a `.symbols.zip` beside the artifact.
  - New `ExportAndroidSymbolsStep` post-build step copies the generated `*.symbols.zip` and, when
    present, the R8/ProGuard `mapping.txt` next to the `.aab` with deterministic names.
  - `BuildManifest` gained `symbolsZipPath`, `mappingPath` and `symbolsEmbedded` so external CI
    (AppDeployHub.Forge) can upload them without guessing paths.

## [1.2.8] - 2026-09-16

### Added

- **AsGameLanguage / AsFlagSprite** moved from per-project GameUtils into the shared
  `LanguageExtensions` (Runtime), including Korean support, so legacy projects can delete
  their local duplicates.
## [1.2.7] - 2026-09-16

### Fixed

- **Slim bundletool jars still passed the aapt2 check** - the previous check matched any entry
  containing "aapt2", which also matches class files present in *every* bundletool build
  (`Aapt2Command.class`), so the Visual Studio / .NET SDK slim jar kept being selected and
  `build-apks` failed with "Unable to locate aapt2 inside jar". The check now matches only the
  actual binary entry name (`aapt2` / `aapt2.exe`), which exists solely in the official
  `bundletool-all` jar (`windows/aapt2.exe`, `macos/aapt2`, `linux/aapt2`).
- **Deep jar search aborted on a single unreadable subfolder** - the recursive scan now falls
  back to a depth-limited tolerant scan instead of giving up (which previously let a slim
  Visual Studio copy win the search).

## [1.2.6] - 2026-09-16

### Fixed

- **Valid bundletool-all jars were rejected as slim** - the aapt2 validator only matched
  entries whose path *starts with* `aapt2`, but in bundletool 1.17+ the binary lives under
  an OS folder (`windows/aapt2.exe`). The check now matches `aapt2` anywhere in the entry
  path, so the official jar is detected correctly and "NOT FOUND" no longer triggers a
  needless download loop.

## [1.2.5] - 2026-09-16

### Fixed

- **bundletool download could hang forever** - the .NET `WebClient` has no timeout, so a
  stalled GitHub connection kept the Editor "downloading" indefinitely. The download now
  prefers the OS `curl.exe` (`--connect-timeout 15 --max-time 600`), and the WebClient
  fallback aborts automatically after 30s without progress (watchdog), reporting the failure
  instead of hanging.

### Changed

- **Downloaded bundletool now stored in a stable machine-wide folder**
  (`%LOCALAPPDATA%\Wagenheimer\BuildPipeline`), shared across projects and immune to Unity
  regenerating the project's `Library` folder; the search looks there as well.

## [1.2.4] - 2026-09-16

### Fixed

- **BuildHistory did not compile** - missing `using System.Linq;` (`Select`/`OrderByDescending`
  on `string[]`).

### Added

- **Visible toolchain in the UI** - the Recent Builds tab shows which `bundletool.jar` is in
  use (or "NOT FOUND"), and the Run confirmation dialog now lists the resolved
  bundletool/java (AAB) and adb (APK) paths before running, so the user can verify what will
  execute.

## [1.2.3] - 2026-09-16

### Fixed

- **AAB install failed with "Unable to locate aapt2 inside jar"** - the slim `bundletool.jar`
  shipped inside .NET Android SDK packs / Visual Studio lacks the embedded aapt2 binary that
  `build-apks` requires. Every discovered jar is now inspected (zip check for embedded aapt2
  resources) and slim builds are skipped with a warning.

### Added

- **Automatic download of bundletool-all.jar** - when no jar with embedded aapt2 is found on
  the system, the AAB runner offers to download the latest official `bundletool-all.jar`
  from Google's GitHub releases into the project's `Library/` folder (cancelable download).
  The manual file picker remains as last resort and now rejects slim jars too.

## [1.2.2] - 2026-09-16

### Added

- **Automatic bundletool.jar discovery** - when no explicit path is configured, the AAB
  runner now scans known toolchain locations for `bundletool*.jar` before asking:
  Unity's Android player tools (`Data/PlaybackEngines/AndroidPlayer`), .NET Android SDK
  workloads (`ProgramFiles/dotnet/packs/Microsoft.Android.Sdk.Windows/<ver>/tools`),
  and Visual Studio editions (`<edition>/MSBuild/Xamarin/Android`). The newest copy wins;
  the file picker is now a last resort only.

## [1.2.1] - 2026-09-16

### Added

- **"Run Build" confirmation dialog** - before running/installing, a dialog shows exactly
  what will happen (run exe/app, adb install APK, or bundletool AAB install) plus the
  entry's publisher/language/cheat/dev flags, with RUN/CANCEL buttons.
- **Cancellable installs** - APK install, bundletool AAB generate/install and launch steps now
  use `DisplayCancelableProgressBar`; the adb/bundletool process is killed and the operation
  aborts cleanly when Cancel is pressed.

## [1.2.1] - 2026-09-16

### Added

- **AsGameLanguage / AsFlagSprite** moved from per-project GameUtils into the shared
  `LanguageExtensions` (Runtime), including Korean support, so legacy projects can delete
  their local duplicates.
## [1.2.0] - 2026-09-16

### Added

- **Quick Build from ProjectBuildConfig Inspector** - new top section that runs a build
  directly from the ProjectBuildConfig inspector (platform, publisher, language, cheat,
  development build, .aab/.apk and auto-run options) without opening the Build Pipeline Window.
- **Recent Builds tab** in the Build Pipeline Window: records the last 30 builds
  (`Library/BuildPipelineHistory.json`, machine-local) with per-entry actions:
  open output folder, run again (exe/app directly, APK via `adb install -r` + launch),
  and remove entry.
- **Install .aab builds on a connected device** - the "Run" button on `.aab` history entries
  now generates device-specific APKs with Google's official `bundletool`
  (`build-apks --connected-device`) and installs them (`install-apks`), then launches the
  game via adb. Java comes from Unity's bundled OpenJDK
  (`Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK`); `bundletool.jar` is auto-discovered
  from `Library/bundletool.jar` / project root / `BUNDLETOOL_JAR` env var, with a file-picker
  fallback that persists the path in EditorPrefs.
- **Tools/build.sh.meta** - missing meta file added so cached packages no longer warn
  about an untracked file in an immutable folder.

### Fixed

- **"Recent Builds" tab showed "Keystore & Vault" content** - a stale tab-index shift
  (`i >= 2 ? i + 1 : i`) left over from before the Recent Builds tab existed made every tab
  from index 2 onward render the wrong panel. Tab index now maps 1:1 to content.
- **`BuildHistory` did not compile** - ambiguous `Debug` reference
  (`System.Diagnostics` vs `UnityEngine`) and an implicit `ulong`-to-`long` conversion.
- LegacyGameConfigMigrator now creates `Assets/_Game/Settings` via
  `AssetDatabase.CreateFolder` instead of `Directory.CreateDirectory`, fixing asset
  creation failure when the Editor process working directory is not the project root.

## [1.1.7] - 2026-09-16

### Added

- **`GameConfig.CanRate`** ´┐¢ property migrated from the legacy per-project `GameConfig`
  (rate/review prompt availability per store publisher), so legacy projects can delete their
  local `GameConfig`/`GameConfigEditor` and switch to the package without code changes.
- **`Publisher.FourTheBalanceAndroidFull = 102`** ´┐¢ legacy publisher value preserved from the
  per-project enums; also moved `LegacyGames` back to its historical value `26` (matches the
  value serialized inside existing legacy `GameConfig.asset` files).

### Fixed

- **`GameLanguage.Korean` restored** (value `13`) with `ko` language-code and name mappings so
  projects that still reference `GameLanguage.Korean` keep compiling.

## [1.1.6] - 2026-09-15

### Fixed

- **`PlayerSettings.useMacAppStoreValidation=true` crashed locally-installed builds with "exit 173"**
  ´┐¢ this Unity flag makes the app call `exit(173)` at launch whenever
  `Contents/_MASReceipt/receipt` is missing, which is always the case for a `.pkg` installed
  directly (outside the real Mac App Store) ´┐¢ exactly the scenario used to QA a build before/without
  going through Apple's review. Apple does not require this flag for App Store acceptance; it's an
  optional, known-buggy anti-piracy convenience. `ApplyPlayerSettingsStep` now defaults it to `false`
  for every macOS build; opt back in per-profile via `PublisherProfile.macAppStoreValidation` or
  `-macAppStoreValidation true` on the CLI if genuine receipt validation is wanted for a release build.

## [1.1.5] - 2026-09-14

### Fixed

- **v1.1.3's Universal-architecture fix never actually applied on macOS** ´┐¢ it called
  `PlayerSettings.SetArchitecture(NamedBuildTarget.Standalone, ...)`, but that API only affects
  iOS/tvOS/visionOS and is a silent no-op on macOS (confirmed against Unity's own docs after the
  fix shipped and Mac App Store uploads kept failing with error 90981). The macOS "Architecture"
  dropdown is a standalone-platform setting only reachable via
  `EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", ...)`,
  which `ApplyPlayerSettingsStep` now uses instead.

## [1.1.4] - 2026-09-14

### Fixed

- **macOS/iOS build number could regress and get rejected by Apple (error 90061)** ´┐¢ a build
  landed with `CFBundleVersion=1` after the CI-bumped build number was #15, because
  `ApplyPlayerSettingsStep`'s macOS fallback path assigned `gameConfig.iOSBuildNumber` (a field
  shared with iOS, not macOS-specific) verbatim without checking it against the value already
  loaded from `ProjectSettings.asset`. `ApplyPlayerSettingsStep` and
  `BuildCLI.ApplyVersionAndBuildNumberOverrides` now floor every computed/CLI-supplied build
  number against the current in-memory Android/iOS/macOS values, so none of them can go backwards.
- **`CommandLineArgs` could keep stray wrapping quotes on a value** ´┐¢ CI wrappers that reconstruct
  argv from a single `--args "..."` string (e.g. the `unity build` CLI) can forward a value with
  its shell-escaped quotes still attached (`"15"` instead of `15`), which silently fails
  `int.TryParse` downstream. Values are now unwrapped of a single pair of surrounding quotes.

## [1.1.3] - 2026-09-14

### Fixed

- **macOS builds now default to Universal architecture** ´┐¢ `ApplyPlayerSettingsStep` calls
  `PlayerSettings.SetArchitecture(NamedBuildTarget.Standalone, ...)` before every macOS build.
  Previously an arm64-only Player Settings config would build fine locally but get rejected by
  `altool` on Mac App Store upload (error 90981: "supports Apple silicon but not Intel-based Mac
  computers") because the Info.plist's minimum OS didn't match. New `PublisherProfile.macArchitecture`
  (default `Universal`) lets a profile opt into `AppleSiliconOnly`/`IntelOnly` instead.

## [1.1.0] - 2026-09-08

### Added

- **Machine-readable build manifest** ´┐¢ `-manifest <path>` writes a JSON summary
  (`success`, `platform`, `profileId`, `defines`, `version`, `buildNumber`, `artifactPath`,
  `xcodeProjectPath`, `sizeBytes`, `errors`, `warnings`, `durationSeconds`). `BuildMatrix`
  writes an array of entries. Intended for external CI (AppDeployHub.Forge) instead of log scraping.
- **Stable profile ids** ´┐¢ `PublisherProfile.id` + `-buildProfile <id>` / `-matrixProfiles "a,b,c"`
  so CI can select a profile without depending on the `Publisher` enum. `EffectiveId` falls back to
  the publisher name when `id` is empty.
- **Compile-time build variants** ´┐¢ `PublisherProfile.scriptingDefines` + `-defines "A;B;C"` applied
  by the new `ApplyScriptingDefinesStep` and **restored** afterwards (also on build failure), so CI
  never leaves `ProjectSettings` dirty. Enables real Free/Full/Demo via `#if`.
- **WebGL platform** ´┐¢ `PlatformType.WebGL` with target/target-group mapping and output-path
  resolution; `PlatformTypeExtensions.IsGenericArtifact()` marks folder/site artifacts (no store upload).
- **`Tools/build.sh`** ´┐¢ macOS/Linux headless runner that resolves the Editor from
  `ProjectVersion.txt` (Unity Hub layout), mirroring `Tools/build.ps1`.
- **`-keystorePath` / `-keystoreAlias`** CLI args for the Android keystore (forces `LocalDisk` source);
  passwords still come from `ANDROID_KEYSTORE_PASS` / `ANDROID_KEYALIAS_PASS`. Lets CI inject a central keystore.
- **ProjectSettings stays pristine on CI** ´┐¢ `ApplyPlayerSettingsStep` now snapshots and restores
  `Android.bundleVersionCode` / `iOS.buildNumber` / `macOS.buildNumber` in its post step (also on build failure).

### Fixed

- `package.json` had a duplicate `version` key.
- Update checker no longer phones home in batchmode / when `CI` (or `BUILD_PIPELINE_NO_UPDATE_CHECK`) is set.

## [1.0.0] - 2026-09-07

### Added
- Initial release of `com.wagenheimer.buildpipeline`.
- Unified runtime `GameConfig` ScriptableObject supporting all Green Sauce Games properties.
- Unified stable `Publisher` and `GameLanguage` enums with language code/name extension methods.
- Modular pipeline engine with extensible `IPreBuildStep` and `IPostBuildStep` lifecycle.
- Built-in steps: GameConfig synchronization, PlayerSettings configuration, Android Keystore setup, Scene filtering, Publisher splash copier, Crash handler cleanup, and Zip archiving.
- Modern UI Toolkit EditorWindow with Quick Build tabs, Matrix batch generator, and live CLI command exporter.
- Headless `BuildCLI` runner supporting Unity CLI `-batchmode -quit` and PowerShell automation.
- 1-click Legacy GameConfig Migration wizard.
