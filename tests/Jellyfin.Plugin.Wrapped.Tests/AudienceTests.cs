using System;
using Jellyfin.Plugin.Wrapped.Core;
using Xunit;

namespace Jellyfin.Plugin.Wrapped.Tests;

public class AudienceTests
{
    [Theory]
    [InlineData(Audience.Nobody, false, false)]
    [InlineData(Audience.Pilot, true, false)]
    [InlineData(Audience.Everyone, true, true)]
    public void ElPilotoSoloLoVenLosElegidos(Audience audience, bool chosen, bool other)
    {
        var id = Guid.NewGuid();
        var pilot = new[] { id.ToString("N"), "no es un id" };
        Assert.Equal((chosen, other), (AudienceRule.Includes(audience, pilot, id), AudienceRule.Includes(audience, pilot, Guid.NewGuid())));
    }
}
