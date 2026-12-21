using Jellyfin.Plugin.Wrapped.Core;
using Xunit;

namespace Jellyfin.Plugin.Wrapped.Tests;

public class TextCatalogTests
{
    [Fact]
    public void LoCambiadoGanaAunqueEsteVacioYLoDesconocidoSeIgnora()
    {
        var catalog = TextCatalog.Parse("[{\"key\":\"a\",\"section\":\"S\",\"label\":\"L\",\"text\":\"uno\"},{\"key\":\"b\",\"section\":\"S\",\"label\":\"L\",\"text\":\"dos\"},{\"key\":\"c\",\"section\":\"S\",\"label\":\"L\",\"text\":\"tres\"}]");
        var texts = TextCatalog.Resolve(catalog, new[] { new TextOverride { Key = "a", Text = "otro" }, new TextOverride { Key = "b" }, new TextOverride { Key = "z", Text = "x" } });
        Assert.Equal(new[] { "otro", string.Empty, "tres" }, new[] { texts["a"], texts["b"], texts["c"] });
        Assert.Equal(3, texts.Count);
    }
}
