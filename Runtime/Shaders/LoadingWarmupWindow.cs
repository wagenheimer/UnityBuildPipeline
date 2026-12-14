using System.Collections;
using UnityEngine;

namespace Wagenheimer.BuildPipeline
{
    /// <summary>
    /// Janela de "settle" para telas de loading: mantem a cena recem-carregada desenhando, atras do
    /// overlay preto, ate o primeiro desenho parar de ser caro.
    ///
    /// Por que existe: o warm-up nativo do Unity 6 (GraphicsStateCollection, ver
    /// Project Settings > Graphics > Collection Startup Behavior) so' funciona onde ha PSO - D3D12,
    /// Vulkan, Metal. Em OpenGL ES, D3D11 e WebGL ele e' inutil: o primeiro draw de cada
    /// combinacao (shader + keywords + pass) compila no momento do draw. A forma de "aquecer" ali
    /// e' desenhar, e o lugar de desenhar e' atras do loading.
    ///
    /// Isso nao elimina o custo; move o custo para onde o jogador nao ve. A regra continua valendo:
    /// meca no aparelho antes e depois (ShaderCompileMonitor).
    ///
    /// Uso, na tela de loading, depois da cena ficar ativa e antes de revelar:
    ///   yield return LoadingWarmupWindow.Settle("village");
    /// </summary>
    public static class LoadingWarmupWindow
    {
        /// <summary>Frames minimos de tela preta depois da ativacao da cena.</summary>
        public const int DefaultMinFrames = 2;

        /// <summary>Frames consecutivos sem compilacao para considerar a cena quente.</summary>
        public const int DefaultQuietFrames = 2;

        /// <summary>Teto em segundos reais; protege contra conteudo que nunca estabiliza.</summary>
        public const float DefaultMaxSeconds = 1.5f;

        public static IEnumerator Settle()
            => Settle(null, DefaultMinFrames, DefaultQuietFrames, DefaultMaxSeconds);

        public static IEnumerator Settle(string label)
            => Settle(label, DefaultMinFrames, DefaultQuietFrames, DefaultMaxSeconds);

        /// <param name="label">Rotulo para o log (normalmente o nome da cena).</param>
        /// <param name="minFrames">Frames minimos, mesmo que nada esteja compilando.</param>
        /// <param name="quietFrames">Frames consecutivos sem compilacao para encerrar.</param>
        /// <param name="maxSeconds">Teto em segundos reais.</param>
        public static IEnumerator Settle(string label, int minFrames, int quietFrames, float maxSeconds)
        {
            if (minFrames < 0) minFrames = 0;
            if (quietFrames < 1) quietFrames = 1;

            var start = Time.realtimeSinceStartup;
            var frames = 0;
            var quiet = 0;
            var hitchFrames = 0;
            var hitCeiling = false;

            while (true)
            {
                yield return null;
                frames++;

                var hitch = ShaderCompileMonitor.LastFrameWasHitch;
                if (hitch) hitchFrames++;
                quiet = hitch ? 0 : quiet + 1;

                if (frames >= minFrames && quiet >= quietFrames) break;

                // O teto so' vale depois do minimo: um unico frame de ativacao de cena pode custar
                // segundos (2 s medidos na vila) e nao pode encerrar a janela antes de ela existir.
                if (frames >= minFrames && Time.realtimeSinceStartup - start >= maxSeconds)
                {
                    hitCeiling = true;
                    break;
                }
            }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (ShaderCompileMonitor.IsActive)
            {
                var elapsedMs = (Time.realtimeSinceStartup - start) * 1000f;
                UnityEngine.Debug.Log($"[WarmupWindow] '{(string.IsNullOrEmpty(label) ? "?" : label)}' " +
                                      $"segurou={frames}f ({elapsedMs:F0}ms) framesDeEngasgo={hitchFrames} " +
                                      $"motivo={(hitCeiling ? "TETO DE TEMPO" : "estabilizou")}");
            }
#endif
        }
    }
}
