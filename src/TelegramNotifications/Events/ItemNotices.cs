using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.TelegramNotifications.Core;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.TelegramNotifications.Events;

/// <summary>Convierte un elemento de la biblioteca en los campos de un aviso.</summary>
public static class ItemNotices
{
    public static string? Kind(BaseItem item) => item switch
    {
        Movie => "movie",
        Series => "series",
        Season => "season",
        Episode => "episode",
        MusicAlbum => "album",
        Audio => "song",
        Book => "book",
        _ => null,
    };

    public static Notice Create(string key, BaseItem item, string serverUrl)
    {
        var notice = new Notice(key)
            .With("name", item.Name)
            .With("year", item.ProductionYear?.ToString(CultureInfo.InvariantCulture))
            .With("overview", Renderer.Shorten(item.Overview, 400))
            .With("genres", string.Join(", ", item.Genres.Take(3)))
            .With("mediatype", item.MediaType.ToString())
            .With("duration", Duration(item.RunTimeTicks))
            .With("link", string.IsNullOrWhiteSpace(serverUrl)
                ? null
                : $"{serverUrl.TrimEnd('/')}/web/#/details?id={item.Id:N}");
        notice.ImagePath = LocalImage(item);

        switch (item)
        {
            case Episode episode:
                notice.With("series", episode.SeriesName)
                    .With("code", Code(episode.ParentIndexNumber, episode.IndexNumber))
                    .With("season", Number(episode.ParentIndexNumber))
                    .With("episode", Number(episode.IndexNumber));
                var series = episode.Series;
                if (item.Genres.Length == 0 && series is not null)
                {
                    notice.With("genres", string.Join(", ", series.Genres.Take(3)));
                }

                notice.SeriesImagePath = series is null ? null : LocalImage(series);
                break;
            case Season season:
                notice.With("series", season.SeriesName).With("season", Number(season.IndexNumber));
                notice.ImagePath ??= season.Series is null ? null : LocalImage(season.Series);
                break;
            case MusicAlbum album:
                notice.With("artist", album.AlbumArtist);
                break;
            case Audio song:
                notice.With("artist", song.Artists.Count > 0 ? song.Artists[0] : null);
                break;
        }

        return notice;
    }

    /// <summary>Inicio, progreso o parada de una película o un episodio, e inicio o parada de un canal; null si es otra cosa.</summary>
    public static Notice? Playback(string action, PlaybackProgressEventArgs args)
    {
        var kind = args.Item switch
        {
            null => null,
            LiveTvChannel => action == "progress" ? null : "channel",
            _ => Kind(args.Item),
        };
        if (kind is not ("movie" or "episode" or "channel"))
        {
            return null;
        }

        var total = args.Item!.RunTimeTicks;
        var user = args.Users.FirstOrDefault();
        var notice = Create($"{kind}.{action}", args.Item, Plugin.Instance?.Configuration.LinkUrl() ?? string.Empty)
            .With("user", user?.Username)
            .With("device", args.DeviceName)
            .With("client", args.ClientName)
            .With("playmethod", args.Session?.PlayState?.PlayMethod?.ToString())
            .With("progress", action != "play" && total > 0 && args.PlaybackPositionTicks is { } position
                ? $"{Math.Min(100, position * 100 / total.Value)}% watched"
                : null);
        notice.ActorUserId = user?.Id ?? Guid.Empty;
        return notice;
    }

    public static string? Code(int? season, int? episode) =>
        season is null || episode is null ? null : $"S{season:00}E{episode:00}";

    private static string? Duration(long? ticks) =>
        ticks is null or <= 0 ? null : TimeSpan.FromTicks(ticks.Value).ToString("h\\:mm\\:ss", CultureInfo.InvariantCulture);

    private static string? Number(int? n) => n?.ToString("00", CultureInfo.InvariantCulture);

    private static string? LocalImage(BaseItem item)
    {
        var image = item.GetImageInfo(ImageType.Primary, 0);
        return image is { IsLocalFile: true } ? image.Path : null;
    }
}
