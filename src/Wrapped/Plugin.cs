using System;
using System.Collections.Generic;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Wrapped;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public override string Name => "Wrapped";

    public override string Description => "El resumen del año de cada usuario en /wrapped.";

    public override Guid Id => Guid.Parse("8e2f6b57-3c1d-4a90-b7e4-51d0a9c6f2e8");

    public static Plugin? Instance { get; private set; }

    public IEnumerable<PluginPageInfo> GetPages() => new[]
    {
        new PluginPageInfo
        {
            Name = Name,
            DisplayName = "Resumen del año",
            EnableInMainMenu = true,
            MenuSection = "server",
            MenuIcon = "local_activity",
            EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html",
        },
    };
}
