using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Net;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>sendMessage / sendPhoto. No se registra nunca la URL: lleva el token.</summary>
public sealed class TelegramClient : IDisposable
{
    private const int CaptionLimit = 1024;
    private const int MessageLimit = 4096;

    private readonly IHttpClientFactory _http;
    private readonly ILogger<TelegramClient> _logger;
    private readonly object _proxyLock = new();
    private (string Host, int Port, string User, string Password) _proxyKey;
    private HttpClient? _proxyClient;

    public TelegramClient(IHttpClientFactory http, ILogger<TelegramClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    private enum Result
    {
        Sent,
        Failed,
        BadHtml,
    }

    public async Task<bool> SendAsync(
        PluginConfiguration config, Recipient to, string html, string? imagePath, CancellationToken ct, int attempts = 3)
    {
        if (string.IsNullOrWhiteSpace(to.BotToken) || string.IsNullOrWhiteSpace(to.ChatId))
        {
            return false;
        }

        if (imagePath is not null && html.Length <= CaptionLimit && File.Exists(imagePath))
        {
            var bytes = await File.ReadAllBytesAsync(imagePath, ct).ConfigureAwait(false);
            var photo = await PostAsync(config, to, "sendPhoto", () =>
            {
                var form = Form(to, "caption", html, true);
                form.Add(new ByteArrayContent(bytes), "photo", "poster" + Path.GetExtension(imagePath));
                return form;
            }, attempts, ct).ConfigureAwait(false);
            if (photo == Result.Sent)
            {
                return true;
            }
        }

        var text = html.Length <= MessageLimit ? html : WebUtility.HtmlEncode(html[..3000]) + "…";
        var result = await PostAsync(config, to, "sendMessage", () => Form(to, "text", text, true), attempts, ct).ConfigureAwait(false);
        if (result == Result.BadHtml)
        {
            // una plantilla editada con una etiqueta mal cerrada: mejor el texto en bruto que perder el aviso
            result = await PostAsync(config, to, "sendMessage", () => Form(to, "text", text, false), attempts, ct).ConfigureAwait(false);
        }

        return result == Result.Sent;
    }

    public void Dispose() => _proxyClient?.Dispose();

    private static MultipartFormDataContent Form(Recipient to, string field, string value, bool html)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(to.ChatId), "chat_id" },
            { new StringContent(value), field },
        };
        if (html)
        {
            form.Add(new StringContent("HTML"), "parse_mode");
        }

        if (!string.IsNullOrWhiteSpace(to.ThreadId))
        {
            form.Add(new StringContent(to.ThreadId), "message_thread_id");
        }

        if (to.Silent)
        {
            form.Add(new StringContent("true"), "disable_notification");
        }

        return form;
    }

    /// <summary>El cliente de Jellyfin, o uno propio si hay proxy. Null si el proxy está mal configurado.</summary>
    private HttpClient? Client(PluginConfiguration config)
    {
        if (!config.ProxyEnabled)
        {
            return _http.CreateClient(NamedClient.Default);
        }

        var host = config.ProxyHost.Trim().TrimEnd('/');
        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            host = host[7..];
        }

        if (host.Length == 0 || !Uri.TryCreate($"http://{host}:{config.ProxyPort}", UriKind.Absolute, out var address))
        {
            return null;
        }

        var key = (host, config.ProxyPort, config.ProxyUsername, config.ProxyPassword);
        lock (_proxyLock)
        {
            if (_proxyClient is null || _proxyKey != key)
            {
                // el anterior no se libera aquí: puede tener un envío a medias
                _proxyClient = new HttpClient(new SocketsHttpHandler
                {
                    Proxy = new WebProxy(address)
                    {
                        Credentials = string.IsNullOrEmpty(config.ProxyUsername)
                            ? null
                            : new NetworkCredential(config.ProxyUsername, config.ProxyPassword),
                    },
                    PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                });
                _proxyKey = key;
            }

            return _proxyClient;
        }
    }

    private async Task<Result> PostAsync(
        PluginConfiguration config, Recipient to, string method, Func<HttpContent> content, int attempts, CancellationToken ct)
    {
        var client = Client(config);
        if (client is null)
        {
            _logger.LogWarning("Telegram: el proxy está activado pero su host o su puerto no son válidos");
            return Result.Failed;
        }

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                using var body = content();
                var url = new Uri($"{config.ApiBaseUrl.TrimEnd('/')}/bot{to.BotToken}/{method}");
                using var response = await client.PostAsync(url, body, ct).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return Result.Sent;
                }

                var answer = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var status = (int)response.StatusCode;
                if (status == 429)
                {
                    await Task.Delay(TimeSpan.FromSeconds(RetryAfter(answer)), ct).ConfigureAwait(false);
                    continue;
                }

                if (status < 500)
                {
                    _logger.LogWarning("Telegram {Method} para {Name}: {Status} {Answer}", method, to.Name, status, answer);
                    return status == 400 && answer.Contains("parse entities", StringComparison.OrdinalIgnoreCase)
                        ? Result.BadHtml
                        : Result.Failed;
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                _logger.LogWarning("Telegram {Method} para {Name}: {Error}", method, to.Name, e.GetType().Name);
            }

            if (attempt < attempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt), ct).ConfigureAwait(false);
            }
        }

        return Result.Failed;
    }

    private static int RetryAfter(string answer)
    {
        try
        {
            using var doc = JsonDocument.Parse(answer);
            return Math.Clamp(doc.RootElement.GetProperty("parameters").GetProperty("retry_after").GetInt32(), 1, 120);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return 5;
        }
    }
}
