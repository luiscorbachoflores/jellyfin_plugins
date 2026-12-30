using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Data.Queries;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Activity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.JellyAsk.Api;

/// <summary>La pantalla «Solicitudes» del panel de control. Solo administradores.</summary>
[ApiController]
[Route("JellyAsk/Requests")]
[Authorize(Policy = "RequiresElevation")]
public class RequestsController : ControllerBase
{
    private static readonly Guid AdminMessagesId = Guid.Parse("31e66f0b-a8e4-4e8a-be19-cf9d3678c691");
    private static readonly Version AdminMessagesMinimum = new(1, 1, 0, 0);

    private readonly RequestStore _store;
    private readonly IActivityManager _activity;
    private readonly IUserManager _users;
    private readonly ILibraryManager _library;
    private readonly IPluginManager _plugins;
    private readonly ILogger<RequestsController> _logger;

    public RequestsController(RequestStore store, IActivityManager activity, IUserManager users, ILibraryManager library, IPluginManager plugins, ILogger<RequestsController> logger)
    {
        _store = store;
        _activity = activity;
        _users = users;
        _library = library;
        _plugins = plugins;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult> Get()
    {
        if (_store.NeedsImport)
        {
            // Por páginas hasta el final: lo que no entre ahora ya no se importa nunca.
            var old = new List<ActivityLogEntry>();
            int read;
            do
            {
                var batch = await _activity.GetPagedResultAsync(new ActivityLogQuery { Type = "JellyAskRequest", Skip = old.Count, Limit = 500 }).ConfigureAwait(false);
                read = batch.Items.Count;
                old.AddRange(batch.Items);
            }
            while (read == 500);

            _store.Import(old
                .Where(e => string.Equals(e.Type, "JellyAskRequest", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(e.Overview))
                .Select(e => new TitleRequest { UserId = e.UserId.ToString("N"), Text = e.Overview!, CreatedUtc = e.Date }));
        }

        return Ok(new
        {
            CanNotify = CanNotify(),
            Requests = _store.All().Select(r => new
            {
                r.Id,
                r.Text,
                r.CreatedUtc,
                r.Status,
                r.ItemName,
                r.Notified,
                UserName = UserName(r.UserId),
            }),
        });
    }

    [HttpPost("{id}/Resolve")]
    public async Task<ActionResult> Resolve([FromRoute] string id, [FromBody] ResolveDto dto)
    {
        var item = Guid.TryParse(dto.ItemId, out var itemId) ? _library.GetItemById(itemId) : null;
        var kind = item?.GetBaseItemKind().ToString();
        if (item is null || (kind != "Movie" && kind != "Series"))
        {
            return BadRequest("Elige una película o una serie de la biblioteca.");
        }

        var request = _store.Find(id);
        var name = item.ProductionYear is { } year ? $"{item.Name} ({year})" : item.Name;
        var notify = CanNotify() && request is not null && UserName(request.UserId) is not null;
        if (request is null || !_store.Change(id, RequestStore.Pending, r =>
            {
                r.Status = RequestStore.Resolved;
                r.ItemId = item.Id.ToString("N");
                r.ItemName = name;
                r.Notified = notify;
            }))
        {
            return Conflict("Esa solicitud ya no está pendiente.");
        }

        try
        {
            // Contrato de docs/ACTIVIDAD.md: aquí UserId es quien pidió el título, que es a quien hay que avisar.
            await _activity.CreateAsync(new ActivityLog("Petición cumplida", "JellyAskFulfilled", Guid.Parse(request.UserId))
            {
                ItemId = item.Id.ToString("N"),
                ShortOverview = UserName(request.UserId),
                Overview = name,
                LogSeverity = LogLevel.Information,
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "JellyAsk: no se pudo anotar la petición cumplida.");
            _store.Change(id, RequestStore.Resolved, r => r.Status = RequestStore.Pending);
            return StatusCode(500, "No se pudo enviar el aviso. La solicitud sigue pendiente.");
        }

        return Ok(new { Notified = notify });
    }

    [HttpPost("{id}/Dismiss")]
    public ActionResult Dismiss([FromRoute] string id) =>
        _store.Change(id, RequestStore.Pending, r => r.Status = RequestStore.Dismissed)
            ? Ok(new { })
            : Conflict("Esa solicitud ya no está pendiente.");

    [HttpPost("{id}/Reopen")]
    public ActionResult Reopen([FromRoute] string id) =>
        _store.Change(id, RequestStore.Dismissed, r => r.Status = RequestStore.Pending)
            ? Ok(new { })
            : Conflict("Esa solicitud no está descartada.");

    private bool CanNotify() => _plugins.Plugins.Any(p => p.Id == AdminMessagesId && p.IsEnabledAndSupported && p.Version >= AdminMessagesMinimum);

    private string? UserName(string userId) => Guid.TryParse(userId, out var id) && id != Guid.Empty ? _users.GetUserById(id)?.Username : null;
}

public class ResolveDto
{
    [Required]
    public string ItemId { get; set; } = string.Empty;
}
