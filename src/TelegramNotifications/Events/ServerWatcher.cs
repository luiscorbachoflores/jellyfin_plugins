using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.TelegramNotifications.Core;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using MediaBrowser.Controller.Subtitles;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.TelegramNotifications.Events;

/// <summary>
/// Lo que Jellyfin no publica como IEventConsumer (comprobado en 12.2):
/// tareas terminadas, fallos de subtítulos y reinicio pendiente. También el progreso de reproducción.
/// </summary>
public class ServerWatcher : IHostedService
{
    private readonly ITaskManager _tasks;
    private readonly ISubtitleManager _subtitles;
    private readonly IServerApplicationHost _host;
    private readonly ISessionManager _sessions;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly Dispatcher _dispatcher;
    private readonly ProgressGate _progress = new();

    public ServerWatcher(
        ITaskManager tasks,
        ISubtitleManager subtitles,
        IServerApplicationHost host,
        ISessionManager sessions,
        IHostApplicationLifetime lifetime,
        Dispatcher dispatcher)
    {
        _sessions = sessions;
        _lifetime = lifetime;
        _tasks = tasks;
        _subtitles = subtitles;
        _host = host;
        _dispatcher = dispatcher;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _sessions.PlaybackProgress += OnProgress;
        _tasks.TaskCompleted += OnTask;
        _subtitles.SubtitleDownloadFailure += OnSubtitleFailure;
        _host.HasPendingRestartChanged += OnPendingRestart;
        _lifetime.ApplicationStarted.Register(OnStarted);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _sessions.PlaybackProgress -= OnProgress;
        _tasks.TaskCompleted -= OnTask;
        _subtitles.SubtitleDownloadFailure -= OnSubtitleFailure;
        _host.HasPendingRestartChanged -= OnPendingRestart;
        return Task.CompletedTask;
    }

    private void OnStarted() =>
        _dispatcher.Publish(new Notice("server.started") { Attempts = 10 }.With("version", _host.ApplicationVersionString));

    private void OnTask(object? sender, TaskCompletionEventArgs e)
    {
        var result = e.Result;
        var minutes = (result.EndTimeUtc - result.StartTimeUtc).TotalMinutes;
        var detail = result.Status == TaskCompletionStatus.Completed
            ? string.Create(CultureInfo.InvariantCulture, $"Duration: {minutes:0.#} min")
            : $"Status: {result.Status} {result.ErrorMessage}";
        _dispatcher.Publish(new Notice("task.completed")
            .With("name", e.Task.Name)
            .With("description", e.Task.Description)
            .With("category", e.Task.Category)
            .With("progress", result.Status == TaskCompletionStatus.Completed ? "100" : null)
            .With("detail", detail));
    }

    private void OnProgress(object? sender, PlaybackProgressEventArgs e)
    {
        var config = Plugin.Instance?.Configuration;
        if (config is null || e.IsPaused || e.Item is null)
        {
            return;
        }

        var playback = $"{e.Session?.Id}|{e.Item.Id}";
        if (_progress.Pass(playback, TimeSpan.FromMinutes(config.ProgressMinutes), DateTime.UtcNow)
            && ItemNotices.Playback("progress", e) is { } notice)
        {
            _dispatcher.Publish(notice);
        }
    }

    private void OnSubtitleFailure(object? sender, SubtitleDownloadFailureEventArgs e) =>
        _dispatcher.Publish(new Notice("subtitle.failed")
            .With("name", e.Item.Name)
            .With("detail", Renderer.Shorten(e.Exception?.Message, 300)));

    private void OnPendingRestart(object? sender, EventArgs e)
    {
        if (_host.HasPendingRestart)
        {
            _dispatcher.Publish(new Notice("server.restart"));
        }
    }
}
