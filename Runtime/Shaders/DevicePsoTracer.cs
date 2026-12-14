#if WAGENHEIMER_PSO_TRACE
using System;
using System.IO;
using UnityEngine;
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
    ///   3. <c>adb pull</c> do arquivo logado no console;
    ///   4. copiar para <c>Assets/ShaderTraces/</c>, ligar <c>automate</c> e buildar release.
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
            }
            catch (Exception e)
            {
                Debug.LogError($"[PsoTrace] falhou ao salvar: {e.GetType().Name}: {e.Message}");
            }
        }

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
