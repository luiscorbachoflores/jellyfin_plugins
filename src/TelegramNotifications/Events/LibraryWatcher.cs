using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.TelegramNotifications.Core;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.TelegramNotifications.Events;

/// <summary>
/// Añadidos y borrados. Espera a que la biblioteca se calme, para que haya metadatos,
/// y junta los episodios de una misma temporada en un solo aviso.
/// </summary>
public class LibraryWatcher : BackgroundService
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(5);

    private readonly object _lock = new();
    private readonly Dictionary<Guid, DateTime> _added = new();
    private readonly List<(Notice Notice, string? Group)> _deleted = new();
    private DateTime _lastChange;

    private readonly ILibraryManager _library;
    private readonly Dispatcher _dispatcher;
    private readonly ILogger<LibraryWatcher> _logger;

    public LibraryWatcher(ILibraryManager library, Dispatcher dispatcher, ILogger<LibraryWatcher> logger)
    {
        _library = library;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        _library.ItemAdded += OnAdded;
        _library.ItemRemoved += OnRemoved;
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _library.ItemAdded -= OnAdded;
        _library.ItemRemoved -= OnRemoved;
        return base.StopAsync(cancellationToken);
    }

    private static bool Ignore(BaseItem item) =>
        ItemNotices.Kind(item) is null || item.IsVirtualItem || item.LocationType == LocationType.Virtual;

    private void OnAdded(object? sender, ItemChangeEventArgs e)
    {
        if (Ignore(e.Item))
        {
            return;
        }

        lock (_lock)
        {
            _added[e.Item.Id] = DateTime.UtcNow;
            _lastChange = DateTime.UtcNow;
        }
    }

    private void OnRemoved(object? sender, ItemChangeEventArgs e)
    {
        if (Ignore(e.Item))
        {
            return;
        }

        // ahora o nunca: después el elemento ya no existe
        var notice = ItemNotices.Create(ItemNotices.Kind(e.Item) + ".deleted", e.Item, string.Empty);
        notice.ImagePath = null;
        notice.SeriesImagePath = null;
        lock (_lock)
        {
            _added.Remove(e.Item.Id);
            _deleted.Add((notice, e.Item is Episode ep ? ep.SeriesName + "|" + ep.ParentIndexNumber : null));
            _lastChange = DateTime.UtcNow;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
            try
            {
                Flush();
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Error al preparar los avisos de la biblioteca");
            }
        }
    }

    private void Flush()
    {
        var config = Plugin.Instance?.Configuration;
        if (config is null)
        {
            return;
        }

        var delay = TimeSpan.FromSeconds(Math.Max(5, config.LibraryDelaySeconds));
        var ready = new List<BaseItem>();
        List<(Notice Notice, string? Group)> deleted;
        lock (_lock)
        {
            // en una importación larga no se espera a la calma más de MaxWait
            var oldest = _added.Count > 0 ? _added.Values.Min() : DateTime.UtcNow;
            if (DateTime.UtcNow - _lastChange < delay && DateTime.UtcNow - oldest < MaxWait)
            {
                return;
            }

            foreach (var (id, since) in _added.ToList())
            {
                var item = _library.GetItemById(id);
                var waited = DateTime.UtcNow - since;
                // sin metadatos todavía, o Jellyfin aún no lo devuelve: se espera en vez de perder el aviso
                if (waited < MaxWait && (item is null || !HasMetadata(item)))
                {
                    continue;
                }

                _added.Remove(id);
                if (item is null)
                {
                    _logger.LogWarning("Se ha añadido {Id}, pero Jellyfin no lo devuelve: no se avisa", id);
                }
                else
                {
                    ready.Add(item);
                }
            }

            deleted = _deleted.ToList();
            _deleted.Clear();
        }

        Publish(ready.Select(i => (ItemNotices.Create(ItemNotices.Kind(i) + ".added", i, config.LinkUrl()),
            i is Episode ep ? ep.SeriesName + "|" + ep.ParentIndexNumber : null)));
        Publish(deleted);
    }

    private static bool HasMetadata(BaseItem item) =>
        item is not (MediaBrowser.Controller.Entities.Movies.Movie or Series)
        || !string.IsNullOrWhiteSpace(item.Overview) || item.ProviderIds.Count > 0;

    private void Publish(IEnumerable<(Notice Notice, string? Group)> notices)
    {
        foreach (var group in notices.GroupBy(n => n.Group is null ? Guid.NewGuid().ToString() : n.Notice.Key + n.Group))
        {
            var first = group.First().Notice;
            if (group.Count() > 1)
            {
                string? Range(string field)
                {
                    var values = group.Select(n => n.Notice.Fields.GetValueOrDefault(field)).Where(v => v is not null).Order().ToList();
                    return values.Count > 0 ? $"{values[0]}–{values[^1]}" : null;
                }

                var (codes, numbers) = (Range("code"), Range("episode"));
                first.With("code", codes)
                    .With("episode", numbers)
                    .With("name", $"{group.Count()} episodes")
                    .With("overview", null)
                    .With("link", null);
                first.ImagePath = first.SeriesImagePath ?? first.ImagePath;
            }

            _dispatcher.Publish(first);
        }
    }
}
