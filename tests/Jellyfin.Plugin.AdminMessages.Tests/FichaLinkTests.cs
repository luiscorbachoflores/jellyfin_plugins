using Jellyfin.Plugin.AdminMessages.Api;
using Xunit;

namespace Jellyfin.Plugin.AdminMessages.Tests;

public class FichaLinkTests
{
    [Fact]
    public void AcceptsTheDetailsPageOfATitle()
    {
        Assert.True(LinkPolicy.TryNormalize("#/details?id=0123456789abcdef0123456789abcdef", out var link, out _));
        Assert.Equal("#/details?id=0123456789abcdef0123456789abcdef", link);
    }

    [Theory]
    [InlineData("#/details?id=0123456789abcdef0123456789abcdef\"onclick=x")]
    [InlineData("#/dashboard")]
    [InlineData("javascript:alert(1)")]
    public void RejectsAnythingElse(string raw)
    {
        Assert.False(LinkPolicy.TryNormalize(raw, out _, out _));
    }
}
