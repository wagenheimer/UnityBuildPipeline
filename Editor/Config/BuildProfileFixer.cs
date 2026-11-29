using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// One-click fixes for the validator findings shown in the Profile Matrix. Only unambiguous cases
    /// are fixed; anything that needs a human decision stays manual.
    /// </summary>
    public static class BuildProfileFixer
    {
        public static bool CanFix(string code) => code is
            "id-implicit" or "full-with-ads" or "free-without-ads" or
            "bundle-missing" or "bundle-duplicate" or "output-duplicate" or
            "preset-missing" or "define-conflict" or
            "define-required-missing" or "define-forbidden-present" or "tracking-off-ios" or
            "language-lock-auto" or "name-missing" or "publisher-platform" or "steam-unflagged";

        /// <summary>What the "Corrigir" button will do, shown as its tooltip.</summary>
        public static string Describe(BuildProfileIssue issue) => issue?.Code switch
        {
            "define-required-missing" => $"Adiciona '{issue.Symbol}' aos defines do perfil (e tira um '!{issue.Symbol}' que o esteja removendo).",
            "define-forbidden-present" => $"Adiciona '!{issue.Symbol}' ao perfil, removendo o define só deste build.",
            "tracking-off-ios" => $"Tira '{issue.Symbol}' (e '!{issue.Symbol}') deste perfil: ATT só existe no iOS.",
            "language-lock-auto" => "Volta o idioma do perfil para Auto.",
            "name-missing" => "Usa o nome do publisher como displayName.",
            "publisher-platform" => "Troca a plataforma do perfil para a que o publisher indica.",
            "steam-unflagged" => "Marca o perfil como Steam.",
            _ => "Correção automática."
        };

        public static bool TryFix(
            ProjectBuildConfig config, PublisherProfile profile, BuildProfileIssue issue, BuildCatalogTracking tracking)
        {
            if (profile == null || issue == null)
                return false;

            switch (issue.Code)
            {
                case "id-implicit":
                    profile.id = profile.publisher.ToString();
                    return true;

                case "full-with-ads":
                    if (string.IsNullOrWhiteSpace(tracking?.adsDefine))
                        return false;
                    RemoveDefine(profile, tracking.adsDefine);
                    RemoveDefine(profile, "-" + tracking.adsDefine);
                    AddDefine(profile, "!" + tracking.adsDefine);
                    return true;

                case "free-without-ads":
                    if (string.IsNullOrWhiteSpace(tracking?.adsDefine))
                        return false;
                    RemoveDefine(profile, "!" + tracking.adsDefine);
                    RemoveDefine(profile, "-" + tracking.adsDefine);
                    AddDefine(profile, tracking.adsDefine);
                    return true;

                case "bundle-missing":
                {
                    string baseBundle = (config?.defaultBundleIdentifier ?? "").Trim();
                    if (baseBundle.Length == 0)
                        return false;

                    profile.bundleIdentifier = profile.isFullGame && !baseBundle.EndsWith("Full", StringComparison.OrdinalIgnoreCase)
                        ? baseBundle + "Full"
                        : baseBundle;
                    return true;
                }

                case "bundle-duplicate":
                    profile.bundleIdentifier = (profile.bundleIdentifier ?? "").Trim() +
                                               (profile.isFullGame ? "Full" : "Free");
                    return true;

                case "output-duplicate":
                    profile.outputSubfolder = AppendMarker(profile.outputSubfolder, profile.isFullGame ? "Full" : "Free");
                    return true;

                case "preset-missing":
                {
                    if (config == null)
                        return false;

                    var unknown = BuildDefineResolver.UnknownPresets(config, profile);
                    if (unknown.Count == 0)
                        return false;

                    profile.definePresets.RemoveAll(id => unknown.Any(u =>
                        string.Equals(id?.Trim(), u, StringComparison.OrdinalIgnoreCase)));
                    return true;
                }

                case "define-conflict":
                {
                    if (profile.scriptingDefines == null)
                        return false;

                    var additions = profile.scriptingDefines
                        .Where(define => !IsRemoval(define))
                        .Select(define => define.Trim())
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                    int removed = profile.scriptingDefines.RemoveAll(define =>
                        IsRemoval(define) && additions.Contains(define.TrimStart('!', '-').Trim()));

                    return removed > 0;
                }

                case "define-required-missing":
                    if (string.IsNullOrWhiteSpace(issue.Symbol))
                        return false;
                    RemoveDefine(profile, "!" + issue.Symbol);
                    RemoveDefine(profile, "-" + issue.Symbol);
                    AddDefine(profile, issue.Symbol);
                    return true;

                case "define-forbidden-present":
                    if (string.IsNullOrWhiteSpace(issue.Symbol))
                        return false;
                    RemoveDefine(profile, issue.Symbol);
                    AddDefine(profile, "!" + issue.Symbol);
                    return true;

                case "tracking-off-ios":
                    if (string.IsNullOrWhiteSpace(issue.Symbol))
                        return false;
                    RemoveDefine(profile, issue.Symbol);
                    RemoveDefine(profile, "!" + issue.Symbol);
                    RemoveDefine(profile, "-" + issue.Symbol);
                    return true;

                case "language-lock-auto":
                    profile.languageMode = ProfileLanguageMode.Auto;
                    return true;

                case "name-missing":
                    profile.displayName = profile.publisher.ToString();
                    return true;

                case "publisher-platform":
                {
                    var platform = PlatformFromPublisher(profile.publisher);
                    if (platform == null || platform == profile.platform)
                        return false;
                    profile.platform = platform.Value;
                    return true;
                }

                case "steam-unflagged":
                    profile.isSteam = true;
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>Applies every fixable issue of one profile. Returns how many were fixed.</summary>
        public static int FixAll(
            ProjectBuildConfig config, PublisherProfile profile, IEnumerable<BuildProfileIssue> issues,
            BuildCatalogTracking tracking)
        {
            int fixedCount = 0;

            foreach (var issue in issues.ToList())
            {
                if (TryFix(config, profile, issue, tracking))
                    fixedCount++;
            }

            return fixedCount;
        }

        private static void AddDefine(PublisherProfile profile, string define)
        {
            profile.scriptingDefines ??= new List<string>();

            bool exists = profile.scriptingDefines.Any(value =>
                string.Equals(value?.Trim(), define, StringComparison.OrdinalIgnoreCase));

            if (!exists)
                profile.scriptingDefines.Add(define);
        }

        private static void RemoveDefine(PublisherProfile profile, string define)
        {
            profile.scriptingDefines?.RemoveAll(value =>
                string.Equals(value?.Trim(), define, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The platform a publisher name points to, same rule the validator uses (null when it says nothing).</summary>
        internal static PlatformType? PlatformFromPublisher(Publisher publisher)
        {
            string name = publisher.ToString();
            if (name.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0) return PlatformType.Android;
            if (name.IndexOf("iOS", StringComparison.OrdinalIgnoreCase) >= 0) return PlatformType.iOS;
            if (name.IndexOf("Mac", StringComparison.OrdinalIgnoreCase) >= 0) return PlatformType.macOS;
            return null;
        }

        private static bool IsRemoval(string define)
        {
            string value = define?.Trim();
            return !string.IsNullOrEmpty(value) && (value[0] == '!' || value[0] == '-');
        }

        private static string AppendMarker(string output, string marker)
        {
            string value = (output ?? "").Trim();
            if (value.Length == 0)
                return $"Builds/Publishers/{marker}/";

            string trimmed = value.TrimEnd('/', '\\');
            string trailing = value.EndsWith("/") ? "/" : value.EndsWith("\\") ? "\\" : "";
            return $"{trimmed} {marker}{trailing}";
        }
    }
}
