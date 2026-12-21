using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Wrapped.Core;

/// <summary>Una reproducción de Playback Reporting.</summary>
public sealed record Play(Guid UserId, Guid ItemId, bool IsMovie, string Name, long Seconds, DateTime Date = default);

/// <summary>Un título de la biblioteca. Seconds es 0 en las series; SeriesId solo lo llevan los episodios.</summary>
public sealed record Title(Guid Id, TitleKind Kind, string Name, int? Year, double Seconds, Guid SeriesId, double Rating, IReadOnlyList<string> Genres);

public enum TitleKind
{
    Movie,
    Episode,
    Series,
}

/// <summary>El día que más se vio. Los episodios van sumados en su serie; Episodes es null en las pelis.</summary>
public sealed record BigDay(DateOnly Date, double Hours, IReadOnlyList<(Guid Id, int? Episodes)> Titles);

/// <summary>Lo de una persona. MissedMovies y SeriesForYou salen sin filtrar por permisos, eso lo hace quien conoce la biblioteca.</summary>
public sealed record UserYear(Guid UserId, int Movies, int Series, int Episodes, double Hours, int? Rank, IReadOnlyList<Guid> TopMovies, IReadOnlyList<Guid> TopSeries, IReadOnlyList<Guid> MissedMovies, IReadOnlyList<Guid> SeriesForYou, BigDay? Day);

/// <summary>Cálculo puro, sin Jellyfin ni base de datos.</summary>
public static class WrappedStats
{
    private const double SeenShare = 0.7;
    private const double SeenShareIfMarked = 0.4;

    /// <summary>Para lo popular basta con haberse puesto en serio con ello; lo que ha visto una sola persona no es popular.</summary>
    private const double TriedShare = 0.25;
    private const int PopularViewers = 2;
    private const double UnknownMovieSeconds = 90 * 60;
    private const double UnknownCapSeconds = 6 * 3600;

    /// <summary>La sesión que acaba de madrugada es del día en que empezó la noche.</summary>
    private static readonly TimeSpan DayStarts = TimeSpan.FromHours(5);

    /// <summary>Con menos de una peli no hay día que celebrar, y un título abierto un momento no se menciona.</summary>
    private const double BigDaySeconds = 90 * 60;
    private const double MentionShare = 0.25;

