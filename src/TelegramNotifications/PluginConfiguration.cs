using System;
using System.Linq;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.TelegramNotifications;

/// <summary>Un usuario de Jellyfin con su bot, su chat y los avisos que quiere recibir.</summary>
public class Recipient
{
    /// <summary>Usuario de Jellyfin. Hay como mucho un destinatario por usuario.</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Nombre del usuario, solo para el log y para reconocerlo si se borra de Jellyfin.</summary>
    public string Name { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public string BotToken { get; set; } = string.Empty;

    public string ChatId { get; set; } = string.Empty;

    /// <summary>Tema de un grupo con temas; vacío si no aplica.</summary>
    public string ThreadId { get; set; } = string.Empty;

    public bool SkipOwnActivity { get; set; }

    public bool Silent { get; set; }

    /// <summary>En episodios, usar el póster de la serie.</summary>
    public bool PreferSeriesImage { get; set; }

    /// <summary>Casillas principales marcadas (claves de EventCatalog.Groups).</summary>
    public string[] Groups { get; set; } = Array.Empty<string>();

    public string[] Events { get; set; } = Array.Empty<string>();

    /// <summary>Solo los textos que se apartan del texto por defecto.</summary>
    public TemplateOverride[] Templates { get; set; } = Array.Empty<TemplateOverride>();

    public bool IsUser(Guid user) => user != Guid.Empty && Guid.TryParse(UserId, out var own) && own == user;
}

public class TemplateOverride
{
    public string Key { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

public class PluginConfiguration : BasePluginConfiguration
{
    public bool Enabled { get; set; } = true;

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

    public Recipient[] Recipients { get; set; } = Array.Empty<Recipient>();

    /// <summary>Tipos del registro de actividad que se reenvían, separados por comas. Admite * al final.</summary>
    public string ActivityTypes { get; set; } = string.Empty;

    /// <summary>Segundos de calma antes de anunciar lo añadido o borrado (para agrupar y esperar metadatos).</summary>
    public int LibraryDelaySeconds { get; set; } = 60;

    /// <summary>Minutos entre avisos de progreso de una misma reproducción; 0 los manda todos.</summary>
    public int ProgressMinutes { get; set; } = 10;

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
}
