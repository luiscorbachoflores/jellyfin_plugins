using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Reviews;

public class PluginConfiguration : BasePluginConfiguration
{
    public string TelegramBotToken { get; set; } = string.Empty;

    public string TelegramChatId { get; set; } = string.Empty;

    /// <summary>Nombre del usuario cuyas reseñas llevan sello. Vacío, nadie.</summary>
    public string SealUserName { get; set; } = string.Empty;

    public string SealText { get; set; } = "Nota del director";
}
