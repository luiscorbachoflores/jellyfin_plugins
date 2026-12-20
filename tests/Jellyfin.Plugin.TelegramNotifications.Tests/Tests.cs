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
    public void Wanted_GeneralList_FreeRein_AndOwnList()
    {
        Guid ana = Guid.NewGuid(), blas = Guid.NewGuid(), eva = Guid.NewGuid();
        var config = new PluginConfiguration
        {
            Events = new[] { "movie.play", "user.locked", "movie.added", "activity" },
            ExcludedUserIds = new[] { blas.ToString("N") },
            UserRules = new[] { new UserRule { UserId = eva.ToString("D"), Events = new[] { "auth.ok" } } },
        };
        bool Wanted(string key, Guid actor) => Dispatcher.Wanted(config, new Notice(key) { ActorUserId = actor });

        Assert.True(Wanted("movie.play", ana));
        Assert.False(Wanted("auth.ok", ana));
        Assert.True(Wanted("movie.play", Guid.NewGuid()));  // uno nuevo entra solo
        Assert.False(Wanted("movie.play", blas));
        Assert.False(Wanted("activity", blas));
        Assert.True(Wanted("user.locked", blas));  // la seguridad no entiende de carta blanca
        Assert.False(Wanted("movie.play", eva));
        Assert.True(Wanted("auth.ok", eva));
        Assert.True(Wanted("user.locked", eva));
        Assert.True(Wanted("movie.added", Guid.Empty));
    }

    [Fact]
    public void Upgrade_KeepsTheBotThatWorked()
    {
        var config = new PluginConfiguration
        {
            Recipients = new[]
            {
                new Recipient { Name = "sin bot", Events = new[] { "server.started" } },
                new Recipient { Name = "apagado", BotToken = "a", ChatId = "1", Enabled = false },
                new Recipient
                {
                    Name = "bueno", UserId = "u", BotToken = "b", ChatId = "2", Silent = true, SkipOwnActivity = true,
                    Groups = new[] { "item.added", "playback.stop", "plugin.activity" },
                    Events = new[] { "movie.added", "movie.deleted", "movie.play", "movie.stop", "watchlist.added", "auth.ok" },
                    Templates = new[] { new TemplateOverride { Key = "auth.ok", Text = "x" } },
                },
            },
        };
        Assert.True(config.Upgrade());
        Assert.Equal(("b", "2", true, true), (config.BotToken, config.ChatId, config.Silent, config.Enabled));
        Assert.Equal(new[] { "movie.added", "movie.stop", "watchlist.added", "auth.ok" }, config.Events);
        Assert.Equal(new[] { "u" }, config.ExcludedUserIds);
        Assert.Single(config.Templates);
        Assert.Empty(config.Recipients);
        Assert.False(config.Upgrade());
    }

    [Fact]
    public void Text_UsesOwnTemplate()
    {
        var notice = new Notice("user.created").With("user", "ana");
        var own = new PluginConfiguration { Templates = new[] { new TemplateOverride { Key = "user.created", Text = "Hola {user}" } } };
        Assert.Equal("Hola ana", Dispatcher.Text(own, notice));
        Assert.Equal("👤 User created: <b>ana</b>", Dispatcher.Text(new PluginConfiguration(), notice));
    }

    [Fact]
    public void Samples_FillEveryFieldOfEveryDefaultText()
    {
        foreach (var e in EventCatalog.All)
        {
            var used = System.Text.RegularExpressions.Regex.Matches(e.Template, "{([a-z]+)}").Select(m => m.Groups[1].Value).Distinct().ToList();
            var missing = used.Except(Samples.Fields(e.Key));
            Assert.True(!missing.Except(new[] { "series", "code" }).Any(), e.Key + ": " + string.Join(",", missing));
            Assert.NotEmpty(Renderer.Render(e.Template, Samples.For(e.Key).Fields));
        }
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
            Dispatcher.Text(new PluginConfiguration(), new Notice("review.added").With("user", "Someone").With("name", "Dune").With("text", "")));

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
        Assert.DoesNotContain("task.completed", EventCatalog.Defaults());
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
        Assert.True(LegacyImport.Merge(config, LegacyImport.Parse(Xml)));
        Assert.Equal(("http://mia", "y"), (config.ServerUrl, config.ServerDisplayUrl));
        Assert.Equal((true, "proxy", 3128), (config.ProxyEnabled, config.ProxyHost, config.ProxyPort));
        Assert.Equal(("t", "1"), (config.BotToken, config.ChatId));
        Assert.True(config.Enabled && config.PreferSeriesImage && !config.Silent);
        Assert.Contains("movie.added", config.Events);
        Assert.Contains("session.started", config.Events);
        Assert.Contains("watchlist.added", config.Events);  // no existía allí: como en una instalación nueva
        Assert.DoesNotContain("movie.deleted", config.Events);  // su casilla principal estaba quitada
        Assert.DoesNotContain("series.added", config.Events);
        Assert.Equal("¡ana &amp; &lt;3!", Dispatcher.Text(config, new Notice("session.started").With("user", "ana")));

        config.BotToken = "el mio";
        config.Events = new[] { "auth.ok" };
        Assert.False(LegacyImport.Merge(config, LegacyImport.Parse(Xml)));
        Assert.Equal(("el mio", "auth.ok"), (config.BotToken, Assert.Single(config.Events)));
    }
}