    /// <param name="played">Títulos que Jellyfin tiene como vistos, de cualquier año.</param>
    public static IReadOnlyDictionary<Guid, UserYear> Compute(
        IEnumerable<Play> plays, IReadOnlyCollection<Title> library, IReadOnlySet<(Guid User, Guid Item)> played, IReadOnlyCollection<Guid> users, IReadOnlySet<Guid> excluded)
    {
        var byId = library.ToDictionary(t => t.Id);
        // Al mover o recodificar un fichero Jellyfin le da un id nuevo, y el historial se queda con el viejo: se busca por título.
        var movieByName = new Dictionary<string, Title>(StringComparer.Ordinal);
        foreach (var movie in library.Where(t => t.Kind == TitleKind.Movie))
        {
            movieByName.TryAdd(Normalize(movie.Name), movie);
        }

        var known = users.ToHashSet();
        var seconds = new Dictionary<(Guid User, Guid Item), double>();
        var broken = new HashSet<(Guid, Guid)>();
        var gone = new Dictionary<(Guid User, string Name), double>();
        var hours = new Dictionary<Guid, double>();
        var days = new Dictionary<(Guid User, DateOnly Date), DayTally>();
        foreach (var play in plays.Where(p => known.Contains(p.UserId)))
        {
            if (!byId.TryGetValue(play.ItemId, out var title) && play.IsMovie)
            {
                movieByName.TryGetValue(Normalize(play.Name), out title);
            }

            if (play.Seconds <= 0)
            {
                // Playback Reporting guarda a veces duraciones negativas: hubo reproducción, pero no se sabe cuánta.
                if (title is not null)
                {
                    broken.Add((play.UserId, title.Id));
                }

                continue;
            }

            var cap = title is { Seconds: > 0 } ? title.Seconds * 1.25 : UnknownCapSeconds;
            var watched = Math.Min(play.Seconds, cap);
            hours[play.UserId] = hours.GetValueOrDefault(play.UserId) + watched;
            if (play.Date != default)
            {
                var date = (play.UserId, DateOnly.FromDateTime(play.Date - DayStarts));
                if (!days.TryGetValue(date, out var day))
                {
                    days[date] = day = new DayTally();
                }

                day.Seconds += watched;
                if (title is not null)
                {
                    day.Titles[title.Id] = day.Titles.GetValueOrDefault(title.Id) + watched;
                }
            }

            if (title is not null)
            {
                var key = (play.UserId, title.Id);
                seconds[key] = seconds.GetValueOrDefault(key) + watched;
            }
            else if (play.IsMovie)
            {
                var key = (play.UserId, Normalize(play.Name));
                gone[key] = gone.GetValueOrDefault(key) + watched;
            }
        }

        // La peli que ya no está en la biblioteca cuenta en el número, pero no tiene carátula que enseñar.
        var goneMovies = gone.Where(g => g.Value >= SeenShare * UnknownMovieSeconds).GroupBy(g => g.Key.User).ToDictionary(g => g.Key, g => g.Count());

        var movies = users.ToDictionary(u => u, _ => new HashSet<Guid>());
        var series = users.ToDictionary(u => u, _ => new HashSet<Guid>());
        var triedMovies = users.ToDictionary(u => u, _ => new HashSet<Guid>());
        var triedSeries = users.ToDictionary(u => u, _ => new HashSet<Guid>());
        var episodes = new Dictionary<Guid, int>();
        foreach (var key in seconds.Keys.Union(broken))
        {
            var title = byId[key.Item2];
            var share = seconds.GetValueOrDefault(key) / (title.Seconds > 0 ? title.Seconds : UnknownMovieSeconds);
            var seen = share >= SeenShare || (played.Contains(key) && (share >= SeenShareIfMarked || broken.Contains(key)));
            if (seen || share >= TriedShare)
            {
                if (title.Kind == TitleKind.Movie)
                {
                    triedMovies[key.Item1].Add(title.Id);
                }
                else if (byId.ContainsKey(title.SeriesId))
                {
                    triedSeries[key.Item1].Add(title.SeriesId);
                }
            }

            if (!seen)
            {
                continue;
            }

            if (title.Kind == TitleKind.Movie)
            {
                movies[key.Item1].Add(title.Id);
            }
            else if (title.Kind == TitleKind.Episode)
            {
                episodes[key.Item1] = episodes.GetValueOrDefault(key.Item1) + 1;
                if (byId.ContainsKey(title.SeriesId))
                {
                    series[key.Item1].Add(title.SeriesId);
                }
            }
        }

        var popularMovies = Popular(triedMovies);
        var popularSeries = Popular(triedSeries);
        var everSeries = played.Where(p => byId.TryGetValue(p.Item, out var t) && t.Kind == TitleKind.Episode).Select(p => (p.User, byId[p.Item].SeriesId)).ToHashSet();
        var tastes = new Tastes(library);
        var ranked = users.Where(u => !excluded.Contains(u) && hours.GetValueOrDefault(u) > 0).Select(u => hours[u]).ToList();

        return users.ToDictionary(u => u, u =>
        {
            var h = hours.GetValueOrDefault(u);
            return new UserYear(
                u,
                movies[u].Count + goneMovies.GetValueOrDefault(u),
                series[u].Count,
                episodes.GetValueOrDefault(u),
                h / 3600,
                h > 0 && !excluded.Contains(u) ? ranked.Count(x => x > h) + 1 : null,
                Order(movies[u], popularMovies),
                Order(series[u], popularSeries),
                popularMovies.Keys.Where(i => !movies[u].Contains(i) && !played.Contains((u, i))).OrderBy(i => i, new ByPopularity(popularMovies, byId)).ToList(),
                tastes.SeriesFor(movies[u].Concat(series[u]).Select(i => byId[i]), i => triedSeries[u].Contains(i) || everSeries.Contains((u, i))),
                Biggest(u));
        });

        BigDay? Biggest(Guid user)
        {
            var best = days.Where(d => d.Key.User == user).OrderByDescending(d => d.Value.Seconds).ThenBy(d => d.Key.Date).FirstOrDefault();
            if (best.Value is null || best.Value.Seconds < BigDaySeconds)
            {
                return null;
            }

            var titles = best.Value.Titles
                .Where(t => t.Value >= MentionShare * (byId[t.Key].Seconds > 0 ? byId[t.Key].Seconds : UnknownMovieSeconds))
                .GroupBy(t => byId[t.Key].Kind == TitleKind.Episode && byId.ContainsKey(byId[t.Key].SeriesId) ? byId[t.Key].SeriesId : t.Key)
                .OrderByDescending(g => g.Sum(t => t.Value))
                .Select(g => (g.Key, byId[g.Key].Kind == TitleKind.Series ? g.Count() : (int?)null))
                .ToList();
            return titles.Count == 0 ? null : new BigDay(best.Key.Date, best.Value.Seconds / 3600, titles);
        }

        Dictionary<Guid, int> Popular(Dictionary<Guid, HashSet<Guid>> seen) =>
            seen.Where(s => !excluded.Contains(s.Key)).SelectMany(s => s.Value).GroupBy(i => i).Where(g => g.Count() >= PopularViewers).ToDictionary(g => g.Key, g => g.Count());

        List<Guid> Order(IEnumerable<Guid> ids, Dictionary<Guid, int> popular) => ids.Where(popular.ContainsKey).OrderBy(i => i, new ByPopularity(popular, byId)).ToList();
    }

