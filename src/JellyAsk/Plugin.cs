using System;
using System.Collections.Generic;
using System.Globalization;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.JellyAsk;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public override string Name => "JellyAsk";

    public override string Description => "Permite a los usuarios pedir películas o series desde el menú, avisando en el registro de actividad.";

    public override Guid Id => Guid.Parse("c3f4a9e2-8d1b-4f6a-9e3c-7a2b5d6e8f10");

    public static Plugin? Instance { get; private set; }

    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = Name,
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.configPage.html", GetType().Namespace),
            },
            new PluginPageInfo
            {
                Name = "JellyAskRequests",
                DisplayName = "Solicitudes",
                EnableInMainMenu = true,
                MenuSection = "server",
                MenuIcon = "movie_filter",
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.requestsPage.html", GetType().Namespace),
            },
        };
    }
}
