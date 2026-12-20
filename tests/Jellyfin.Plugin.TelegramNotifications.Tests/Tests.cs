using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.TelegramNotifications;
using Jellyfin.Plugin.TelegramNotifications.Core;
using Jellyfin.Plugin.TelegramNotifications.Events;
using Xunit;

public class Tests
{
    [Fact]
    public void Render_EscapesHtml_AndDropsEmptyLines()
    {
        var fields = new Dictionary<string, string?> { ["name"] = "A <b> & C", ["year"] = null, ["overview"] = "" };
        var text = Renderer.Render("<b>Nueva</b>\n{name} ({year})\n{genres}\n\n{overview}\n{link}", fields);
        Assert.Equal("<b>Nueva</b>\nA &lt;b&gt; &amp; C", text);
    }

    [Fact]
    public void Targets_FilterByEvent_Enabled_AndOwnActivity()
    {
        var me = Guid.NewGuid();
        var config = new PluginConfiguration
        {
            Recipients = new[]
            {
                new Recipient { Name = "todos", Groups = new[] { "playback.start" }, Events = new[] { "movie.play" } },
                new Recipient { Name = "yo", Groups = new[] { "playback.start" }, Events = new[] { "movie.play" }, SkipOwnActivity = true, UserId = me.ToString("N") },
                new Recipient { Name = "otro", Events = new[] { "auth.ok" } },
                new Recipient { Name = "apagado", Groups = new[] { "playback.start" }, Events = new[] { "movie.play" }, Enabled = false },
            },
        };
        var mine = new Notice("movie.play") { ActorUserId = me };
        Assert.Equal(new[] { "todos" }, Dispatcher.Targets(config, mine).Select(r => r.Name));
        Assert.Equal(new[] { "todos", "yo" }, Dispatcher.Targets(config, new Notice("movie.play")).Select(r => r.Name));
    }

    [Fact]
    public void Targets_NeedTheGroupToo()
    {
        var config = new PluginConfiguration
        {
            Recipients = new[]
            {
                new Recipient { Name = "con", Events = new[] { "movie.added", "auth.ok" }, Groups = new[] { "item.added" } },
                new Recipient { Name = "sin", Events = new[] { "movie.added", "auth.ok" } },
            },
        };
        Assert.Equal(new[] { "con" }, Dispatcher.Targets(config, new Notice("movie.added")).Select(r => r.Name));
        Assert.Equal(new[] { "con", "sin" }, Dispatcher.Targets(config, new Notice("auth.ok")).Select(r => r.Name));
    }

    [Fact]
    public void Text_UsesTheTemplateOfEachRecipient()
    {
        var notice = new Notice("user.created").With("user", "ana");
        var own = new Recipient { Templates = new[] { new TemplateOverride { Key = "user.created", Text = "Hola {user}" } } };
        Assert.Equal("Hola ana", Dispatcher.Text(own, notice));
        Assert.Equal("👤 User created: <b>ana</b>", Dispatcher.Text(new Recipient(), notice));
    }

    [Fact]
    public void PluginActivity_IsMatchedByType_AndUnknownTypesAreIgnored()
    {
        Assert.Equal("watchlist.added", EventCatalog.FromActivity("WatchlistAdded")?.Key);
        Assert.Equal("jellyask.request", EventCatalog.FromActivity("jellyaskrequest")?.Key);
        Assert.Null(EventCatalog.FromActivity("SessionStarted"));
        var types = EventCatalog.All.Where(e => e.ActivityType is not null).Select(e => e.ActivityType).ToList();
        Assert.Equal(types.Count, types.Distinct().Count());
    }

    [Fact]
    public void Review_WithoutRatingOrText_LeavesNoGaps() =>
        Assert.Equal(
            "⭐ <b>Someone</b> reviewed\nDune",
            Dispatcher.Text(new Recipient(), new Notice("review.added").With("user", "Someone").With("name", "Dune").With("text", "")));

    [Fact]
    public void Render_AcceptsTelegramNotifierFields()
    {
        var notice = new Notice("episode.play").With("user", "ana").With("series", "Serie").With("season", "01").With("episode", "02");
        Assert.Equal(
            "ana: Serie 01x02",
            Renderer.Render(
                "{eventArgs.Users[0].Username}: {eventArgs.Item.Series.Name} {playbackSeasonNumber}x{playbackEpisodeNumber}\n{duration}",
                notice.Fields));
        Assert.Equal("Libro", Renderer.Render("{item.name}", new Notice("book.added").With("name", "Libro").Fields));
    }

