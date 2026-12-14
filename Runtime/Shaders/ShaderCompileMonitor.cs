using System;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Wagenheimer.BuildPipeline
{
    /// <summary>
    /// Mede o custo de entrada de area: tempo de frame, pior frame e quantos frames ficaram acima do
    /// orcamento mobile (16,67 ms x 0,65 = 10,83 ms), com resumo por janela de loading.
    ///
    /// Por que tempo de frame e nao contagem de compilacao: o <c>ProfilerRecorder</c> de marcador
    /// (<c>Shader.CreateGPUProgram</c>) guarda a ultima amostra e nao zera por frame, entao
    /// "Count &gt; 0" fica verdadeiro para sempre e produz ficcao (medido: 384 compiles/frame, 100% dos
    /// frames "compilando"). A contagem confiavel de compilacao vem do log do player com
    /// "Log Shader Compilation" ligado: linha "Uploaded shader variant ... time: X ms".
    /// Tempo de frame, ao contrario, esta sempre disponivel, inclusive em release.
    ///
    /// Compilado sempre, mas so' age quando <see cref="Install"/> instala (Editor/dev build ou
    /// define LOADING_TIMING). Nao depende de DEVELOPMENT_BUILD, que esta deprecado no Unity 6.7.
    ///
    /// Uso:
    ///   ShaderCompileMonitor.BeginLoad("village");
    ///   ... carregar cena ...
    ///   ShaderCompileMonitor.EndLoad("village");
    /// </summary>
    public static class ShaderCompileMonitor
    {
        /// <summary>Orcamento mobile: 16,67 ms (60 fps) x 0,65 de folga termica.</summary>
        public const float MobileFrameBudgetMs = 10.83f;

        /// <summary>Acima disso o frame e' um engasgo de verdade (abaixo de 20 fps), nao gameplay a 30 fps.</summary>
        public const float HitchFrameMs = 50f;

        /// <summary>Desliga o monitor sem recompilar.</summary>
        public static bool Enabled = true;

        public static bool IsActive => _driver != null;

        /// <summary>O ultimo frame foi um engasgo (&gt; <see cref="HitchFrameMs"/>).</summary>
        public static bool LastFrameWasHitch => _lastFrameMs > HitchFrameMs;

        private static Driver _driver;

        private static int _frame;
        private static float _lastFrameMs;
        private static float _worstFrameMs;
        private static int _hitchFrames;

        private static bool _inLoad;
        private static string _loadLevel;
        private static int _loadFrames;
        private static int _loadFramesOverBudget;
        private static int _loadHitchFrames;
        private static float _loadWorstFrameMs;
        private static float _loadStartRealtime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_driver != null || !Enabled) return;
            if (!Application.isEditor && !Debug.isDebugBuild && !ForcedByDefine()) return;

            var host = new GameObject("[ShaderCompileMonitor]");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _driver = host.AddComponent<Driver>();

            Debug.Log($"[ShaderCompile] monitor ativo. device={SystemInfo.graphicsDeviceType} " +
                      $"deviceName={SystemInfo.deviceModel} os={SystemInfo.operatingSystem} " +
                      $"devBuild={Debug.isDebugBuild} orcamento={MobileFrameBudgetMs:F2}ms " +
                      $"limiarDeEngasgo={HitchFrameMs:F0}ms");
        }

        private static bool ForcedByDefine()
        {
#if LOADING_TIMING
            return true;
#else
            return false;
#endif
        }

        /// <summary>Abre uma janela de loading; o que acontecer dentro dela e' custo de entrada de area.</summary>
        public static void BeginLoad(string level)
        {
            if (_driver == null) return;

            _inLoad = true;
            _loadLevel = level;
            _loadFrames = 0;
            _loadFramesOverBudget = 0;
            _loadHitchFrames = 0;
            _loadWorstFrameMs = 0f;
            _loadStartRealtime = Time.realtimeSinceStartup;

            Debug.Log($"[ShaderCompile] ===== loading '{level}' comecou =====");
        }

        /// <summary>Fecha a janela e resume o custo dela.</summary>
        public static void EndLoad(string level)
        {
            if (_driver == null || !_inLoad) return;

            _inLoad = false;
            var wallMs = (Time.realtimeSinceStartup - _loadStartRealtime) * 1000f;
            var name = string.IsNullOrEmpty(level) ? _loadLevel : level;

            Debug.Log($"[ShaderCompile] ===== loading '{name}' fim ===== " +
                      $"duracao={wallMs:F0}ms frames={_loadFrames} piorFrame={_loadWorstFrameMs:F0}ms " +
                      $"framesAcimaDoOrcamento={_loadFramesOverBudget} framesDeEngasgo={_loadHitchFrames}");

            if (_loadHitchFrames > 0)
                Debug.Log($"[ShaderCompile] ACAO: {_loadHitchFrames} frame(s) de engasgo dentro do loading. " +
                          "Se o pior frame passar de ~100 ms, e' compilacao de shader: cruze com as linhas " +
                          "'Uploaded shader variant ... time: X ms' do log.");
        }

        private static void Tick()
        {
            _frame++;
            var frameMs = Time.unscaledDeltaTime * 1000f;
            _lastFrameMs = frameMs;

            if (frameMs > HitchFrameMs) _hitchFrames++;
            if (frameMs > _worstFrameMs) _worstFrameMs = frameMs;

            if (_inLoad)
            {
                _loadFrames++;
                if (frameMs > MobileFrameBudgetMs) _loadFramesOverBudget++;
                if (frameMs > HitchFrameMs) _loadHitchFrames++;
                if (frameMs > _loadWorstFrameMs) _loadWorstFrameMs = frameMs;
            }

            if (frameMs > 250f)
            {
                var scene = SceneManager.GetActiveScene().name;
                var where = _inLoad ? $"load:{_loadLevel}" : "gameplay";
                Debug.Log($"[ShaderCompile] ENGASTO f={_frame} {where} scene={scene} dt={frameMs:F0}ms " +
                          $"engasgosNaSessao={_hitchFrames}");
            }
        }

        private static void Summary()
        {
            Debug.Log($"[ShaderCompile] ===== resumo da sessao ===== frames={_frame} " +
                      $"piorFrame={_worstFrameMs:F0}ms framesDeEngasgo={_hitchFrames} " +
                      $"device={SystemInfo.graphicsDeviceType}");
        }

        private sealed class Driver : MonoBehaviour
        {
            private void Update() => Tick();

            private void OnApplicationQuit() => Summary();

            private void OnDestroy() => _driver = null;
        }
    }
}
