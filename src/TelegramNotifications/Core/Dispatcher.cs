using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>Cola de avisos: decide a quién va cada uno y lo envía sin bloquear a Jellyfin.</summary>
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

    public static IEnumerable<Recipient> Targets(PluginConfiguration config, Notice notice) =>
        config.Recipients.Where(r => r.Enabled
            && r.Events.Contains(notice.Key)
            && (EventCatalog.Find(notice.Key)?.Group is not { } group || r.Groups.Contains(group))
            && !(r.SkipOwnActivity && r.IsUser(notice.ActorUserId)));

    public static string Text(Recipient to, Notice notice)
    {
        var template = to.Templates.FirstOrDefault(t => t.Key == notice.Key && !string.IsNullOrWhiteSpace(t.Text))?.Text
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
                if (config is null || !config.Enabled)
                {
                    continue;
                }

                foreach (var to in Targets(config, notice).ToList())
                {
                    var text = Text(to, notice);
                    if (IsDuplicate(to.BotToken + "|" + to.ChatId + "|" + to.ThreadId + "|" + text))
                    {
                        continue;
                    }

                    var image = to.PreferSeriesImage ? notice.SeriesImagePath ?? notice.ImagePath : notice.ImagePath;
                    await _telegram.SendAsync(config, to, text, image, stoppingToken, notice.Attempts).ConfigureAwait(false);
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
