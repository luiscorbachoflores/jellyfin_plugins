using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>Template es el texto por defecto.</summary>
public sealed record EventType(string Key, string Section, string Label, string Template)
{
    /// <summary>Columna, en las secciones que se muestran como tabla.</summary>
    public string? Column { get; init; }

    /// <summary>Lo hace un usuario: respeta la carta blanca y las listas propias.</summary>
    public bool Personal { get; init; }

    /// <summary>Tipo del registro de actividad que lo provoca, para los avisos de otros plugins.</summary>
    public string? ActivityType { get; init; }
}

/// <summary>Todos los avisos posibles. Para añadir uno: una línea aquí y publicar un Notice con su clave.</summary>
public static class EventCatalog
{
    public const string Activity = "activity";

    private const string Library = "Library";
    private const string Playback = "Playback";
    private const string Access = "Access";
    private const string Plugins = "Other plugins";
    private const string Accounts = "Accounts";
    private const string Server = "Server";
    private const string Updates = "Plugin updates";

    private static readonly string[] Noisy = { "movie.progress", "episode.progress", "task.completed", Activity };

    public static readonly IReadOnlyList<EventType> All = new[]
    {
        new EventType("movie.added", Library, "Movies", "🎬 <b>New movie</b>\n{name} ({year})\n{genres}\n\n{overview}\n{link}") { Column = "Added" },
        new EventType("series.added", Library, "Series", "📺 <b>New series</b>\n{name} ({year})\n{genres}\n\n{overview}\n{link}") { Column = "Added" },
        new EventType("season.added", Library, "Seasons", "📺 <b>New season</b>\n{series} · {name}\n{link}") { Column = "Added" },
        new EventType("episode.added", Library, "Episodes", "📺 <b>{series}</b> {code}\n{name}\n\n{overview}\n{link}") { Column = "Added" },
        new EventType("album.added", Library, "Albums", "🎵 <b>New album</b>\n{artist} · {name} ({year})\n{link}") { Column = "Added" },
        new EventType("song.added", Library, "Songs", "🎵 <b>New song</b>\n{artist} · {name}\n{link}") { Column = "Added" },
        new EventType("book.added", Library, "Books", "📚 <b>New book</b>\n{name} ({year})\n{link}") { Column = "Added" },

        new EventType("movie.deleted", Library, "Movies", "🗑 <b>Movie removed</b>\n{name} ({year})") { Column = "Removed" },
        new EventType("series.deleted", Library, "Series", "🗑 <b>Series removed</b>\n{name} ({year})") { Column = "Removed" },
        new EventType("season.deleted", Library, "Seasons", "🗑 <b>Season removed</b>\n{series} · {name}") { Column = "Removed" },
        new EventType("episode.deleted", Library, "Episodes", "🗑 <b>Episode removed</b>\n{series} {code} {name}") { Column = "Removed" },
        new EventType("album.deleted", Library, "Albums", "🗑 <b>Album removed</b>\n{artist} · {name}") { Column = "Removed" },
        new EventType("song.deleted", Library, "Songs", "🗑 <b>Song removed</b>\n{artist} · {name}") { Column = "Removed" },
        new EventType("book.deleted", Library, "Books", "🗑 <b>Book removed</b>\n{name}") { Column = "Removed" },

        new EventType("movie.play", Playback, "Movies", "▶️ <b>{user}</b> started watching\n{name} ({year})\n{device}") { Column = "Start", Personal = true },
        new EventType("episode.play", Playback, "Episodes", "▶️ <b>{user}</b> started watching\n{series} {code} {name}\n{device}") { Column = "Start", Personal = true },
        new EventType("movie.progress", Playback, "Movies", "⏯ <b>{user}</b> is watching\n{name} ({year})\n{progress}") { Column = "Progress", Personal = true },
        new EventType("episode.progress", Playback, "Episodes", "⏯ <b>{user}</b> is watching\n{series} {code} {name}\n{progress}") { Column = "Progress", Personal = true },
        new EventType("movie.stop", Playback, "Movies", "⏹ <b>{user}</b> stopped watching\n{name} ({year})\n{progress}") { Column = "Stop", Personal = true },
        new EventType("episode.stop", Playback, "Episodes", "⏹ <b>{user}</b> stopped watching\n{series} {code} {name}\n{progress}") { Column = "Stop", Personal = true },

        new EventType("channel.play", Playback, "Live TV", "📡 <b>{user}</b> is watching live TV\n{name}\n{program}\n{device}") { Column = "Start", Personal = true },
        new EventType("channel.stop", Playback, "Live TV", "📡 <b>{user}</b> stopped watching live TV\n{name}") { Column = "Stop", Personal = true },

        // Otros plugins. No se les conoce: solo se lee su entrada en el registro de actividad, así que pueden faltar.
        new EventType("jellyask.request", Plugins, "JellyAsk: title requested", "🙋 <b>{user}</b> is asking for\n{text}") { Personal = true, ActivityType = "JellyAskRequest" },
        new EventType("watchlist.added", Plugins, "Watchlist: title added", "🔖 <b>{user}</b> added to their watchlist\n{name} ({year})\n{link}") { Personal = true, ActivityType = "WatchlistAdded" },
        new EventType("watchlist.removed", Plugins, "Watchlist: title removed", "🔖 <b>{user}</b> removed from their watchlist\n{name} ({year})") { Personal = true, ActivityType = "WatchlistRemoved" },
        new EventType("blog.post", Plugins, "Blog: post published", "✍️ <b>{user}</b> published on the blog\n{text}") { Personal = true, ActivityType = "BlogPostPublished" },
        new EventType("blog.comment", Plugins, "Blog: new comment", "💬 <b>{user}</b> commented on “{detail}”\n{text}") { Personal = true, ActivityType = "BlogCommentAdded" },
        new EventType("review.added", Plugins, "Reviews: new review", "⭐ <b>{user}</b> reviewed\n{series} {code} {name}\n{detail}\n\n{text}") { Personal = true, ActivityType = "ReviewAdded" },
        new EventType("wrapped.opened", Plugins, "Wrapped: someone opened their recap", "🍿 <b>{user}</b> is watching their recap\n{detail}") { Personal = true, ActivityType = "WrappedOpened" },

        // Los de seguridad (acceso fallido, bloqueo, alta y baja) no son Personal: avisan también de quien tiene carta blanca.
        new EventType("auth.ok", Access, "Login", "🔓 <b>{user}</b> logged in\n{device} · {client}\n{ip}") { Personal = true },
        new EventType("session.started", Access, "New session", "🔌 <b>{user}</b> opened a session\n{device} · {client}\n{ip}") { Personal = true },
        new EventType("auth.failed", Access, "Failed login", "🚫 <b>Failed login</b> as {user}\n{device} · {client}\n{ip}"),

        new EventType("userdata.saved", Accounts, "Seen, favorite or rating", "⭐ <b>{user}</b> {action}\n{series} {code} {name}") { Personal = true },
        new EventType("user.updated", Accounts, "User changed", "👤 User updated: <b>{user}</b>") { Personal = true },
        new EventType("user.password", Accounts, "New password", "🔑 <b>{user}</b> has a new password") { Personal = true },
        new EventType("user.created", Accounts, "User created", "👤 User created: <b>{user}</b>"),
        new EventType("user.deleted", Accounts, "User deleted", "👤 User deleted: <b>{user}</b>"),
        new EventType("user.locked", Accounts, "User locked out", "🔒 User locked out: <b>{user}</b>"),

        new EventType("server.started", Server, "Jellyfin has started", "🟢 Jellyfin {version} is up and running"),
        new EventType("server.restart", Server, "Restart needed", "♻️ The server needs a restart"),
        new EventType("task.completed", Server, "Scheduled task finished", "✅ Task finished: <b>{name}</b>\n{detail}"),
        new EventType("subtitle.failed", Server, "Subtitle download failed", "⚠️ Subtitles could not be downloaded\n{name}\n{detail}"),
        new EventType(Activity, Server, "Activity log entries (choose types in More options)", "📝 {name}\n{overview}"),

        new EventType("plugin.installing", Updates, "Installing", "📦 Installing {name} {version}"),
        new EventType("plugin.installed", Updates, "Installed", "📦 Installed {name} {version}"),
        new EventType("plugin.updated", Updates, "Updated", "📦 Updated {name} {version}"),
        new EventType("plugin.uninstalled", Updates, "Uninstalled", "📦 Uninstalled {name} {version}"),
        new EventType("plugin.cancelled", Updates, "Installation cancelled", "📦 Installation cancelled: {name} {version}"),
        new EventType("plugin.failed", Updates, "Installation failed", "⚠️ Could not install {name} {version}\n{detail}"),
    };

    /// <summary>En una instalación nueva, todo menos lo que se repite sin parar.</summary>
    public static string[] Defaults() => All.Select(e => e.Key).Except(Noisy).ToArray();

    public static EventType? FromActivity(string type) =>
        All.FirstOrDefault(e => string.Equals(e.ActivityType, type, StringComparison.OrdinalIgnoreCase));

    public static EventType? Find(string key) => All.FirstOrDefault(e => e.Key == key);

    /// <summary>Casilla principal que tenía en la 1.x, o null si iba suelto.</summary>
    public static string? OldGroup(string key) => Find(key) switch
    {
        { Section: Library, Column: "Added" } => "item.added",
        { Section: Library } => "item.deleted",
        { Section: Playback, Column: { } column } => "playback." + column.ToLowerInvariant(),
        { Section: Plugins } => "plugin.activity",
        _ => null,
    };
}
