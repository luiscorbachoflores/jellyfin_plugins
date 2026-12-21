using System;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Data.Events;
using Jellyfin.Data.Events.Users;
using Jellyfin.Plugin.TelegramNotifications.Core;
using MediaBrowser.Common.Updates;
using MediaBrowser.Controller.Authentication;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Events.Authentication;
using MediaBrowser.Controller.Events.Session;
using MediaBrowser.Controller.Events.Updates;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Model.Updates;

namespace Jellyfin.Plugin.TelegramNotifications.Events;

/// <summary>Eventos del servidor: cada uno rellena un Notice y lo publica.</summary>
public class ServerConsumers :
    IEventConsumer<PlaybackStartEventArgs>,
    IEventConsumer<PlaybackStopEventArgs>,
    IEventConsumer<SessionStartedEventArgs>,
    IEventConsumer<AuthenticationResultEventArgs>,
    IEventConsumer<AuthenticationRequestEventArgs>,
    IEventConsumer<UserCreatedEventArgs>,
    IEventConsumer<UserUpdatedEventArgs>,
    IEventConsumer<UserDeletedEventArgs>,
    IEventConsumer<UserPasswordChangedEventArgs>,
    IEventConsumer<UserLockedOutEventArgs>,
    IEventConsumer<PluginInstallingEventArgs>,
    IEventConsumer<PluginInstalledEventArgs>,
    IEventConsumer<PluginUpdatedEventArgs>,
    IEventConsumer<PluginUninstalledEventArgs>,
    IEventConsumer<PluginInstallationCancelledEventArgs>,
    IEventConsumer<InstallationFailedEventArgs>
{
    private readonly Dispatcher _dispatcher;
    private readonly ILibraryManager _library;

    public ServerConsumers(Dispatcher dispatcher, ILibraryManager library)
    {
        _library = library;
        _dispatcher = dispatcher;
    }

    public Task OnEvent(PlaybackStartEventArgs eventArgs) => Playback("play", eventArgs);

    public Task OnEvent(PlaybackStopEventArgs eventArgs) => Playback("stop", eventArgs);

    public Task OnEvent(SessionStartedEventArgs eventArgs)
    {
        var s = eventArgs.Argument;
        return Send(Session("session.started", s.UserName, s.DeviceName, s.Client, s.RemoteEndPoint), s.UserId);
    }

    public Task OnEvent(AuthenticationResultEventArgs eventArgs)
    {
        var s = eventArgs.SessionInfo;
        return Send(Session("auth.ok", eventArgs.User.Name, s?.DeviceName, s?.Client, s?.RemoteEndPoint), eventArgs.User.Id);
    }

    public Task OnEvent(AuthenticationRequestEventArgs eventArgs) =>
        Send(Session("auth.failed", eventArgs.Username, eventArgs.DeviceName, eventArgs.App, eventArgs.RemoteEndPoint), Guid.Empty);

    public Task OnEvent(UserCreatedEventArgs eventArgs) => User("user.created", eventArgs.Argument);

    public Task OnEvent(UserUpdatedEventArgs eventArgs) => User("user.updated", eventArgs.Argument);

    public Task OnEvent(UserDeletedEventArgs eventArgs) => User("user.deleted", eventArgs.Argument);

    public Task OnEvent(UserPasswordChangedEventArgs eventArgs) => User("user.password", eventArgs.Argument);

    public Task OnEvent(UserLockedOutEventArgs eventArgs) => User("user.locked", eventArgs.Argument);

    public Task OnEvent(PluginInstallingEventArgs eventArgs) => Package("plugin.installing", eventArgs.Argument);

    public Task OnEvent(PluginInstalledEventArgs eventArgs) => Package("plugin.installed", eventArgs.Argument);

    public Task OnEvent(PluginUpdatedEventArgs eventArgs) => Package("plugin.updated", eventArgs.Argument);

    public Task OnEvent(PluginInstallationCancelledEventArgs eventArgs) => Package("plugin.cancelled", eventArgs.Argument);

    public Task OnEvent(PluginUninstalledEventArgs eventArgs)
    {
        var plugin = eventArgs.Argument;
        return Send(new Notice("plugin.uninstalled").With("name", plugin.Name).With("version", plugin.Version.ToString()), Guid.Empty);
    }

    public Task OnEvent(InstallationFailedEventArgs eventArgs)
    {
        var info = eventArgs.InstallationInfo;
        return Send(
            new Notice("plugin.failed")
                .With("name", info.Name)
                .With("version", info.Version?.ToString())
                .With("detail", Renderer.Shorten(eventArgs.Exception?.Message, 300)),
            Guid.Empty);
    }

    private Task Playback(string action, PlaybackProgressEventArgs args)
    {
        if (ItemNotices.Playback(action, args) is { } notice)
        {
            if (args.Item is LiveTvChannel channel)
            {
                notice.With("program", OnAir(channel));
            }

            _dispatcher.Publish(notice);
        }

        return Task.CompletedTask;
    }

    /// <summary>Lo que emite ahora el canal según la guía; null si no hay guía.</summary>
    private string? OnAir(LiveTvChannel channel)
    {
        var now = DateTime.UtcNow;
        return _library.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = new[] { BaseItemKind.LiveTvProgram },
            ChannelIds = new[] { channel.Id },
            MaxStartDate = now,
            MinEndDate = now,
            Limit = 1,
        }).FirstOrDefault()?.Name;
    }

    private static Notice Session(string key, string? user, string? device, string? client, string? ip) =>
        new Notice(key).With("user", user).With("device", device).With("client", client).With("ip", ip);

    private Task User(string key, Jellyfin.Database.Implementations.Entities.User user) =>
        Send(new Notice(key).With("user", user.Username), user.Id);

    private Task Package(string key, InstallationInfo info) =>
        Send(
            new Notice(key)
                .With("name", info.Name)
                .With("version", info.Version?.ToString())
                .With("changelog", Renderer.Shorten(info.Changelog, 800)),
            Guid.Empty);

    private Task Send(Notice notice, Guid actor)
    {
        notice.ActorUserId = actor;
        _dispatcher.Publish(notice);
        return Task.CompletedTask;
    }
}
