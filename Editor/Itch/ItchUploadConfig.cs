using System;
using UnityEngine;

namespace Wagenheimer.BuildPipeline.Editor
{
    /// <summary>
    /// Per-project itch.io target: the account that owns the page and the page slug, plus the butler channel
    /// used for each desktop platform. Lives on <see cref="ProjectBuildConfig"/> and is exported in the catalog,
    /// where AppDeployHub reads it to run <c>butler push &lt;folder&gt; user/game:channel</c>. No secret here:
    /// the itch.io API key stays in the AppDeployHub vault (BUTLER_API_KEY on the agent).
    /// </summary>
    [Serializable]
    public class ItchUploadConfig
    {
        public const string DefaultChannelWindows = "windows";
        public const string DefaultChannelMac = "osx";
        public const string DefaultChannelLinux = "linux";

        [Tooltip("Enables the itch.io target for this project (catalog block read by AppDeployHub).")]
        public bool itchEnabled = false;

        [Tooltip("itch.io account that owns the page, e.g. 'greensaucegames' for greensaucegames.itch.io.")]
        public string itchUser = "";

        [Tooltip("Page slug, e.g. 'santas-holiday' for greensaucegames.itch.io/santas-holiday.")]
        public string itchGame = "";

        [Tooltip("butler channel for Windows builds. A name containing 'windows' or 'win' tags the upload as Windows.")]
        public string channelWindows = DefaultChannelWindows;

        [Tooltip("butler channel for macOS builds. A name containing 'osx' or 'mac' tags the upload as macOS.")]
        public string channelMac = DefaultChannelMac;

        [Tooltip("butler channel for Linux builds. A name containing 'linux' tags the upload as Linux.")]
        public string channelLinux = DefaultChannelLinux;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(itchUser) && !string.IsNullOrWhiteSpace(itchGame);

        /// <summary>butler target without channel: <c>user/game</c>. Empty when not configured.</summary>
        public string Target => IsConfigured ? $"{itchUser.Trim()}/{itchGame.Trim()}" : "";

        /// <summary>Public page URL. Empty when not configured.</summary>
        public string PageUrl => IsConfigured ? $"https://{itchUser.Trim()}.itch.io/{itchGame.Trim()}" : "";

        /// <summary>Channel for a desktop platform, falling back to itch's conventional names. Empty for non-desktop.</summary>
        public string ChannelFor(PlatformType platform) => platform switch
        {
            PlatformType.Windows64 or PlatformType.Windows32 => Fallback(channelWindows, DefaultChannelWindows),
            PlatformType.macOS => Fallback(channelMac, DefaultChannelMac),
            PlatformType.Linux64 => Fallback(channelLinux, DefaultChannelLinux),
            _ => ""
        };

        /// <summary>
        /// Reads <c>https://user.itch.io/game</c> (with or without scheme, trailing slash or query) into user and game.
        /// Returns false for anything that is not an itch.io page URL.
        /// </summary>
        public static bool TryParsePageUrl(string url, out string user, out string game)
        {
            user = "";
            game = "";
            if (string.IsNullOrWhiteSpace(url))
                return false;

            string text = url.Trim();
            int scheme = text.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0)
                text = text.Substring(scheme + 3);

            int cut = text.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0)
                text = text.Substring(0, cut);

            string[] parts = text.Trim('/').Split('/');
            if (parts.Length < 2)
                return false;

            const string host = ".itch.io";
            string domain = parts[0].ToLowerInvariant();
            if (!domain.EndsWith(host, StringComparison.Ordinal) || domain.Length <= host.Length)
                return false;

            user = domain.Substring(0, domain.Length - host.Length);
            game = parts[1].ToLowerInvariant();
            return user.Length > 0 && game.Length > 0 && user != "www";
        }

        private static string Fallback(string value, string fallback) =>
            string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}
