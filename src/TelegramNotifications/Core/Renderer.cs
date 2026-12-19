using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

public static partial class Renderer
{
    /// <summary>Nombres de campo de las plantillas de Telegram Notifier, para que las importadas sigan valiendo.</summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["item.Name"] = "name",
        ["serie.Name"] = "name",
        ["album.Name"] = "name",
        ["audio.Name"] = "name",
        ["item.Overview"] = "overview",
        ["item.ProductionYear"] = "year",
        ["season.Series.Name"] = "series",
        ["episode.Series.Name"] = "series",
        ["seasonNumber"] = "season",
        ["eSeasonNumber"] = "season",
        ["playbackSeasonNumber"] = "season",
        ["episodeNumber"] = "episode",
        ["playbackEpisodeNumber"] = "episode",
        ["eventArgs.Item.Name"] = "name",
        ["eventArgs.Item.Overview"] = "overview",
        ["eventArgs.Item.ProductionYear"] = "year",
        ["eventArgs.Item.Genres"] = "genres",
        ["eventArgs.Item.MediaType"] = "mediatype",
        ["eventArgs.Item.Series.Name"] = "series",
        ["eventArgs.Item.Series.Genres"] = "genres",
        ["eventArgs.Users[0].Username"] = "user",
        ["eventArgs.DeviceName"] = "device",
        ["eventArgs.Session.PlayState.PlayMethod"] = "playmethod",
        ["eventArgs.Argument.Username"] = "user",
        ["eventArgs.Argument.User.Name"] = "user",
        ["eventArgs.Argument.DeviceName"] = "device",
        ["eventArgs.Argument.SessionInfo.DeviceName"] = "device",
        ["eventArgs.Argument.Client"] = "client",
        ["eventArgs.Argument.Name"] = "name",
        ["eventArgs.Argument.Version"] = "version",
        ["eventArgs.Argument.Changelog"] = "changelog",
        ["eventArgs.InstallationInfo"] = "name",
        ["eventArgs.VersionInfo"] = "version",
        ["eventArgs.Exception"] = "detail",
        ["eventArgs.Task.Name"] = "name",
        ["eventArgs.Task.Description"] = "description",
        ["eventArgs.Task.Category"] = "category",
        ["eventArgs.Task.CurrentProgress"] = "progress",
    };

    [GeneratedRegex(@"\{([A-Za-z][A-Za-z0-9_.\[\]]*)\}")]
    private static partial Regex Placeholder();

    /// <summary>
    /// Sustituye {campo} escapando HTML. Una línea cuyos campos están todos vacíos se quita,
    /// y los paréntesis vacíos también.
    /// </summary>
    public static string Render(string template, IReadOnlyDictionary<string, string?> fields)
    {
        string? Value(Match m)
        {
            var name = m.Groups[1].Value;
            return fields.TryGetValue(name, out var v)
                || (Aliases.TryGetValue(name, out var mine) && fields.TryGetValue(mine, out v)) ? v : null;
        }

        var lines = new List<string>();
        foreach (var line in template.Replace("\r", string.Empty).Split('\n'))
        {
            var found = Placeholder().Matches(line);
            if (found.Count > 0 && found.All(m => string.IsNullOrWhiteSpace(Value(m))))
            {
                continue;
            }

            var text = Placeholder().Replace(line, m => WebUtility.HtmlEncode(Value(m)) ?? string.Empty);
            lines.Add(Regex.Replace(text.Replace("()", string.Empty), " {2,}", " ").Trim());
        }

        return Regex.Replace(string.Join('\n', lines), "\n{3,}", "\n\n").Trim();
    }

    /// <summary>Texto plano a HTML de Telegram, sin tocar tildes ni emojis para que se pueda seguir editando.</summary>
    public static string EscapeTemplate(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>Recorta sin partir una etiqueta: solo se acortan campos de texto plano antes de renderizar.</summary>
    public static string? Shorten(string? text, int max) =>
        text is null || text.Length <= max ? text : text[..max].TrimEnd() + "…";
}