    public static string Normalize(string? name)
    {
        var text = new StringBuilder();
        foreach (var c in (name ?? string.Empty).Normalize(NormalizationForm.FormKD))
        {
            if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                text.Append(char.ToLowerInvariant(c));
            }
        }

        return text.ToString();
    }

    /// <summary>Compara los géneros de lo visto con los de cada serie. Los raros pesan más que «Drama», que lo lleva media biblioteca.</summary>
    private sealed class Tastes
    {
        private readonly Dictionary<string, double> _weight;
        private readonly List<Title> _series;

        public Tastes(IReadOnlyCollection<Title> library)
        {
            var titles = library.Where(t => t.Kind != TitleKind.Episode).ToList();
            _weight = titles.SelectMany(t => t.Genres.Distinct()).GroupBy(g => g).ToDictionary(g => g.Key, g => Math.Log((1.0 + titles.Count) / g.Count()));
            _series = titles.Where(t => t.Kind == TitleKind.Series && t.Genres.Count > 0).ToList();
        }

        /// <summary>Vacío si no ha visto nada: no hay gustos de los que tirar.</summary>
        public IReadOnlyList<Guid> SeriesFor(IEnumerable<Title> seen, Func<Guid, bool> known)
        {
            var taste = new Dictionary<string, double>();
            foreach (var title in seen)
            {
                foreach (var genre in title.Genres.Distinct())
                {
                    taste[genre] = taste.GetValueOrDefault(genre) + (_weight[genre] * (title.Kind == TitleKind.Series ? 2 : 1));
                }
            }

            return _series.Where(s => !known(s.Id))
                .Select(s => (s.Id, s.Name, Score: Score(s, taste)))
                .Where(s => s.Score > 0)
                .OrderByDescending(s => s.Score).ThenBy(s => s.Name, StringComparer.Ordinal)
                .Select(s => s.Id).ToList();
        }

        /// <summary>Parecido (coseno) matizado por la nota: una de 9 gana a una de 6 igual de afín.</summary>
        private double Score(Title series, Dictionary<string, double> taste)
        {
            var genres = series.Genres.Distinct().ToList();
            var length = Math.Sqrt(genres.Sum(g => _weight[g] * _weight[g]));
            return length > 0 ? genres.Sum(g => taste.GetValueOrDefault(g) * _weight[g]) / length * (0.5 + (series.Rating / 20)) : 0;
        }
    }

    private sealed class DayTally
    {
        public double Seconds { get; set; }

        public Dictionary<Guid, double> Titles { get; } = new();
    }

    /// <summary>Más espectadores primero; a igualdad, mejor nota, y luego por nombre para que no baile.</summary>
    private sealed class ByPopularity(Dictionary<Guid, int> viewers, Dictionary<Guid, Title> titles) : IComparer<Guid>
    {
        public int Compare(Guid x, Guid y)
        {
            var c = viewers.GetValueOrDefault(y).CompareTo(viewers.GetValueOrDefault(x));
            c = c != 0 ? c : titles[y].Rating.CompareTo(titles[x].Rating);
            return c != 0 ? c : string.CompareOrdinal(titles[x].Name, titles[y].Name);
        }
    }
}
