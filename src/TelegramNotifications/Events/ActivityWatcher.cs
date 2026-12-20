using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Events;
using Jellyfin.Plugin.TelegramNotifications.Core;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Activity;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.TelegramNotifications.Events;

/// <summary>Registro de actividad (por aquí avisan otros plugins) y marcas de visto, favorito y nota.</summary>
public class ActivityWatcher : IHostedService
{
    private readonly IActivityManager _activity;
    private readonly IUserDataManager _userData;
    private readonly IUserManager _users;
    private readonly ILibraryManager _library;
    private readonly Dispatcher _dispatcher;

    public ActivityWatcher(IActivityManager activity, IUserDataManager userData, IUserManager users, ILibraryManager library, Dispatcher dispatcher)
    {
        _activity = activity;
        _userData = userData;
        _users = users;
        _library = library;
        _dispatcher = dispatcher;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _activity.EntryCreated += OnEntry;
        _userData.UserDataSaved += OnUserData;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _activity.EntryCreated -= OnEntry;
        _userData.UserDataSaved -= OnUserData;
        return Task.CompletedTask;
    }

    public static bool TypeMatches(string filter, string type) =>
        filter.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(f => f.EndsWith('*')
                ? type.StartsWith(f[..^1], StringComparison.OrdinalIgnoreCase)
                : type.Equals(f, StringComparison.OrdinalIgnoreCase));

    private void OnEntry(object? sender, GenericEventArgs<ActivityLogEntry> e)
    {
        var entry = e.Argument;
        if (EventCatalog.FromActivity(entry.Type) is { } known)
        {
            _dispatcher.Publish(FromPlugin(known.Key, entry));
        }

        var filter = Plugin.Instance?.Configuration.ActivityTypes;
        if (string.IsNullOrWhiteSpace(filter) || !TypeMatches(filter, entry.Type))
        {
            return;
        }

        var notice = new Notice(EventCatalog.Activity)
            .With("name", entry.Name)
            .With("overview", Renderer.Shorten(entry.ShortOverview ?? entry.Overview, 800))
            .With("type", entry.Type);
        notice.ActorUserId = entry.UserId;
        _dispatcher.Publish(notice);
    }

    /// <summary>
    /// Contrato con los demás plugins (docs/ACTIVIDAD.md): UserId, ItemId, ShortOverview (detalle) y Overview (texto),
    /// todos opcionales.
    /// </summary>
    private Notice FromPlugin(string key, ActivityLogEntry entry)
    {
        var item = Guid.TryParse(entry.ItemId, out var id) && id != Guid.Empty ? _library.GetItemById(id) : null;
        var notice = item is null
            ? new Notice(key).With("name", entry.Name)
            : ItemNotices.Create(key, item, Plugin.Instance?.Configuration.LinkUrl() ?? string.Empty);
        notice.With("user", entry.UserId == Guid.Empty ? "Someone" : _users.GetUserById(entry.UserId)?.Username ?? "Someone")
            .With("detail", entry.ShortOverview)
            .With("text", Renderer.Shorten(entry.Overview, 800));
        notice.ActorUserId = entry.UserId;
        return notice;
    }

    private void OnUserData(object? sender, UserDataSaveEventArgs e)
    {
        // el progreso se guarda continuamente: solo interesan las acciones del usuario
        var action = e.SaveReason switch
        {
            UserDataSaveReason.TogglePlayed => e.UserData.Played ? "marked as watched" : "marked as unwatched",
            UserDataSaveReason.UpdateUserRating => e.UserData.IsFavorite ? "marked as favorite" : "changed the rating of",
            _ => null,
        };
        var kind = ItemNotices.Kind(e.Item);
        var user = _users.GetUserById(e.UserId);
        if (action is null || kind is null || user is null)
        {
            return;
        }

        var notice = ItemNotices.Create("userdata.saved", e.Item, string.Empty)
            .With("user", user.Username)
            .With("action", action);
        notice.ImagePath = null;
        notice.SeriesImagePath = null;
        notice.ActorUserId = e.UserId;
        _dispatcher.Publish(notice);
    }
}
