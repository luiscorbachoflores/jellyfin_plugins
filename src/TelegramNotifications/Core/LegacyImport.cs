using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>Lee la configuración del plugin "Telegram Notifier" para no tener que rellenarlo todo otra vez.</summary>
public static class LegacyImport
{
    public const string FileName = "Jellyfin.Plugin.TelegramNotifier.xml";

    // casilla principal antigua -> grupo nuevo
    private static readonly (string Flag, string Group)[] GroupMap =
    {
        ("ItemAdded", "item.added"), ("ItemDeleted", "item.deleted"), ("PlaybackStart", "playback.start"),
        ("PlaybackProgress", "playback.progress"), ("PlaybackStop", "playback.stop"),
    };

    // casilla antigua -> clave nueva
    private static readonly (string Flag, string Key)[] EventMap =
    {
        ("ItemAddedMovies", "movie.added"), ("ItemAddedSeries", "series.added"), ("ItemAddedSeasons", "season.added"),
        ("ItemAddedEpisodes", "episode.added"), ("ItemAddedAlbums", "album.added"), ("ItemAddedSongs", "song.added"),
        ("ItemAddedBooks", "book.added"),
        ("ItemDeletedMovies", "movie.deleted"), ("ItemDeletedSeries", "series.deleted"), ("ItemDeletedSeasons", "season.deleted"),
        ("ItemDeletedEpisodes", "episode.deleted"), ("ItemDeletedAlbums", "album.deleted"), ("ItemDeletedSongs", "song.deleted"),
        ("ItemDeletedBooks", "book.deleted"),
        ("PlaybackStartMovies", "movie.play"), ("PlaybackStartEpisodes", "episode.play"),
        ("PlaybackProgressMovies", "movie.progress"), ("PlaybackProgressEpisodes", "episode.progress"),
        ("PlaybackStopMovies", "movie.stop"), ("PlaybackStopEpisodes", "episode.stop"),
        ("SubtitleDownloadFailure", "subtitle.failed"), ("AuthenticationFailure", "auth.failed"),
        ("AuthenticationSuccess", "auth.ok"), ("SessionStart", "session.started"),
        ("PendingRestart", "server.restart"), ("TaskCompleted", "task.completed"),
        ("PluginInstallationCancelled", "plugin.cancelled"), ("PluginInstallationFailed", "plugin.failed"),
        ("PluginInstalled", "plugin.installed"), ("PluginInstalling", "plugin.installing"),
        ("PluginUninstalled", "plugin.uninstalled"), ("PluginUpdated", "plugin.updated"),
        ("UserCreated", "user.created"), ("UserDeleted", "user.deleted"), ("UserLockedOut", "user.locked"),
        ("UserPasswordChanged", "user.password"), ("UserUpdated", "user.updated"), ("UserDataSaved", "userdata.saved"),
    };

    public static PluginConfiguration Parse(string xml)
    {
        var root = XDocument.Parse(xml).Root ?? throw new FormatException("XML vacío");
        var config = new PluginConfiguration
        {
            ServerUrl = Value(root, "ServerUrl"),
            ServerDisplayUrl = Value(root, "ServerDisplayUrl"),
            ProxyEnabled = On(root, "ProxyEnabled"),
            ProxyHost = Value(root, "ProxyHost"),
            ProxyUsername = Value(root, "ProxyUsername"),
            ProxyPassword = Value(root, "ProxyPassword"),
            Recipients = root.Descendants("UserConfiguration").Select(Read).ToArray(),
        };
        if (int.TryParse(Value(root, "ProxyPort"), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port > 0)
        {
            config.ProxyPort = port;
        }

        config.Upgrade();

        // lo que Telegram Notifier no ofrecía entra como en una instalación nueva
        config.Events = config.Events.Union(EventCatalog.Defaults().Except(EventMap.Select(m => m.Key))).ToArray();
        return config;
    }

    /// <summary>Añade lo que falte, sin pisar nada de lo ya configurado. Devuelve si se ha traído el bot.</summary>
    public static bool Merge(PluginConfiguration into, PluginConfiguration old)
    {
        var fresh = string.IsNullOrWhiteSpace(into.BotToken) && !string.IsNullOrWhiteSpace(old.BotToken);
        if (fresh)
        {
            into.Enabled = old.Enabled;
            into.BotToken = old.BotToken;
            into.ChatId = old.ChatId;
            into.ThreadId = old.ThreadId;
            into.Silent = old.Silent;
            into.PreferSeriesImage = old.PreferSeriesImage;
            into.Events = old.Events;
            into.Templates = old.Templates;
            into.ExcludedUserIds = into.ExcludedUserIds.Union(old.ExcludedUserIds).ToArray();
        }

        if (string.IsNullOrWhiteSpace(into.ServerUrl))
        {
            into.ServerUrl = old.ServerUrl;
        }

        if (string.IsNullOrWhiteSpace(into.ServerDisplayUrl))
        {
            into.ServerDisplayUrl = old.ServerDisplayUrl;
        }

        if (string.IsNullOrWhiteSpace(into.ProxyHost) && !string.IsNullOrWhiteSpace(old.ProxyHost))
        {
            into.ProxyEnabled = old.ProxyEnabled;
            into.ProxyHost = old.ProxyHost;
            into.ProxyPort = old.ProxyPort;
            into.ProxyUsername = old.ProxyUsername;
            into.ProxyPassword = old.ProxyPassword;
        }

        return fresh;
    }

    private static string Value(XElement parent, string name) => parent.Element(name)?.Value.Trim() ?? string.Empty;

    private static bool On(XElement parent, string name) =>
        string.Equals(Value(parent, name), "true", StringComparison.OrdinalIgnoreCase);

    private static Recipient Read(XElement user) => new()
    {
        Name = Value(user, "UserName"),
        UserId = Guid.TryParse(Value(user, "UserId"), out var id) ? id.ToString("N") : string.Empty,
        BotToken = Value(user, "BotToken"),
        ChatId = Value(user, "ChatId"),
        ThreadId = Value(user, "ThreadId"),
        Enabled = On(user, "EnableUser"),
        Silent = On(user, "SilentNotification"),
        SkipOwnActivity = On(user, "DoNotMentionOwnActivities"),
        PreferSeriesImage = On(user, "KeepSerieImage"),
        Groups = GroupMap.Where(m => On(user, m.Flag)).Select(m => m.Group).ToArray(),
        Events = EventMap.Where(m => On(user, m.Flag)).Select(m => m.Key).ToArray(),
        Templates = EventMap
            .Select(m => new TemplateOverride { Key = m.Key, Text = Renderer.EscapeTemplate(Value(user, m.Flag + "StringMessage")) })
            .Where(t => t.Text.Length > 0)
            .ToArray(),
    };
}
