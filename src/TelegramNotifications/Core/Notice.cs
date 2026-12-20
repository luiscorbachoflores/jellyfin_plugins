using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>Algo que ha pasado, todavía sin formato.</summary>
public sealed class Notice
{
    public Notice(string key)
    {
        Key = key;
    }

    public string Key { get; }

    public Dictionary<string, string?> Fields { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? ImagePath { get; set; }

    public string? SeriesImagePath { get; set; }

    /// <summary>Intentos de envío. El de arranque insiste más: tras un corte de luz la red puede tardar en volver.</summary>
    public int Attempts { get; init; } = 3;

    /// <summary>Usuario que lo ha provocado.</summary>
    public Guid ActorUserId { get; set; }

    public Notice With(string field, string? value)
    {
        Fields[field] = value;
        return this;
    }
}
