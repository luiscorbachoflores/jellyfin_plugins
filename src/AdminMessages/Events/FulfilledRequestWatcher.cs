using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Events;
using Jellyfin.Plugin.AdminMessages.Db;
using MediaBrowser.Model.Activity;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.AdminMessages.Events;

/// <summary>
/// Cuando otro plugin anota en el registro de actividad que una petición se ha cumplido (JellyAsk,
/// docs/ACTIVIDAD.md), deja un mensaje a quien la pidió.
/// </summary>
public class FulfilledRequestWatcher : IHostedService
{
    private readonly IActivityManager _activity;
    private readonly AdminMessagesRepository _repository;
    private readonly ILogger<FulfilledRequestWatcher> _logger;

    public FulfilledRequestWatcher(IActivityManager activity, AdminMessagesRepository repository, ILogger<FulfilledRequestWatcher> logger)
    {
        _activity = activity;
        _repository = repository;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _activity.EntryCreated += OnEntry;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _activity.EntryCreated -= OnEntry;
        return Task.CompletedTask;
    }

    private void OnEntry(object? sender, GenericEventArgs<ActivityLogEntry> e)
    {
        var entry = e.Argument;
        if (entry.Type != "JellyAskFulfilled" || entry.UserId == Guid.Empty || !Guid.TryParse(entry.ItemId, out var itemId))
        {
            return;
        }

        _ = DeliverAsync(entry.UserId, itemId, entry.Overview);
    }

    // La solicitud ya consta como resuelta: un fallo pasajero de SQLite no puede dejar a la persona sin aviso.
    private async Task DeliverAsync(Guid userId, Guid itemId, string? title)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                _repository.Add(
                    string.Empty,
                    "Ya está disponible",
                    $"«{title}», que pediste, ya está en la biblioteca.",
                    "#/details?id=" + itemId.ToString("N"),
                    new[] { userId.ToString("N") });
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdminMessages: no se pudo crear el aviso de una petición cumplida (intento {Attempt} de 3).", attempt);
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt)).ConfigureAwait(false);
            }
        }
    }
}
