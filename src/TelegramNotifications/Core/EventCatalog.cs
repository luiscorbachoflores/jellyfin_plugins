using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

public sealed record EventGroup(string Key, string Label);

/// <summary>Group es la clave de su casilla principal, o null si el aviso va suelto. Template es el texto por defecto.
/// ActivityType es el tipo del registro de actividad que lo provoca, para los avisos de otros plugins.</summary>
public sealed record EventType(string Key, string? Group, string Label, string Template, string? ActivityType = null);

/// <summary>Todos los avisos posibles. Para añadir uno: una línea aquí y publicar un Notice con su clave.</summary>
public static class EventCatalog
{
    /// <summary>Va en la sección de extras de la página, no en la lista de avisos.</summary>
    public const string Activity = "activity";

    private const string Added = "item.added";
    private const string Deleted = "item.deleted";
    private const string Start = "playback.start";
    private const string Progress = "playback.progress";
    private const string Stop = "playback.stop";
    private const string Plugins = "plugin.activity";

    public static readonly IReadOnlyList<EventGroup> Groups = new[]
    {
        new EventGroup(Added, "Item Added"),
        new EventGroup(Deleted, "Item Deleted"),
        new EventGroup(Start, "Playback Start"),
        new EventGroup(Progress, "Playback Progress"),
        new EventGroup(Stop, "Playback Stop"),
        new EventGroup(Plugins, "Plugin Activity"),
    };

