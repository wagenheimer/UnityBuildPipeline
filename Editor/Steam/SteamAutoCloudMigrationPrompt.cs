using System.Linq;
using System.Text;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Builds the prompt that asks an AI assistant to move the game's save to a deterministic, cloud-safe folder on
    /// every OS and to import the saves players already have in the old folders. It carries what
    /// <see cref="SteamAutoCloudScanner"/> found (files, lines, problems) so the assistant starts from the evidence.
    /// </summary>
    public static class SteamAutoCloudMigrationPrompt
    {
        public static string Build(SteamAutoCloudScanResult scan, string company, string product, string bundleId, string configAssetPath)
        {
            var unityFolder = SteamAutoCloudScanner.UnityFolder(company, product);
            var windows = Pick(scan?.WindowsSubdirectory, unityFolder);
            var b = new StringBuilder();

            b.AppendLine("# Migração do save para um caminho determinístico (compatível com Steam Auto-Cloud)");
            b.AppendLine();
            b.AppendLine("Você está num projeto Unity. Objetivo: o save do jogador deve ser SEMPRE o mesmo arquivo, na MESMA pasta relativa,");
            b.AppendLine("em Windows, macOS e Linux, sem perder nenhum save que jogadores já têm nas pastas antigas.");
            b.AppendLine($"PlayerSettings: companyName = \"{company}\", productName = \"{product}\", bundle = \"{bundleId}\".");
            b.AppendLine();

            b.AppendLine("## O que a varredura automática encontrou");
            if (scan == null || (scan.Evidence.Count == 0 && scan.Issues.Count == 0))
            {
                b.AppendLine("- Nada conclusivo: localize você mesmo o código que monta a pasta do save (SpecialFolder, persistentDataPath, SaveFolder, File.WriteAll*).");
            }
            else
            {
                foreach (var line in scan.Evidence)
                    b.AppendLine("- " + line);
                foreach (var issue in scan.Issues)
                    b.AppendLine("- " + issue);
                if (scan.FilePattern.Length > 0)
                    b.AppendLine($"- Arquivos de save: {scan.FilePattern}");
            }
            b.AppendLine("Confirme lendo o código: a varredura é heurística. Procure também outros pontos que leem/gravam o save.");
            b.AppendLine();

            b.AppendLine("## Pasta canônica (destino) por SO");
            b.AppendLine($"- Windows: %APPDATA%/{windows}  (Environment.SpecialFolder.ApplicationData — mantenha EXATAMENTE a pasta atual do Windows, se já existe, para não mexer em quem já joga)");
            b.AppendLine($"- macOS:   ~/Library/Application Support/{windows}  (monte com Environment.GetFolderPath(SpecialFolder.Personal) + \"Library/Application Support\"; NUNCA Application.persistentDataPath)");
            b.AppendLine($"- Linux:   ~/.config/unity3d/{unityFolder}  (= Application.persistentDataPath no Linux, que é determinístico; ou $XDG_CONFIG_HOME se definido, documentando a escolha)");
            b.AppendLine("Use a mesma pasta final (o mesmo nome do jogo) nos três SOs. Nada de caminho absoluto gravado dentro do save.");
            b.AppendLine();

            b.AppendLine("## Pastas antigas a importar (origem), na ordem de prioridade");
            b.AppendLine("- O valor atual de Application.persistentDataPath em runtime (no macOS pode ser qualquer uma das duas abaixo).");
            b.AppendLine($"- macOS: ~/Library/Application Support/unity.{company}.{product}");
            b.AppendLine($"- macOS: ~/Library/Application Support/{unityFolder}");
            b.AppendLine($"- macOS: ~/Library/Application Support/{bundleId}");
            b.AppendLine($"- Windows: %USERPROFILE%/AppData/LocalLow/{unityFolder} (se algum build antigo usou persistentDataPath no Windows)");
            b.AppendLine($"- Linux: ~/.config/unity3d/{unityFolder} (se o destino mudar)");
            b.AppendLine("- Qualquer outro caminho que o histórico do git mostre que o jogo já usou (rode git log -p no arquivo que monta a pasta).");
            b.AppendLine("Ignore a origem que for igual ao destino (compare caminhos completos normalizados) e as que não existem.");
            b.AppendLine();

            b.AppendLine("## O que implementar");
            b.AppendLine("1. Uma classe estática `SavePaths` com `SaveFolder` (o destino acima, por RuntimePlatform, inclusive Editor) e `LegacyFolders()` (as origens).");
            b.AppendLine("   Troque TODO uso antigo da pasta do save por `SavePaths.SaveFolder` (inclusive o método que hoje monta a pasta).");
            b.AppendLine("2. Uma classe `SaveMigration.Run()` chamada UMA vez, antes de qualquer leitura do save (no ponto de boot que hoje cria a pasta):");
            b.AppendLine("   - Se o destino já tem arquivo de save: NÃO sobrescreva nada (a Steam Cloud pode já ter baixado o save certo antes do jogo abrir).");
            b.AppendLine("   - Senão, entre as pastas antigas que têm save, escolha a de arquivo mais recente (LastWriteTimeUtc) e COPIE os arquivos do save");
            b.AppendLine("     (e subpastas que o jogo usa) para o destino. Nunca mova nem apague a origem: ela fica como backup.");
            b.AppendLine("   - Copie para `.tmp` e renomeie no fim, para não deixar save pela metade se o jogo fechar no meio.");
            b.AppendLine("   - Registre a migração num marcador FORA do padrão sincronizado (ex.: `migration.json` com origem, data e versão) para não repetir.");
            b.AppendLine("   - Trate exceções sem travar o boot: em erro, logue e siga com o destino (vazio = jogo novo), nunca apague nada.");
            b.AppendLine("   - Logue (Debug.Log) origem, destino e arquivos copiados.");
            b.AppendLine("3. Gravação robusta do save: escrever em `<arquivo>.tmp` e trocar com File.Replace/File.Move (com backup `.bak` fora do padrão sincronizado).");
            b.AppendLine("4. Não sincronize configuração da máquina (resolução, qualidade, controles): fique em PlayerPrefs ou arquivo com outra extensão.");
            b.AppendLine("5. Nomes de arquivo com a MESMA caixa em todo lugar (Linux diferencia maiúsculas).");
            b.AppendLine("6. Testes EditMode para `SaveMigration` usando pastas temporárias: destino vazio + 1 origem; destino já com save (não sobrescreve);");
            b.AppendLine("   duas origens (pega a mais recente); origem inexistente; segunda execução (não faz nada).");
            b.AppendLine();

            b.AppendLine("## Depois do código");
            b.AppendLine($"- Preencha o bloco `autoCloud` de {configAssetPath}: enabled 1, filePattern (só os arquivos do save), recursive 1,");
            b.AppendLine($"  windowsSubdirectory \"{windows}\", macSubdirectory \"{windows}\", linuxSubdirectory \".config/unity3d/{unityFolder}\".");
            b.AppendLine("- Abra Build Pipeline ▸ Steam ▸ Auto-Cloud, confira os avisos e copie a configuração para o Steamworks (App Admin ▸ Steam Cloud).");
            b.AppendLine("- Roteiro de teste manual: save no Windows → abrir no Mac/Linux e ver o mesmo progresso; save antigo em cada pasta legada → primeira");
            b.AppendLine("  abertura importa; console da Steam: testappcloudpaths <AppID> e set_spew_level 4 4.");
            b.AppendLine();
            b.AppendLine("Mostre o diff e explique cada decisão. Não altere nada além do código do save e do bloco autoCloud.");

            return b.ToString();
        }

        private static string Pick(string value, string fallback) =>
            string.IsNullOrWhiteSpace(value) ? fallback : SteamAutoCloudPlanner.Normalize(value);
    }
}
