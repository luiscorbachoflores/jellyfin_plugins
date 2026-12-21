using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Jellyfin.Plugin.Wrapped.Core;

/// <summary>Una frase del diseño. Section y Label la explican en la página de ajustes.</summary>
public sealed record TextEntry(string Key, string Section, string Label, string Text);

/// <summary>Las frases vienen con el diseño (textos.json); el administrador cambia las que quiera.</summary>
public static class TextCatalog
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static IReadOnlyList<TextEntry> Parse(string json) => JsonSerializer.Deserialize<List<TextEntry>>(json, Options) ?? new List<TextEntry>();

    /// <summary>Lo cambiado gana, también si está vacío: es la forma de quitar una frase.</summary>
    public static IReadOnlyDictionary<string, string> Resolve(IEnumerable<TextEntry> catalog, IEnumerable<TextOverride> changes)
    {
        var changed = changes.GroupBy(c => c.Key).ToDictionary(g => g.Key, g => g.Last().Text ?? string.Empty);
        return catalog.DistinctBy(t => t.Key).ToDictionary(t => t.Key, t => changed.GetValueOrDefault(t.Key, t.Text));
    }
}

public class TextOverride
{
    public string Key { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}
