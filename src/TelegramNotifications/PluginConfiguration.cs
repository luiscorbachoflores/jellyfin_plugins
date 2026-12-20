using System;
using System.Linq;
using Jellyfin.Plugin.TelegramNotifications.Core;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.TelegramNotifications;

/// <summary>Avisos propios de un usuario, en lugar de los generales.</summary>
public class UserRule
{
    public string UserId { get; set; } = string.Empty;

    public string[] Events { get; set; } = Array.Empty<string>();
}

public class TemplateOverride
{
    public string Key { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

/// <summary>Formato de la 1.x, con un bot por usuario. Solo se lee, para convertirlo (ver <see cref="PluginConfiguration.Upgrade"/>).</summary>
public class Recipient
{
    public string UserId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public string BotToken { get; set; } = string.Empty;

    public string ChatId { get; set; } = string.Empty;

    public string ThreadId { get; set; } = string.Empty;

    public bool SkipOwnActivity { get; set; }

    public bool Silent { get; set; }

    public bool PreferSeriesImage { get; set; }

    public string[] Groups { get; set; } = Array.Empty<string>();

    public string[] Events { get; set; } = Array.Empty<string>();

    public TemplateOverride[] Templates { get; set; } = Array.Empty<TemplateOverride>();
}

public class PluginConfiguration : BasePluginConfiguration
{
    public bool Enabled { get; set; } = true;

    public string BotToken { get; set; } = string.Empty;

    public string ChatId { get; set; } = string.Empty;

    /// <summary>Tema de un grupo con temas; vacío si no aplica.</summary>
    public string ThreadId { get; set; } = string.Empty;

    public bool Silent { get; set; }

    /// <summary>En episodios, usar el póster de la serie.</summary>
    public bool PreferSeriesImage { get; set; }

    /// <summary>Qué se avisa, en general.</summary>
    public string[] Events { get; set; } = EventCatalog.Defaults();

    /// <summary>Usuarios con carta blanca: lo que hacen no se avisa. Los demás, y los nuevos, sí.</summary>
    public string[] ExcludedUserIds { get; set; } = Array.Empty<string>();

    public UserRule[] UserRules { get; set; } = Array.Empty<UserRule>();

    /// <summary>Solo los textos que se apartan del texto por defecto.</summary>
    public TemplateOverride[] Templates { get; set; } = Array.Empty<TemplateOverride>();

    public string ServerUrl { get; set; } = string.Empty;

    /// <summary>Si se rellena, es la que va en los mensajes en lugar de <see cref="ServerUrl"/>.</summary>
    public string ServerDisplayUrl { get; set; } = string.Empty;

    public bool ProxyEnabled { get; set; }

    public string ProxyHost { get; set; } = string.Empty;

    public int ProxyPort { get; set; } = 8080;

    public string ProxyUsername { get; set; } = string.Empty;

    public string ProxyPassword { get; set; } = string.Empty;

    /// <summary>Solo se cambia para pruebas.</summary>
    public string ApiBaseUrl { get; set; } = "https://api.telegram.org";

    /// <summary>Tipos del registro de actividad que se reenvían, separados por comas. Admite * al final.</summary>
    public string ActivityTypes { get; set; } = string.Empty;

    /// <summary>Segundos de calma antes de anunciar lo añadido o borrado (para agrupar y esperar metadatos).</summary>
    public int LibraryDelaySeconds { get; set; } = 60;

    /// <summary>Minutos entre avisos de progreso de una misma reproducción; 0 los manda todos.</summary>
    public int ProgressMinutes { get; set; } = 10;

    /// <summary>Destinatarios de la 1.x. Vacío en cuanto se convierten.</summary>
    public Recipient[] Recipients { get; set; } = Array.Empty<Recipient>();

    /// <summary>Dirección para los enlaces de los mensajes, siempre con protocolo; vacía si no hay.</summary>
    public string LinkUrl()
    {
        var url = new[] { ServerDisplayUrl, ServerUrl }.FirstOrDefault(u => !string.IsNullOrWhiteSpace(u))?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(url))
        {
            return string.Empty;
        }

        return url.Contains("://", StringComparison.Ordinal) ? url : "http://" + url;
    }

    /// <summary>
    /// Pasa de «un bot por usuario» a un solo bot: se queda con el primer destinatario activo que lo tenga.
    /// Devuelve si ha cambiado algo.
    /// </summary>
    public bool Upgrade()
    {
        if (Recipients.Length == 0)
        {
            return false;
        }

        var main = Recipients.Where(r => r.BotToken.Length > 0 && r.ChatId.Length > 0).OrderByDescending(r => r.Enabled).FirstOrDefault();
        if (main is not null && string.IsNullOrWhiteSpace(BotToken))
        {
            Enabled &= main.Enabled;
            BotToken = main.BotToken;
            ChatId = main.ChatId;
            ThreadId = main.ThreadId;
            Silent = main.Silent;
            PreferSeriesImage = main.PreferSeriesImage;
            Templates = main.Templates;
            Events = main.Events.Where(k => EventCatalog.OldGroup(k) is not { } group || main.Groups.Contains(group)).ToArray();
            ExcludedUserIds = main.SkipOwnActivity && main.UserId.Length > 0 ? new[] { main.UserId } : Array.Empty<string>();
        }

        Recipients = Array.Empty<Recipient>();
        return true;
    }
}
