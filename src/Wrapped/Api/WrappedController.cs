using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.Wrapped.Core;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Activity;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Wrapped.Api;

public record StatusDto(bool Enabled, int Year, string Title, string User, LookDto Look);

/// <summary>Colors: acento, segundo, oscuro y claro.</summary>
public record LookDto(IReadOnlyDictionary<string, string> Texts, string Server, string? Logo, IReadOnlyList<string> Colors);

public record TitleDto(string Id, string Name, int? Year, bool HasPoster);

public record SectionDto(int Count, IReadOnlyList<TitleDto> Top, IReadOnlyList<TitleDto> Missed);

public record SeriesDto(int Count, IReadOnlyList<TitleDto> Top, IReadOnlyList<TitleDto> ForYou);

public record DayTitleDto(string Id, string Name, int? Year, bool HasPoster, int? Episodes);

public record DayDto(string Date, double Hours, IReadOnlyList<DayTitleDto> Titles);

/// <summary>Ranked: cuántas personas tienen puesto, las que vieron algo y cuentan.</summary>
public record WrappedDto(string Title, int Year, string User, int? Rank, int Ranked, SectionDto Movies, SeriesDto Series, DayDto? Day, TitleDto? Pick, LookDto Look);

public record AdminUserDto(string UserId, string User, bool Excluded, bool Pilot, int? Rank, double Hours, int Episodes, SectionDto Movies, SeriesDto Series, DayDto? Day, TitleDto? Pick);

public record AdminDto(int Year, bool HasHistory, int Ranked, int Accounts, IReadOnlyList<AdminUserDto> Users);

[ApiController]
[Route("Wrapped")]
[AllowAnonymous]
public class WrappedController : ControllerBase
{
    private const int ListSize = 5;
    private const int DayListSize = 4;

    /// <summary>Recargar la página no es volver a entrar.</summary>
    private static readonly TimeSpan SameVisit = TimeSpan.FromMinutes(10);
    private static readonly ConcurrentDictionary<Guid, DateTime> LastOpened = new();

    private readonly WrappedService _service;
    private readonly ILibraryManager _library;
    private readonly IUserManager _users;
    private readonly IUserDataManager _userData;
    private readonly IAuthorizationContext _authorization;
    private readonly IActivityManager _activity;
    private readonly DesignFiles _design;
    private readonly IServerApplicationHost _host;
    private readonly ILogger<WrappedController> _logger;

