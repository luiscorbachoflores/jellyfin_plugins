using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Jellyfin.Data.Enums;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Data.Sqlite;

namespace Jellyfin.Plugin.Wrapped.Core;

/// <summary>Junta el historial de Playback Reporting (solo lectura) con la biblioteca. Calcula a todos de una vez y lo guarda un rato.</summary>
public class WrappedService
{
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(15);

    private readonly string _database;
    private readonly ILibraryManager _library;
    private readonly IUserManager _users;
    private readonly object _lock = new();
    private IReadOnlyDictionary<Guid, UserYear>? _years;
    private string _key = string.Empty;
    private DateTime _computed;

    public WrappedService(IApplicationPaths paths, ILibraryManager library, IUserManager users)
    {
        _database = Path.Combine(paths.DataPath, "playback_reporting.db");
        _library = library;
        _users = users;
    }

    public bool HasHistory => File.Exists(_database);

    public IReadOnlyDictionary<Guid, UserYear> Get(int year, IReadOnlyCollection<string> excludedIds)
    {
        var excluded = excludedIds.Select(i => Guid.TryParse(i, out var g) ? g : Guid.Empty).ToHashSet();
        var key = year + "|" + string.Join(',', excluded.Order());
        lock (_lock)
        {
            if (_years is null || key != _key || DateTime.UtcNow - _computed > Fresh)
            {
                _years = Compute(year, excluded);
                _key = key;
                _computed = DateTime.UtcNow;
            }

            return _years;
        }
    }

    private IReadOnlyDictionary<Guid, UserYear> Compute(int year, HashSet<Guid> excluded)
    {
        var library = _library.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.Episode },
            IsVirtualItem = false,
            Recursive = true,
        }).Select(ToTitle).DistinctBy(t => t.Id).ToList();

        var users = _users.GetUsersIds().ToList();
        var played = new HashSet<(Guid, Guid)>();
        foreach (var id in users)
        {
            if (_users.GetUserById(id) is { } user)
            {
                played.UnionWith(_library.GetItemIds(new InternalItemsQuery(user)
                {
                    IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Episode },
                    IsPlayed = true,
                    Recursive = true,
                }).Select(item => (id, item)));
            }
        }

        return WrappedStats.Compute(ReadPlays(year), library, played, users, excluded);
    }

    private static Title ToTitle(BaseItem item) => new(
        item.Id,
        item is Series ? TitleKind.Series : item is Episode ? TitleKind.Episode : TitleKind.Movie,
        item.Name ?? string.Empty,
        item.ProductionYear,
        (item.RunTimeTicks ?? 0) / (double)TimeSpan.TicksPerSecond,
        (item as Episode)?.SeriesId ?? Guid.Empty,
        item.CommunityRating ?? 0,
        item.Genres ?? Array.Empty<string>());

    private List<Play> ReadPlays(int year)
    {
        var plays = new List<Play>();
        if (!HasHistory)
        {
            return plays;
        }

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _database, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT UserId, ItemId, ItemType, ItemName, PlayDuration, CAST(DateCreated AS TEXT) FROM PlaybackActivity WHERE ItemType IN ('Movie', 'Episode') AND DateCreated >= $from AND DateCreated < $to";
        // La fecha entera: la columna es NUMERIC para SQLite y un «2026» suelto se compararía como número, dejando pasar todo.
        command.Parameters.AddWithValue("$from", year.ToString("D4", CultureInfo.InvariantCulture) + "-01-01");
        command.Parameters.AddWithValue("$to", (year + 1).ToString("D4", CultureInfo.InvariantCulture) + "-01-01");
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (Guid.TryParse(reader[0] as string, out var user) && Guid.TryParse(reader[1] as string, out var item))
            {
                plays.Add(new Play(user, item, reader.GetString(2) == "Movie", reader[3] as string ?? string.Empty, reader[4] as long? ?? 0,
                    DateTime.TryParse(reader[5] as string, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : default));
            }
        }

        return plays;
    }
}
