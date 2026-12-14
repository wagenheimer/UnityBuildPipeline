#if WAGENHEIMER_PSO_TRACE
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
// Unity 6.7: UnityEngine.Rendering.GraphicsStateCollection (no 6.3 era UnityEngine.Experimental.Rendering).
using UnityEngine.Rendering;
#endif

namespace Wagenheimer.BuildPipeline
{
    /// <summary>
    /// Grava uma <c>GraphicsStateCollection</c> (PSO) **no aparelho** e salva em
    /// <c>Application.persistentDataPath</c>, de onde da' para puxar com <c>adb pull</c>.
    ///
    /// Por que existe: o "Collection Startup Behavior = Begin Trace" nativo do Unity grava em
    /// <c>GraphicsSettings.m_TraceSavePath</c>, que e' um caminho **relativo**; no Android o
    /// processo nao pode escrever nele e o arquivo simplesmente nao aparece. Este tracer resolve
    /// isso escrevendo num caminho absoluto e gravavel.
    ///
    /// Tambem nao depende de o app encerrar limpo: salva sozinho depois de
    /// <see cref="TraceSeconds"/> e em <c>OnApplicationPause</c>, entao force-stop nao perde o trace.
    ///
    /// Fluxo completo:
    ///   1. build de desenvolvimento com o define <c>WAGENHEIMER_PSO_TRACE</c>;
    ///   2. jogar o roteiro (menu -> vila -> fase) dentro da janela de TraceSeconds;
    ///   3. <c>adb pull</c> do arquivo logado no console (ou upload automatico ao Forge, ver abaixo);
    ///   4. copiar para <c>Assets/ShaderTraces/</c>, ligar <c>automate</c> e buildar release.
    ///
    /// Com o define <c>WAGENHEIMER_PSO_UPLOAD</c> (injetado pelo AppDeployHub Forge em builds de
    /// diagnostico iOS enviados ao TestFlight), depois de <see cref="StopAndSave"/> o proprio app
    /// envia o <c>.graphicsstate</c> e o <c>Player.log</c> (se existir) para
    /// <c>POST /api/runtime-artifacts</c> do Forge, usando <c>UnityWebRequest</c> multipart. A
    /// configuracao vem de um <c>TextAsset</c> gerado no build (Resources/ForgePsoUploadConfig) com
    /// as chaves <c>WAGENHEIMER_PSO_UPLOAD_URL</c>, <c>WAGENHEIMER_PSO_UPLOAD_KEY</c> e
    /// <c>WAGENHEIMER_PSO_UPLOAD_APP</c>; nada fica hardcoded no codigo. Se faltar alguma, o app
    /// apenas registra o aviso e nao envia.
    ///
    /// So' tem efeito em development player de plataforma com PSO (D3D12, Vulkan, Metal).
    /// </summary>
    public static class DevicePsoTracer
    {
        /// <summary>Subpasta dentro de persistentDataPath.</summary>
        public const string FolderName = "ShaderTraces";

        /// <summary>Quanto tempo tracar antes de salvar sozinho. Cubra o roteiro inteiro.</summary>
        public static float TraceSeconds = 120f;

        /// <summary>Caminho do arquivo salvo (vazio ate salvar).</summary>
        public static string SavedPath { get; private set; }

#if WAGENHEIMER_PSO_TRACE
        private static GraphicsStateCollection _collection;
        private static Driver _driver;
        private static bool _saved;
        private static float _startedAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Application.isEditor) return; // no Editor a acao nativa ja' cobre

            if (!Debug.isDebugBuild)
            {
                Debug.LogWarning("[PsoTrace] so' funciona em development player; ignorando.");
                return;
            }

            try
            {
                _collection = new GraphicsStateCollection();
                if (!_collection.BeginTrace())
                {
                    Debug.LogWarning($"[PsoTrace] BeginTrace recusado em {SystemInfo.graphicsDeviceType}. " +
                                     "A API desta plataforma pode nao ter PSO.");
                    _collection = null;
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PsoTrace] falhou ao iniciar: {e.GetType().Name}: {e.Message}");
                _collection = null;
                return;
            }

            _startedAt = Time.realtimeSinceStartup;

            var host = new GameObject("[DevicePsoTracer]");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _driver = host.AddComponent<Driver>();

