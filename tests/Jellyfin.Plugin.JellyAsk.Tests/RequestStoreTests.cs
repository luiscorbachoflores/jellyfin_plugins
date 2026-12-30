using Jellyfin.Plugin.JellyAsk.Api;
using Xunit;

namespace Jellyfin.Plugin.JellyAsk.Tests;

public sealed class RequestStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "jellyask-" + Guid.NewGuid().ToString("N"));

    private RequestStore Open() => new(Path.Combine(_dir, "requests.json"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    [Fact]
    public void RequestsSurviveARestart()
    {
        Open().Add("u1", "Heat", DateTime.UtcNow);
        var request = Assert.Single(Open().All());
        Assert.Equal("Heat", request.Text);
        Assert.Equal(RequestStore.Pending, request.Status);
    }

    [Fact]
    public void AResolvedRequestCannotBeResolvedTwice()
    {
        var store = Open();
        store.Add("u1", "Heat", DateTime.UtcNow);
        var id = store.All()[0].Id;
        Assert.True(store.Change(id, RequestStore.Pending, r => r.Status = RequestStore.Resolved));
        Assert.False(store.Change(id, RequestStore.Pending, r => r.Status = RequestStore.Resolved));
    }

    [Fact]
    public void OldRequestsAreImportedOnceAndNotDuplicated()
    {
        var when = DateTime.UtcNow;
        var store = Open();
        store.Add("u1", "Heat", when);
        var old = new[]
        {
            new TitleRequest { UserId = "u1", Text = "Heat", CreatedUtc = when.AddSeconds(1) },
            new TitleRequest { UserId = "u2", Text = "Perfect Days", CreatedUtc = when.AddDays(-2) },
        };
        Assert.True(store.NeedsImport);
        store.Import(old);
        store.Import(old);
        Assert.False(Open().NeedsImport);
        Assert.Equal(2, Open().All().Count);
    }
}