    public WrappedController(WrappedService service, ILibraryManager library, IUserManager users, IUserDataManager userData, IAuthorizationContext authorization, IActivityManager activity, DesignFiles design, IServerApplicationHost host, ILogger<WrappedController> logger)
    {
        _service = service;
        _library = library;
        _users = users;
        _userData = userData;
        _authorization = authorization;
        _activity = activity;
        _design = design;
        _host = host;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance!.Configuration;

    [HttpGet("ClientScript")]
    public ActionResult GetClientScript() => Serve("wrapped.js", "application/javascript; charset=utf-8");

    [HttpGet("Stage")]
    public ActionResult GetStage() => Serve("stage.html", "text/html; charset=utf-8");

    [HttpGet("Promo")]
    public ActionResult GetPromo() => Serve("promo.html", "text/html; charset=utf-8");

    [HttpGet("Art")]
    public ActionResult GetArt() => Serve("arte.js", "application/javascript; charset=utf-8");

    [HttpGet("Status")]
    public async Task<ActionResult<StatusDto>> GetStatus() =>
        await SessionUser().ConfigureAwait(false) is { } user ? new StatusDto(Config.IsFor(user.Id), Config.Year, Config.DisplayTitle(), user.Username, Look()) : Unauthorized();

    /// <summary>Siempre el propio: no hay forma de pedir el de otra persona.</summary>
    [HttpGet("Me")]
    public async Task<ActionResult<WrappedDto>> GetMine()
    {
        var user = await SessionUser().ConfigureAwait(false);
        if (user is null)
        {
            return Unauthorized();
        }

        // El administrador puede entrar a verlo antes de anunciarlo.
        if (!Config.IsFor(user.Id) && !IsAdmin(user))
        {
            return NotFound();
        }

        var years = _service.Get(Config.Year, Config.ExcludedUserIds);
        var mine = years.GetValueOrDefault(user.Id);
        return mine is null ? NotFound() : new WrappedDto(Config.DisplayTitle(), Config.Year, user.Username, mine.Rank, Ranked(years), Movies(mine, user), Series(mine, user), Day(mine, user), Pick(user), Look());
    }

    /// <summary>Lo anota en el registro de actividad, de donde lo lee cualquier plugin de avisos (docs/ACTIVIDAD.md).</summary>
    [HttpPost("Opened")]
    public async Task<ActionResult> Opened()
    {
        var user = await SessionUser().ConfigureAwait(false);
        if (user is null)
        {
            return Unauthorized();
        }

        // Solo quien puede verlo: si no, cualquiera podría provocar avisos.
        if (!Config.IsFor(user.Id) && !IsAdmin(user))
        {
            return NotFound();
        }

        var now = DateTime.UtcNow;
        if (LastOpened.TryGetValue(user.Id, out var last) && now - last < SameVisit)
        {
            return NoContent();
        }

        LastOpened[user.Id] = now;
        try
        {
            await _activity.CreateAsync(new ActivityLog($"{user.Username} ha entrado en {Config.DisplayTitle()}", "WrappedOpened", user.Id) { ShortOverview = Config.DisplayTitle() }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo anotar la visita en el registro de actividad");
        }

        return NoContent();
    }

    [HttpGet("Admin/Users")]
    public async Task<ActionResult<AdminDto>> GetEveryone()
    {
        var user = await SessionUser().ConfigureAwait(false);
        if (user is null)
        {
            return Unauthorized();
        }

        if (!IsAdmin(user))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        var excluded = Ids(Config.ExcludedUserIds);
        var pilot = Ids(Config.PilotUserIds);
        var years = _service.Get(Config.Year, Config.ExcludedUserIds);
        var rows = years.Values
            .Select(y => (Year: y, User: _users.GetUserById(y.UserId)))
            .Where(r => r.User is not null)
            .OrderBy(r => r.Year.Rank ?? int.MaxValue).ThenBy(r => r.User!.Username, StringComparer.OrdinalIgnoreCase)
            .Select(r => new AdminUserDto(r.Year.UserId.ToString("N"), r.User!.Username, excluded.Contains(r.Year.UserId), pilot.Contains(r.Year.UserId), r.Year.Rank, Math.Round(r.Year.Hours, 1), r.Year.Episodes, Movies(r.Year, r.User), Series(r.Year, r.User), Day(r.Year, r.User), Pick(r.User)))
            .ToList();
        return new AdminDto(Config.Year, _service.HasHistory, Ranked(years), _users.GetUsersIds().Count(), rows);
    }

    /// <summary>Todas las frases, con las del diseño sin cambios, para la página de ajustes.</summary>
    [HttpGet("Admin/Texts")]
    public async Task<ActionResult<IReadOnlyList<TextEntry>>> GetTexts()
    {
        var user = await SessionUser().ConfigureAwait(false);
        return user is null ? Unauthorized() : !IsAdmin(user) ? StatusCode(StatusCodes.Status403Forbidden) : Ok(TextCatalog.Parse(_design.Read("textos.json")));
    }

    /// <summary>Tienen puesto quienes vieron algo y cuentan; las cuentas sin uso no hacen bulto.</summary>
    private static int Ranked(IReadOnlyDictionary<Guid, UserYear> years) => years.Values.Count(y => y.Rank is not null);

    /// <summary>De la lista del administrador, solo las que esa persona puede ver.</summary>
    private TitleDto? Pick(User user)
    {
        var items = Config.PickIds
            .Select(i => Guid.TryParse(i, out var g) ? _library.GetItemById(g) : null)
            .Where(i => i is not null && i.IsVisibleStandalone(user))
            .Select(i => i!)
            .DistinctBy(i => i.Id)
            .ToList();
        var chosen = AdminPick.Choose(items.Select(i => i.Id).ToList(), id => _userData.GetUserData(user, items.First(i => i.Id == id))?.Played == true, user.Id);
        return chosen is { } id ? ToDto(items.First(i => i.Id == id)) : null;
    }

    private static TitleDto ToDto(BaseItem i) => new(i.Id.ToString("N"), i.Name ?? string.Empty, i.ProductionYear, i.HasImage(ImageType.Primary, 0));

    private SectionDto Movies(UserYear y, User user) => new(y.Movies, Titles(y.TopMovies, user), Titles(y.MissedMovies, user));

    private SeriesDto Series(UserYear y, User user) => new(y.Series, Titles(y.TopSeries, user), Titles(y.SeriesForYou, user));

    private DayDto? Day(UserYear y, User user)
    {
        var titles = y.Day?.Titles
            .Select(t => (Item: _library.GetItemById(t.Id), t.Episodes))
            .Where(t => t.Item is not null && t.Item.IsVisibleStandalone(user))
            .Take(DayListSize)
            .Select(t => new DayTitleDto(t.Item!.Id.ToString("N"), t.Item.Name ?? string.Empty, t.Item.ProductionYear, t.Item.HasImage(ImageType.Primary, 0), t.Episodes))
            .ToList();
        return titles is { Count: > 0 } ? new DayDto(y.Day!.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Math.Round(y.Day.Hours, 1), titles) : null;
    }

    /// <summary>Solo lo que esa persona puede ver con sus permisos.</summary>
    private List<TitleDto> Titles(IEnumerable<Guid> ids, User user) => ids
        .Select(i => _library.GetItemById(i))
        .Where(i => i is not null && i.IsVisibleStandalone(user))
        .Take(ListSize)
        .Select(i => ToDto(i!))
        .ToList();

    private async Task<User?> SessionUser()
    {
        var auth = await _authorization.GetAuthorizationInfo(Request).ConfigureAwait(false);
        // Una cuenta desactivada puede conservar una sesión abierta de antes.
        var user = auth.IsAuthenticated && !auth.IsApiKey ? auth.User : null;
        return user is null || user.Permissions.Any(p => p.Kind == PermissionKind.IsDisabled && p.Value) ? null : user;
    }

    private static HashSet<Guid> Ids(IEnumerable<string> ids) => ids.Select(i => Guid.TryParse(i, out var g) ? g : Guid.Empty).ToHashSet();

    private static bool IsAdmin(User user) => user.Permissions.Any(p => p.Kind == PermissionKind.IsAdministrator && p.Value);

    private LookDto Look() => new(
        TextCatalog.Resolve(TextCatalog.Parse(_design.Read("textos.json")), Config.Texts),
        string.IsNullOrWhiteSpace(Config.ServerName) ? _host.FriendlyName : Config.ServerName.Trim(),
        Config.Logo.StartsWith("data:image/", StringComparison.Ordinal) ? Config.Logo : null,
        new[] { Config.AccentColor, Config.SecondColor, Config.DarkColor, Config.LightColor });

    private ContentResult Serve(string name, string type)
    {
        Response.Headers.CacheControl = "no-store, must-revalidate";
        return Content(_design.Read(name), type);
    }
}
