using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.TelegramNotifications.Core;

/// <summary>
/// Los clientes informan del progreso cada pocos segundos. Deja pasar un aviso por reproducción cada cierto tiempo,
/// contando desde el primero, que coincide con el aviso de inicio.
/// </summary>
public class ProgressGate
{
    private readonly Dictionary<string, DateTime> _last = new();

    public bool Pass(string playback, TimeSpan interval, DateTime now)
    {
        if (interval <= TimeSpan.Zero)
        {
            return true;
        }

        lock (_last)
        {
            foreach (var old in _last.Where(p => now - p.Value > interval + TimeSpan.FromHours(1)).Select(p => p.Key).ToList())
            {
                _last.Remove(old);
            }

            if (_last.TryAdd(playback, now) || now - _last[playback] < interval)
            {
                return false;
            }

            _last[playback] = now;
            return true;
        }
    }
}
