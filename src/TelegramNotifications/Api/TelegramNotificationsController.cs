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
    public ActionResult GetEvents() => Ok(EventCatalog.All.Select(e => new
    {
        e.Key, e.Section, e.Column, e.Label, e.Template, e.Personal, Fields = Samples.Fields(e.Key),
    }));

    /// <summary>Manda un mensaje de prueba con la configuración ya guardada.</summary>
    [HttpPost("Test")]
    public async Task<ActionResult> Test(CancellationToken ct)
    {
        var config = Plugin.Instance!.Configuration;
        var ok = await _telegram.SendAsync(config, "✅ Telegram Notifications test message", null, ct)
            .ConfigureAwait(false);
        return Ok(new { Sent = ok });
    }

    /// <summary>Cómo quedaría un texto, con datos de ejemplo.</summary>
    [HttpPost("Preview")]
    public ActionResult Preview([FromBody] TemplateOverride template) =>
        EventCatalog.Find(template.Key) is null
            ? NotFound()
            : Ok(new { Html = Renderer.Render(template.Text, Samples.For(template.Key).Fields) });

    /// <summary>Trae de Telegram Notifier el bot con sus avisos y textos, el proxy y las direcciones, sin pisar lo que ya haya.</summary>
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