            Debug.Log($"[PsoTrace] tracando por {TraceSeconds:F0}s em {SystemInfo.graphicsDeviceType} " +
                      $"({SystemInfo.deviceModel}). Rode o roteiro agora.");
        }

        /// <summary>Encerra o trace e grava o arquivo. Idempotente.</summary>
        public static void StopAndSave()
        {
            if (_saved || _collection == null) return;
            _saved = true;

            try
            {
                _collection.EndTrace();

                var dir = Path.Combine(Application.persistentDataPath, FolderName);
                Directory.CreateDirectory(dir);

                var file = Path.Combine(dir,
                    $"{Application.platform}_{SystemInfo.graphicsDeviceType}.graphicsstate");

                _collection.SaveToFile(file);
                SavedPath = file;

                Debug.Log($"[PsoTrace] SALVO: {file} " +
                          $"variants={_collection.variantCount} " +
                          $"states={_collection.totalGraphicsStateCount} " +
                          $"duracao={(Time.realtimeSinceStartup - _startedAt):F0}s");

#if WAGENHEIMER_PSO_UPLOAD
                StartUpload(file);
#endif
            }
            catch (Exception e)
            {
                Debug.LogError($"[PsoTrace] falhou ao salvar: {e.GetType().Name}: {e.Message}");
            }
        }