    public static readonly IReadOnlyList<EventType> All = new[]
    {
        new EventType("movie.added", Added, "Movies", "🎬 <b>New movie</b>\n{name} ({year})\n{genres}\n\n{overview}\n{link}"),
        new EventType("series.added", Added, "Series", "📺 <b>New series</b>\n{name} ({year})\n{genres}\n\n{overview}\n{link}"),
        new EventType("season.added", Added, "Seasons", "📺 <b>New season</b>\n{series} · {name}\n{link}"),
        new EventType("episode.added", Added, "Episodes", "📺 <b>{series}</b> {code}\n{name}\n\n{overview}\n{link}"),
        new EventType("album.added", Added, "Albums", "🎵 <b>New album</b>\n{artist} · {name} ({year})\n{link}"),
        new EventType("song.added", Added, "Songs", "🎵 <b>New song</b>\n{artist} · {name}\n{link}"),
        new EventType("book.added", Added, "Books", "📚 <b>New book</b>\n{name} ({year})\n{link}"),

        new EventType("movie.deleted", Deleted, "Movies", "🗑 <b>Movie removed</b>\n{name} ({year})"),
        new EventType("series.deleted", Deleted, "Series", "🗑 <b>Series removed</b>\n{name} ({year})"),
        new EventType("season.deleted", Deleted, "Seasons", "🗑 <b>Season removed</b>\n{series} · {name}"),
        new EventType("episode.deleted", Deleted, "Episodes", "🗑 <b>Episode removed</b>\n{series} {code} {name}"),
        new EventType("album.deleted", Deleted, "Albums", "🗑 <b>Album removed</b>\n{artist} · {name}"),
        new EventType("song.deleted", Deleted, "Songs", "🗑 <b>Song removed</b>\n{artist} · {name}"),
        new EventType("book.deleted", Deleted, "Books", "🗑 <b>Book removed</b>\n{name}"),

        new EventType("movie.play", Start, "Movies", "▶️ <b>{user}</b> started watching\n{name} ({year})\n{device}"),
        new EventType("episode.play", Start, "Episodes", "▶️ <b>{user}</b> started watching\n{series} {code} {name}\n{device}"),
        new EventType("movie.progress", Progress, "Movies", "⏯ <b>{user}</b> is watching\n{name} ({year})\n{progress}"),
        new EventType("episode.progress", Progress, "Episodes", "⏯ <b>{user}</b> is watching\n{series} {code} {name}\n{progress}"),
        new EventType("movie.stop", Stop, "Movies", "⏹ <b>{user}</b> stopped watching\n{name} ({year})\n{progress}"),
        new EventType("episode.stop", Stop, "Episodes", "⏹ <b>{user}</b> stopped watching\n{series} {code} {name}\n{progress}"),

        // Otros plugins. No se les conoce: solo se lee su entrada en el registro de actividad, así que pueden faltar.
        new EventType("jellyask.request", Plugins, "JellyAsk: title requested", "🙋 <b>{user}</b> is asking for\n{text}", "JellyAskRequest"),
        new EventType("watchlist.added", Plugins, "Watchlist: title added", "🔖 <b>{user}</b> added to their watchlist\n{name} ({year})\n{link}", "WatchlistAdded"),
        new EventType("watchlist.removed", Plugins, "Watchlist: title removed", "🔖 <b>{user}</b> removed from their watchlist\n{name} ({year})", "WatchlistRemoved"),
        new EventType("blog.post", Plugins, "Blog: post published", "✍️ <b>{user}</b> published on the blog\n{text}", "BlogPostPublished"),
        new EventType("blog.comment", Plugins, "Blog: new comment", "💬 <b>{user}</b> commented on “{detail}”\n{text}", "BlogCommentAdded"),
        new EventType("review.added", Plugins, "Reviews: new review", "⭐ <b>{user}</b> reviewed\n{series} {code} {name}\n{detail}\n\n{text}", "ReviewAdded"),

        new EventType("auth.failed", null, "Authentication Failure", "🚫 <b>Failed login</b> as {user}\n{device} · {client}\n{ip}"),
        new EventType("auth.ok", null, "Authentication Success", "🔓 <b>{user}</b> logged in\n{device} · {client}\n{ip}"),
        new EventType("server.restart", null, "Pending Restart", "♻️ The server needs a restart"),
        new EventType("plugin.cancelled", null, "Plugin Installation Cancelled", "📦 Installation cancelled: {name} {version}"),
        new EventType("plugin.failed", null, "Plugin Installation Failed", "⚠️ Could not install {name} {version}\n{detail}"),
        new EventType("plugin.installed", null, "Plugin Installed", "📦 Installed {name} {version}"),
        new EventType("plugin.installing", null, "Plugin Installing", "📦 Installing {name} {version}"),
        new EventType("plugin.uninstalled", null, "Plugin Uninstalled", "📦 Uninstalled {name} {version}"),
        new EventType("plugin.updated", null, "Plugin Updated", "📦 Updated {name} {version}"),
        new EventType("server.started", null, "Server Started", "🟢 Jellyfin {version} is up and running"),
        new EventType("session.started", null, "Session Start", "🔌 <b>{user}</b> opened a session\n{device} · {client}\n{ip}"),
        new EventType("subtitle.failed", null, "Subtitle Download Failure", "⚠️ Subtitles could not be downloaded\n{name}\n{detail}"),
        new EventType("task.completed", null, "Task Completed", "✅ Task finished: <b>{name}</b>\n{detail}"),
        new EventType("user.created", null, "User Created", "👤 User created: <b>{user}</b>"),
        new EventType("userdata.saved", null, "User Data Saved", "⭐ <b>{user}</b> {action}\n{series} {code} {name}"),
        new EventType("user.deleted", null, "User Deleted", "👤 User deleted: <b>{user}</b>"),
        new EventType("user.locked", null, "User Locked Out", "🔒 User locked out: <b>{user}</b>"),
        new EventType("user.password", null, "User Password Changed", "🔑 <b>{user}</b> has a new password"),
        new EventType("user.updated", null, "User Updated", "👤 User updated: <b>{user}</b>"),

        new EventType(Activity, null, "Activity log entries", "📝 {name}\n{overview}"),
    };

    public static EventType? FromActivity(string type) =>
        All.FirstOrDefault(e => string.Equals(e.ActivityType, type, StringComparison.OrdinalIgnoreCase));

    public static EventType? Find(string key) => All.FirstOrDefault(e => e.Key == key);
}
