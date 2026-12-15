using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// itch.io target: page (user/game), butler channels and one DRM-free profile per desktop platform.
    /// The upload itself runs in AppDeployHub (Forge agent, <c>butler push</c>); this section only declares
    /// what the catalog exports.
    /// </summary>
    internal sealed class BuildPipelineItchSection
    {
        public VisualElement Root { get; } = new VisualElement();

        public BuildPipelineItchSection(BuildPipelineSectionContext ctx)
        {
            var config = ctx.Config;
            config.itchUpload ??= new ItchUploadConfig();
            var upload = config.itchUpload;
            var so = new SerializedObject(config);

            var page = BuildPipelineUIStyle.CreateCard("🕹 itch.io Page",
                "Conta dona da página e o slug do jogo. O AppDeployHub envia cada plataforma com butler push user/game:canal, " +
                "usando a API key guardada no cofre do Hub (nunca neste asset).");

            var urlRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            var urlField = new TextField("Colar URL da página") { value = upload.PageUrl, style = { flexGrow = 1 } };
            urlRow.Add(urlField);
            urlRow.Add(BuildPipelineBuildSection.SmallButton("Preencher", () =>
            {
                if (!ItchUploadConfig.TryParsePageUrl(urlField.value, out string user, out string game))
                {
                    EditorUtility.DisplayDialog("itch.io", "Use o endereço da página, por exemplo https://greensaucegames.itch.io/santas-holiday.", "OK");
                    return;
                }

                upload.itchUser = user;
                upload.itchGame = game;
                upload.itchEnabled = true;
                ctx.SaveConfig(false);
            }));
            page.Add(urlRow);

            page.Add(new PropertyField(so.FindProperty("itchUpload.itchEnabled"), "Enabled"));
            page.Add(new PropertyField(so.FindProperty("itchUpload.itchUser"), "User"));
            page.Add(new PropertyField(so.FindProperty("itchUpload.itchGame"), "Game (slug)"));
            page.Add(BuildPipelineUIStyle.CreateCallout(
                upload.IsConfigured ? $"✔ Destino: {upload.Target} · {upload.PageUrl}" : "⚠ Preencha usuário e slug (ou cole a URL da página).",
                upload.IsConfigured ? "ok" : "warn"));
            Root.Add(page);

            var channels = BuildPipelineUIStyle.CreateCard("📡 butler Channels",
                "Um canal por plataforma. Nomes com windows/osx/linux fazem o itch.io marcar a plataforma do download sozinho.");
            channels.Add(new PropertyField(so.FindProperty("itchUpload.channelWindows"), "Windows"));
            channels.Add(new PropertyField(so.FindProperty("itchUpload.channelMac"), "macOS"));
            channels.Add(new PropertyField(so.FindProperty("itchUpload.channelLinux"), "Linux"));
            Root.Add(channels);

            var missing = ItchProfileAdvisor.MissingDesktopPlatforms(config);
            var create = missing.Count == 0
                ? null
                : BuildPipelineBuildSection.SmallButton($"+ Criar {missing.Count} perfil(s)", () =>
                {
                    ItchProfileAdvisor.AddMissingDesktopProfiles(config);
                    ctx.RebuildAll();
                });
            var profiles = BuildPipelineUIStyle.CreateCard("📋 itch.io Profiles",
                "Perfis com publisher itch.io: sem Steam (o pipeline injeta DISABLESTEAMWORKS) e com subpasta Windows/Mac/Linux, " +
                "como os perfis Steam.", create);
            foreach (string line in ItchProfileAdvisor.Describe(config))
                profiles.Add(BuildPipelineUIStyle.CreateText(line));
            Root.Add(profiles);

            Root.Bind(so);
        }
    }
}