#if WAGENHEIMER_PSO_UPLOAD
        // Os nomes abaixo tambem sao as chaves gravadas pelo Forge no TextAsset de configuracao.
        private const string UploadConfigResource = "ForgePsoUploadConfig";
        private const string UploadUrlField = "WAGENHEIMER_PSO_UPLOAD_URL";
        private const string UploadKeyField = "WAGENHEIMER_PSO_UPLOAD_KEY";
        private const string UploadAppField = "WAGENHEIMER_PSO_UPLOAD_APP";
        private const int UploadTimeoutSeconds = 20;
        private const int UploadMaxAttempts = 2;
        private const float UploadRetryDelaySeconds = 2f;

        private static bool _uploadStarted;

        private sealed class UploadConfig
        {
            public string Url = string.Empty;
            public string Key = string.Empty;
            public string App = string.Empty;
        }

        private static void StartUpload(string graphicsStatePath)
        {
            if (_uploadStarted) return;
            _uploadStarted = true;

            var config = LoadUploadConfig();
            if (config == null) return;

            if (_driver == null)
            {
                Debug.LogWarning("[PsoTrace] upload ignorado: host do tracer indisponivel.");
                return;
            }

            try
            {
                _driver.StartCoroutine(UploadRoutine(config, graphicsStatePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PsoTrace] upload falhou ao iniciar: {e.GetType().Name}: {e.Message}");
            }
        }

        private static UploadConfig LoadUploadConfig()
        {
            try
            {
                var asset = Resources.Load<TextAsset>(UploadConfigResource);
                if (asset == null)
                {
                    Debug.LogWarning($"[PsoTrace] upload desativado: Resources/{UploadConfigResource} ausente.");
                    return null;
                }

                var config = new UploadConfig();
                var lines = asset.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in lines)
                {
                    var separator = line.IndexOf('=');
                    if (separator <= 0) continue;

                    var name = line.Substring(0, separator).Trim();
                    var value = line.Substring(separator + 1).Trim();
                    switch (name)
                    {
                        case UploadUrlField: config.Url = value; break;
                        case UploadKeyField: config.Key = value; break;
                        case UploadAppField: config.App = value; break;
                    }
                }

                if (string.IsNullOrWhiteSpace(config.Url) ||
                    string.IsNullOrWhiteSpace(config.Key) ||
                    string.IsNullOrWhiteSpace(config.App))
                {
                    var missing = string.Empty;
                    if (string.IsNullOrWhiteSpace(config.Url)) missing += " " + UploadUrlField;
                    if (string.IsNullOrWhiteSpace(config.Key)) missing += " " + UploadKeyField;
                    if (string.IsNullOrWhiteSpace(config.App)) missing += " " + UploadAppField;
                    Debug.LogWarning($"[PsoTrace] upload desativado: configuracao incompleta (faltam{missing}).");
                    return null;
                }

                return config;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PsoTrace] upload desativado: falha ao ler configuracao ({e.GetType().Name}: {e.Message}).");
                return null;
            }
        }

        private static IEnumerator UploadRoutine(UploadConfig config, string graphicsStatePath)
        {
            var device = SystemInfo.deviceModel;
            var note = $"Forge PSO self-upload · {Application.platform} · v{Application.version} · {SystemInfo.operatingSystem}";

            Debug.Log($"[PsoTrace] enviando ao Forge: {config.Url} (app={config.App}, device={device}).");
            yield return UploadFileRoutine(config, graphicsStatePath, "graphicsstate", device, note);

            var playerLog = FindPlayerLog();
            if (!string.IsNullOrEmpty(playerLog))
                yield return UploadFileRoutine(config, playerLog, "playerlog", device, note);
            else
                Debug.Log("[PsoTrace] Player.log nao encontrado; enviando apenas o graphicsstate.");
        }

        private static IEnumerator UploadFileRoutine(
            UploadConfig config, string path, string kind, string device, string note)
        {
            var readError = TryReadBytes(path, out var bytes);
            if (readError != null)
            {
                Debug.LogWarning($"[PsoTrace] upload de {kind} ignorado: nao foi possivel ler {path} ({readError.GetType().Name}: {readError.Message}).");
                yield break;
            }
            if (bytes == null || bytes.Length == 0)
            {
                Debug.LogWarning($"[PsoTrace] upload de {kind} ignorado: arquivo vazio ({path}).");
                yield break;
            }

            var fileName = Path.GetFileName(path);
            var contentType = kind == "playerlog" ? "text/plain" : "application/octet-stream";
            var endpoint = config.Url.TrimEnd('/') + "/api/runtime-artifacts";

            for (var attempt = 1; attempt <= UploadMaxAttempts; attempt++)
            {
                UnityWebRequest request = null;
                Exception buildError = null;
                try
                {
                    request = CreateUploadRequest(endpoint, config, bytes, fileName, contentType, kind, device, note);
                }
                catch (Exception e)
                {
                    buildError = e;
                }

                if (buildError != null)
                {
                    Debug.LogWarning($"[PsoTrace] upload de {kind} falhou ao montar requisicao: {buildError.GetType().Name}: {buildError.Message}");
                    yield break;
                }

                yield return request.SendWebRequest();

                var success = request.result == UnityWebRequest.Result.Success;
                var code = request.responseCode;
                var error = request.error;
                var body = ReadBody(request);
                request.Dispose();

                if (success)
                {
                    Debug.Log($"[PsoTrace] upload OK: {kind} {fileName} ({bytes.Length} bytes) HTTP {code}");
                    yield break;
                }

                var detail = string.IsNullOrEmpty(body) ? error : $"{error} {Clip(body, 200)}";
                Debug.LogWarning($"[PsoTrace] upload falhou: {kind} {fileName} (tentativa {attempt}/{UploadMaxAttempts}, HTTP {code}): {detail}");

                if (attempt < UploadMaxAttempts)
                    yield return new WaitForSecondsRealtime(UploadRetryDelaySeconds);
            }

            Debug.LogWarning($"[PsoTrace] upload desistiu de {kind} {fileName} apos {UploadMaxAttempts} tentativas.");
        }

        private static UnityWebRequest CreateUploadRequest(
            string endpoint, UploadConfig config, byte[] bytes, string fileName, string contentType,
            string kind, string device, string note)
        {
            var form = new WWWForm();
            form.AddBinaryData("file", bytes, fileName, contentType);
            form.AddField("appKey", config.App);
            form.AddField("kind", kind);
            form.AddField("device", device);
            form.AddField("note", note);

            var request = new UnityWebRequest(endpoint, "POST");
            request.uploadHandler = new UploadHandlerRaw(form.data);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", form.headers["Content-Type"]);
            request.SetRequestHeader("X-API-Key", config.Key);
            request.timeout = UploadTimeoutSeconds;
            return request;
        }

        private static Exception TryReadBytes(string path, out byte[] bytes)
        {
            try
            {
                bytes = File.ReadAllBytes(path);
                return null;
            }
            catch (Exception e)
            {
                bytes = null;
                return e;
            }
        }

        private static string ReadBody(UnityWebRequest request)
        {
            try
            {
                return request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Player.log do iOS fica em Library/Logs do container do app; Application.consoleLogPath
        /// e' o caminho oficial quando a plataforma o expõe. Tenta os dois sem falhar o upload.
        /// </summary>
        private static string FindPlayerLog()
        {
            try
            {
                var console = Application.consoleLogPath;
                if (!string.IsNullOrEmpty(console) && IsNonEmptyFile(console)) return console;

                var dataDir = Application.persistentDataPath;
                if (!string.IsNullOrEmpty(dataDir))
                {
                    var trimmed = dataDir.TrimEnd('/', '\\');
                    var container = Path.GetDirectoryName(trimmed);
                    if (!string.IsNullOrEmpty(container))
                    {
                        var iosLog = Path.Combine(container, "Library", "Logs", "Player.log");
                        if (IsNonEmptyFile(iosLog)) return iosLog;
                    }

                    var sameDirLog = Path.Combine(dataDir, "Player.log");
                    if (IsNonEmptyFile(sameDirLog)) return sameDirLog;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PsoTrace] nao foi possivel localizar o Player.log: {e.GetType().Name}: {e.Message}");
            }

            return null;
        }

        private static bool IsNonEmptyFile(string path)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists && info.Length > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string Clip(string value, int max) =>
            string.IsNullOrEmpty(value) || value.Length <= max ? value : value.Substring(0, max) + "...";
#endif

        private sealed class Driver : MonoBehaviour
        {
            private void Update()
            {
                if (Time.realtimeSinceStartup - _startedAt >= TraceSeconds) StopAndSave();
            }

            private void OnApplicationPause(bool paused)
            {
                if (paused) StopAndSave();
            }

            private void OnApplicationQuit() => StopAndSave();
        }
#else
        /// <summary>Sem o define de trace, nada acontece.</summary>
        public static void StopAndSave() { }
#endif
    }
}