    [Theory]
    [InlineData("", "", "")]
    [InlineData("http://lan:8096/", "", "http://lan:8096")]
    [InlineData("http://lan:8096", "ver.ejemplo", "http://ver.ejemplo")]
    [InlineData("", "https://ver.ejemplo/", "https://ver.ejemplo")]
    public void LinkUrl(string server, string display, string expected) =>
        Assert.Equal(expected, new PluginConfiguration { ServerUrl = server, ServerDisplayUrl = display }.LinkUrl());

    [Fact]
    public void ProgressGate_OnePerInterval_CountingFromTheFirst()
    {
        var gate = new ProgressGate();
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        bool Pass(string playback, int minute) => gate.Pass(playback, TimeSpan.FromMinutes(10), start.AddMinutes(minute));

        Assert.False(Pass("a", 0));
        Assert.False(Pass("a", 9));
        Assert.True(Pass("a", 10));
        Assert.False(Pass("b", 11));
        Assert.False(Pass("a", 19));
        Assert.True(Pass("a", 20));
        Assert.True(gate.Pass("a", TimeSpan.Zero, start));
    }

    [Fact]
    public void Catalog_KeysAreUnique()
    {
        Assert.Equal(EventCatalog.All.Count, EventCatalog.All.Select(e => e.Key).Distinct().Count());
        Assert.All(EventCatalog.All, e => Assert.True(e.Group is null || EventCatalog.Groups.Any(g => g.Key == e.Group)));
    }

    [Theory]
    [InlineData("SearchNotifier.*", "SearchNotifier.Search", true)]
    [InlineData("JellyAsk.Request, Reviews.New", "reviews.new", true)]
    [InlineData("JellyAsk.Request", "SessionStarted", false)]
    [InlineData("", "SessionStarted", false)]
    public void ActivityFilter(string filter, string type, bool expected) =>
        Assert.Equal(expected, ActivityWatcher.TypeMatches(filter, type));

    [Fact]
    public void LegacyImport_KeepsFlagsTemplatesAndProxy()
    {
        const string Xml = """
            <PluginConfiguration><ServerUrl>http://x</ServerUrl><ServerDisplayUrl>y</ServerDisplayUrl>
              <ProxyEnabled>true</ProxyEnabled><ProxyHost>proxy</ProxyHost><ProxyPort>3128</ProxyPort><UserConfigurations><UserConfiguration>
              <UserId>11111111-2222-3333-4444-555555555555</UserId><UserName>ana</UserName><BotToken>t</BotToken><ChatId>1</ChatId><EnableUser>true</EnableUser>
              <KeepSerieImage>true</KeepSerieImage>
              <ItemAdded>true</ItemAdded><ItemAddedMovies>true</ItemAddedMovies><ItemAddedSeries>false</ItemAddedSeries>
              <ItemDeleted>false</ItemDeleted><ItemDeletedMovies>true</ItemDeletedMovies>
              <SessionStart>true</SessionStart>
              <SessionStartStringMessage>¡{eventArgs.Argument.UserName} &amp; &lt;3!</SessionStartStringMessage>
            </UserConfiguration></UserConfigurations></PluginConfiguration>
            """;
        var config = new PluginConfiguration { ServerUrl = "http://mia" };
        Assert.Equal(1, LegacyImport.Merge(config, LegacyImport.Parse(Xml)));
        Assert.Equal(0, LegacyImport.Merge(config, LegacyImport.Parse(Xml)));
        Assert.Equal(("http://mia", "y"), (config.ServerUrl, config.ServerDisplayUrl));
        Assert.Equal((true, "proxy", 3128), (config.ProxyEnabled, config.ProxyHost, config.ProxyPort));

        var r = Assert.Single(config.Recipients);
        Assert.Equal("11111111222233334444555555555555", r.UserId);
        Assert.True(r.Enabled && r.PreferSeriesImage && !r.Silent);
        Assert.Equal(new[] { "item.added" }, r.Groups);
        Assert.Equal(new[] { "movie.added", "movie.deleted", "session.started" }, r.Events);
        Assert.All(r.Events, k => Assert.NotNull(EventCatalog.Find(k)));
        Assert.Empty(Dispatcher.Targets(config, new Notice("movie.deleted")));
        Assert.Equal("¡ana &amp; &lt;3!", Dispatcher.Text(r, new Notice("session.started").With("user", "ana")));
    }
}
