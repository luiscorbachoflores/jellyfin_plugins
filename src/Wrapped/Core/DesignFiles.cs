using System.IO;
using MediaBrowser.Common.Configuration;

namespace Jellyfin.Plugin.Wrapped.Core;

/// <summary>Cada fichero del diseño sale de la carpeta propia de este servidor si está ahí, y si no, del plugin (docs/WRAPPED.md).</summary>
public class DesignFiles
{
    private readonly string _own;

    public DesignFiles(IApplicationPaths paths) => _own = Path.Combine(paths.PluginsPath, "Wrapped.Data", "design");

    public string Read(string name)
    {
        var own = Path.Combine(_own, name);
        if (File.Exists(own))
        {
            return File.ReadAllText(own);
        }

        using var stream = typeof(DesignFiles).Assembly.GetManifestResourceStream("Jellyfin.Plugin.Wrapped.wwwroot." + name) ?? throw new FileNotFoundException(name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
