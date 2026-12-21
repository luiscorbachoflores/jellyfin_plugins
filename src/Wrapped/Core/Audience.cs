using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Wrapped.Core;

public enum Audience
{
    Nobody,
    Pilot,
    Everyone,
}

public static class AudienceRule
{
    public static bool Includes(Audience audience, IEnumerable<string> pilotIds, Guid userId) => audience == Audience.Everyone
        || (audience == Audience.Pilot && pilotIds.Any(i => Guid.TryParse(i, out var id) && id == userId));
}
