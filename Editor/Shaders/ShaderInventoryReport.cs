using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Relatorio build-time de materiais e shaders por cena de build.
    ///
    /// Para que serve: em jogo com camera quase estatica e conteudo fixo, o conjunto de shaders que
    /// uma cena pode pedir e' fechado. Este relatorio fecha esse conjunto a partir das dependencias
    /// das cenas (sem abrir cena nenhuma), para decidir:
    ///   - o que pode sair do build (shader/livraria sem referencia);
    ///   - a ordem de aquecimento (o que aparece primeiro);
    ///   - quais combinacoes shader+keywords existem, que e' o limite superior de variantes.
    ///
    /// Saida: &lt;projeto&gt;/Docs/ShaderInventory.md e &lt;projeto&gt;/Docs/shader-inventory.csv
    ///
    /// Menu: Tools > Wagenheimer > Build Pipeline > Shader Inventory Report
    /// CLI:  unity command script eval --code "return ShaderInventoryReport.Generate();"
    /// </summary>
    public static class ShaderInventoryReport
    {
        private const string OutputFolder = "Docs";
        private const string MarkdownFile = "ShaderInventory.md";
        private const string CsvFile = "shader-inventory.csv";

        [MenuItem("Tools/Wagenheimer/Build Pipeline/Shader Inventory Report")]
        private static void GenerateFromMenu()
        {
            var summary = Generate();
            Debug.Log("[ShaderInventory] " + summary);
            EditorUtility.RevealInFinder(Path.Combine(ProjectRoot(), OutputFolder, MarkdownFile));
        }

        /// <summary>Gera os dois arquivos e devolve uma linha de resumo.</summary>
        public static string Generate()
        {
            var outDir = Path.Combine(ProjectRoot(), OutputFolder);
            Directory.CreateDirectory(outDir);

            var markdown = new StringBuilder();
            markdown.AppendLine("# Inventario de shaders por cena (build-time)");
            markdown.AppendLine();
            markdown.AppendLine($"Gerado em {DateTime.Now:yyyy-MM-dd HH:mm}. Unity {Application.unityVersion}.");
            markdown.AppendLine();
            markdown.AppendLine("Cada material listado aqui e' o que o build pode incluir naquela cena. " +
                                "As cores mudam; a lista de shaders nao. Use para decidir strip de variantes e ordem de aquecimento.");
            markdown.AppendLine();

            AppendRenderConfig(markdown);

            var csv = new StringBuilder();
            csv.AppendLine("scene,material,shader,keywords");

            var sceneBlocks = new List<string>();
            var globalMaterialsPerShader = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var globalCombinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var shaderAssetCount = AssetDatabase.FindAssets("t:Shader").Length;

            foreach (var scene in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                var sceneName = Path.GetFileNameWithoutExtension(scene.path);

                string[] dependencies;
                try
                {
                    dependencies = AssetDatabase.GetDependencies(scene.path, true);
                }
                catch (Exception e)
                {
                    sceneBlocks.Add($"### {sceneName}\n- ERRO lendo dependencias: {e.Message}\n");
                    continue;
                }

                var materials = dependencies
                    .Where(p => p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                var perShader = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var combinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var materialPath in materials)
                {
                    var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                    if (material == null || material.shader == null) continue;

                    var shaderName = material.shader.name;
                    var keywords = string.Join(" ", material.shaderKeywords.OrderBy(k => k, StringComparer.Ordinal));

                    perShader[shaderName] = perShader.TryGetValue(shaderName, out var used) ? used + 1 : 1;
                    globalMaterialsPerShader[shaderName] =
                        globalMaterialsPerShader.TryGetValue(shaderName, out var total) ? total + 1 : 1;

                    combinations.Add($"{shaderName}|{keywords}");
                    globalCombinations.Add($"{shaderName}|{keywords}");

                    csv.Append(sceneName).Append(',')
                       .Append('"').Append(Path.GetFileNameWithoutExtension(materialPath)).Append('"').Append(',')
                       .Append(shaderName).Append(',')
                       .Append('"').Append(keywords).Append('"').AppendLine();
                }

                var block = new StringBuilder();
                block.AppendLine($"### {sceneName}");
                block.AppendLine($"- materiais: {materials.Length} | shaders distintos: {perShader.Count} | " +
                                 $"combinacoes shader+keywords: {combinations.Count}");

                foreach (var pair in perShader
                             .OrderByDescending(p => p.Value)
                             .ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
                {
                    block.AppendLine($"  - {pair.Key} ({pair.Value})");
                }

                block.AppendLine();
                sceneBlocks.Add(block.ToString());
            }

            markdown.AppendLine("## Resumo por cena");
            markdown.AppendLine();
            foreach (var block in sceneBlocks) markdown.AppendLine(block);

            markdown.AppendLine("## Projeto x cenas");
            markdown.AppendLine();
            markdown.AppendLine($"- Assets com .shader no projeto (inclui pacotes importados): {shaderAssetCount}");
            markdown.AppendLine($"- Shaders distintos referenciados por cena de build: {globalMaterialsPerShader.Count}");
            markdown.AppendLine($"- Combinacoes shader+keywords distintas (limite superior de variantes por draw): {globalCombinations.Count}");
            markdown.AppendLine();
            markdown.AppendLine("### Ranking global de uso");
            markdown.AppendLine();
            foreach (var pair in globalMaterialsPerShader.OrderByDescending(p => p.Value))
                markdown.AppendLine($"- {pair.Key} ({pair.Value} materiais)");

            var markdownPath = Path.Combine(outDir, MarkdownFile);
            var csvPath = Path.Combine(outDir, CsvFile);
            File.WriteAllText(markdownPath, markdown.ToString(), new UTF8Encoding(false));
            File.WriteAllText(csvPath, csv.ToString(), new UTF8Encoding(false));

            AssetDatabase.Refresh();

            return $"shaders referenciados={globalMaterialsPerShader.Count}, " +
                   $"combinacoes={globalCombinations.Count}, shaders no projeto={shaderAssetCount}, " +
                   $"md={markdownPath}, csv={csvPath}";
        }

        private static string ProjectRoot()
        {
            var data = Application.dataPath;
            return Path.GetDirectoryName(data) ?? data;
        }

        private static void AppendRenderConfig(StringBuilder markdown)
        {
            markdown.AppendLine("## Configuracao de render");

            foreach (var target in new[] { BuildTarget.Android, BuildTarget.iOS, BuildTarget.StandaloneWindows64 })
            {
                try
                {
                    markdown.AppendLine($"- GraphicsAPIs[{target}]: " +
                                        string.Join(", ", PlayerSettings.GetGraphicsAPIs(target).Select(a => a.ToString())));
                }
                catch
                {
                    // Plataforma sem suporte instalado: ignora.
                }
            }

            markdown.AppendLine($"- AndroidTargetArchitectures: {PlayerSettings.Android.targetArchitectures}");
            markdown.AppendLine($"- QualitySettings: {string.Join(" | ", QualitySettings.names)}");
            markdown.AppendLine($"- Nivel atual: {QualitySettings.GetQualityLevel()} " +
                                $"({QualitySettings.names[QualitySettings.GetQualityLevel()]})");
            markdown.AppendLine();

            for (var i = 0; i < QualitySettings.names.Length; i++)
            {
                string pipeline;
                try
                {
                    var asset = QualitySettings.GetRenderPipelineAssetAt(i);
                    pipeline = asset != null ? asset.name : "(default do GraphicsSettings)";
                }
                catch (Exception e)
                {
                    pipeline = $"(erro: {e.GetType().Name})";
                }

                markdown.AppendLine($"- [{i}] {QualitySettings.names[i]}: pipeline={pipeline}");
            }

            markdown.AppendLine();
            markdown.AppendLine("> Sem PSO (OpenGL ES, D3D11, WebGL) o warm-up nativo do Unity nao atua: " +
                                "ali se aquece desenhando, atras do loading (LoadingWarmupWindow).");
            markdown.AppendLine();
        }
    }
}
