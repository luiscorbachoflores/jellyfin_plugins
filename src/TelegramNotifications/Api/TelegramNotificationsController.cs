using System;
using System.IO;
using System.Linq;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.TelegramNotifications.Core;
using MediaBrowser.Common.Api;
using MediaBrowser.Common.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.TelegramNotifications.Api;

/// <summary>Lo que usa la página de configuración. Solo administradores.</summary>
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("TelegramNotifications")]
[Produces(MediaTypeNames.Application.Json)]
public class TelegramNotificationsController : ControllerBase
{
    private readonly TelegramClient _telegram;
    private readonly IApplicationPaths _paths;

    public TelegramNotificationsController(TelegramClient telegram, IApplicationPaths paths)
    {
        _telegram = telegram;
        _paths = paths;
    }

    [HttpGet("Events")]
    public ActionResult GetEvents() => Ok(new { EventCatalog.Groups, Events = EventCatalog.All });

    /// <summary>Manda un mensaje de prueba con la configuración ya guardada de un usuario.</summary>
    [HttpPost("Test/{userId:guid}")]
    public async Task<ActionResult> Test(Guid userId, CancellationToken ct)
    {
        var config = Plugin.Instance!.Configuration;
        var to = config.Recipients.FirstOrDefault(r => r.IsUser(userId));
        if (to is null)
        {
            return NotFound();
        }

        var ok = await _telegram.SendAsync(config, to, "✅ Telegram Notifications test message", null, ct)
            .ConfigureAwait(false);
        return Ok(new { Sent = ok });
    }

    /// <summary>Trae de Telegram Notifier los usuarios que falten, el proxy y las direcciones del servidor.</summary>
    [HttpPost("Import")]
    public ActionResult Import()
    {
        var file = Path.Combine(_paths.PluginConfigurationsPath, LegacyImport.FileName);
        if (!System.IO.File.Exists(file))
        {
            return NotFound();
        }

        var old = LegacyImport.Parse(System.IO.File.ReadAllText(file));
        var imported = LegacyImport.Merge(Plugin.Instance!.Configuration, old);
        Plugin.Instance.SaveConfiguration();
        return Ok(new { Imported = imported });
    }
}
