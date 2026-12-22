using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.Wrapped.Core;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Wrapped;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Quién ve el anuncio y puede entrar. Los administradores entran siempre.</summary>
    public Audience Audience { get; set; } = Audience.Nobody;

    /// <summary>Con <see cref="Audience.Pilot"/>, solo estas personas.</summary>
    public List<string> PilotUserIds { get; set; } = new();

    public int Year { get; set; } = DateTime.Now.Year;

    /// <summary>Título que ve la gente. {año} se cambia por el año.</summary>
    public string Title { get; set; } = "Los créditos finales de {año}";

    /// <summary>Cómo se llama el servidor en las frases, con su artículo si lo lleva. Vacío, el nombre que tiene en Jellyfin.</summary>
    public string ServerName { get; set; } = string.Empty;

    /// <summary>Imagen como data URL. Vacío, el nombre escrito.</summary>
    public string Logo { get; set; } = string.Empty;

    public string AccentColor { get; set; } = "#DF563F";

    public string SecondColor { get; set; } = "#E9CA57";

    public string DarkColor { get; set; } = "#14110F";

    public string LightColor { get; set; } = "#EFE6D8";

    /// <summary>Solo las frases cambiadas; las demás siguen al diseño.</summary>
    public List<TextOverride> Texts { get; set; } = new();

    /// <summary>Cuentas que no puntúan ni cuentan para lo popular (por ejemplo, la de una tele compartida).</summary>
    public List<string> ExcludedUserIds { get; set; } = new();

    /// <summary>Pelis que el administrador recomienda al final, en orden. Cada persona ve la primera que no tiene marcada como vista.</summary>
    public List<string> PickIds { get; set; } = new();

    public bool IsFor(Guid userId) => AudienceRule.Includes(Audience, PilotUserIds, userId);

    public string DisplayTitle() => Title.Replace("{año}", Year.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
}
