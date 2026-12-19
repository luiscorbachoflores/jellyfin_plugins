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

    /// <summary>Usuario que lo ha provocado.</summary>
    public Guid ActorUserId { get; set; }

    public Notice With(string field, string? value)
    {
        Fields[field] = value;
        return this;
    }
}
