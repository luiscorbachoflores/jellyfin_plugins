using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>Cola de avisos: decide cuáles interesan y los envía sin bloquear a Jellyfin.</summary>
public class Dispatcher : BackgroundService
{
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromSeconds(20);

    private readonly Channel<Notice> _queue = Channel.CreateBounded<Notice>(
        new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });

    private readonly Dictionary<string, DateTime> _recent = new();
    private readonly TelegramClient _telegram;
    private readonly ILogger<Dispatcher> _logger;

    public Dispatcher(TelegramClient telegram, ILogger<Dispatcher> logger)
    {
        _telegram = telegram;
        _logger = logger;
    }

    public void Publish(Notice notice) => _queue.Writer.TryWrite(notice);

    /// <summary>La lista general, salvo que quien lo hace tenga carta blanca o su propia lista.</summary>
    public static bool Wanted(PluginConfiguration config, Notice notice)
    {
        var personal = EventCatalog.Find(notice.Key)?.Personal == true;
        if (notice.ActorUserId != Guid.Empty && (personal || notice.Key == EventCatalog.Activity))
        {
            bool Is(string id) => Guid.TryParse(id, out var user) && user == notice.ActorUserId;
            if (config.ExcludedUserIds.Any(Is))
            {
                return false;
            }

            if (personal && config.UserRules.FirstOrDefault(r => Is(r.UserId)) is { } rule)
            {
                return rule.Events.Contains(notice.Key);
            }
        }

        return config.Events.Contains(notice.Key);
    }

    public static string Text(PluginConfiguration config, Notice notice)
    {
        var template = config.Templates.FirstOrDefault(t => t.Key == notice.Key && !string.IsNullOrWhiteSpace(t.Text))?.Text
            ?? EventCatalog.Find(notice.Key)?.Template
            ?? "{name}";
        return Renderer.Render(template, notice.Fields);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var notice in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                var config = Plugin.Instance?.Configuration;
                if (config is null || !config.Enabled || !Wanted(config, notice))
                {
                    continue;
                }

                var text = Text(config, notice);
                if (!IsDuplicate(text))
                {
                    var image = config.PreferSeriesImage ? notice.SeriesImagePath ?? notice.ImagePath : notice.ImagePath;
                    await _telegram.SendAsync(config, text, image, stoppingToken, notice.Attempts).ConfigureAwait(false);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogError("No se pudo enviar el aviso {Key}: {Error}", notice.Key, e.GetType().Name);
            }
        }
    }

    private bool IsDuplicate(string id)
    {
        var now = DateTime.UtcNow;
        foreach (var old in _recent.Where(p => now - p.Value > DuplicateWindow).Select(p => p.Key).ToList())
        {
            _recent.Remove(old);
        }

        return !_recent.TryAdd(id, now);
    }
}
