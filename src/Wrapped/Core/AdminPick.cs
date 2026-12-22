using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Wrapped.Core;

/// <summary>La peli que el administrador recomienda a cada persona al final.</summary>
public static class AdminPick
{
    /// <summary>
    /// La primera de la lista que no tenga marcada como vista. Si las tiene todas, una de la lista al azar,
    /// pero siempre la misma para esa persona: recargar no cambia la recomendación.
    /// </summary>
    /// <param name="list">Las que puede ver, en el orden que eligió el administrador.</param>
    public static Guid? Choose(IReadOnlyList<Guid> list, Func<Guid, bool> played, Guid user)
    {
        if (list.Count == 0)
        {
            return null;
        }

        foreach (var id in list.Where(id => !played(id)))
        {
            return id;
        }

        // Un número fijo por persona; GetHashCode cambia en cada arranque.
        var seed = user.ToByteArray().Aggregate(17, (h, b) => unchecked((h * 31) + b));
        return list[(int)((uint)seed % (uint)list.Count)];
    }
}
