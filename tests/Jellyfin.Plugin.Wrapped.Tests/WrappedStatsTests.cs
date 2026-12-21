using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Wrapped.Core;
using Xunit;

namespace Jellyfin.Plugin.Wrapped.Tests;

public class WrappedStatsTests
{
    private static readonly Guid Ana = G(1), Leo = G(2), Eva = G(3), Tele = G(4);
    private static readonly Title Alien = new(G(10), TitleKind.Movie, "Alien", 1979, 6000, Guid.Empty, 8, new[] { "Terror", "Drama" });
    private static readonly Title Dune = new(G(11), TitleKind.Movie, "Dune: Parte Dos", 2024, 6000, Guid.Empty, 9, new[] { "Drama" });
    private static readonly Title From = new(G(20), TitleKind.Series, "From", 2022, 0, Guid.Empty, 7, new[] { "Terror" });
    private static readonly Title From1 = new(G(21), TitleKind.Episode, "Uno", 2022, 3000, G(20), 7, Array.Empty<string>());
    private static readonly Title Dark = new(G(30), TitleKind.Series, "Dark", 2017, 0, Guid.Empty, 9, new[] { "Crimen", "Drama" });
    private static readonly Title Dark1 = new(G(31), TitleKind.Episode, "Uno", 2017, 3000, G(30), 9, Array.Empty<string>());

    private static Guid G(int n) => new(n, 0, 0, new byte[8]);

    private static Play P(Guid user, Title t, long seconds) => new(user, t.Id, t.Kind == TitleKind.Movie, t.Name, seconds);

    private static IReadOnlyDictionary<Guid, UserYear> Run(Play[] plays, (Guid, Guid)[]? played = null, Guid[]? excluded = null) =>
        WrappedStats.Compute(plays, new[] { Alien, Dune, From, From1, Dark, Dark1 }, (played ?? Array.Empty<(Guid, Guid)>()).ToHashSet(), new[] { Ana, Leo, Eva, Tele }, (excluded ?? Array.Empty<Guid>()).ToHashSet());

    [Fact]
    public void CuentaLoVistoCasiEnteroAunqueSeaATrozos()
    {
        var r = Run(new[] { P(Ana, Alien, 3000), P(Ana, Alien, 1500), P(Ana, Dune, 1000), P(Leo, Alien, 6000) });
        Assert.Equal(1, r[Ana].Movies);
        Assert.Equal(new[] { Alien.Id }, r[Ana].TopMovies);
    }

    [Fact]
    public void MarcarComoVistoSinReproducirNoCuentaPeroTampocoSaleComoPendiente()
    {
        var r = Run(new[] { P(Leo, Alien, 6000), P(Tele, Alien, 6000) }, new[] { (Ana, Alien.Id) });
        Assert.Equal(0, r[Ana].Movies);
        Assert.Null(r[Ana].Rank);
        Assert.Empty(r[Ana].MissedMovies);
        Assert.Equal(new[] { Alien.Id }, r[Eva].MissedMovies);
    }

    [Fact]
    public void LaPeliConIdNuevoSeEncuentraPorTitulo()
    {
        var r = Run(new[] { new Play(Ana, G(99), true, "DUNE parte dos", 6000), P(Leo, Dune, 6000) });
        Assert.Equal(1, r[Ana].Movies);
        Assert.Equal(new[] { Dune.Id }, r[Ana].TopMovies);
    }

    [Fact]
    public void LaPeliBorradaCuentaUnaVezYNoSeEnsena()
    {
        var gone = new Play(Ana, G(98), true, "Ya no está", 5000);
        var r = Run(new[] { gone, gone with { ItemId = G(97) } });
        Assert.Equal(1, r[Ana].Movies);
        Assert.Empty(r[Ana].TopMovies);
    }

    [Fact]
    public void LasDuracionesCorruptasNoSumanHorasYSoloCuentanSiEstaMarcada()
    {
        var plays = new[] { P(Ana, Alien, int.MinValue), P(Leo, Alien, int.MinValue), P(Leo, Dune, long.MaxValue / 4), P(Eva, Dune, 6000) };
        var r = Run(plays, new[] { (Ana, Alien.Id) });
        Assert.Equal((1, 0d), (r[Ana].Movies, r[Ana].Hours));
        Assert.Equal(new[] { Dune.Id }, r[Leo].TopMovies);
        Assert.Equal(7500 / 3600d, r[Leo].Hours, 5);
    }

    [Fact]
    public void ElPuestoSaleDeLasHorasConEmpatesYSinLosExcluidos()
    {
        var r = Run(new[] { P(Tele, Alien, 7000), P(Ana, Alien, 6000), P(Leo, Dune, 6000), P(Eva, From1, 100) }, null, new[] { Tele });
        Assert.Equal(new int?[] { 1, 1, 3, null }, new[] { Ana, Leo, Eva, Tele }.Select(u => r[u].Rank));
    }

    [Fact]
    public void LoPopularNecesitaDosPersonasYVaPorEspectadoresYLuegoPorNota()
    {
        var r = Run(new[] { P(Ana, Alien, 6000), P(Leo, Alien, 6000), P(Leo, Dune, 6000), P(Ana, Dune, 2000), P(Leo, From1, 3000), P(Leo, Dark1, 3000), P(Ana, Dark1, 3000) });
        Assert.Equal(new[] { Dune.Id, Alien.Id }, r[Eva].MissedMovies);
        Assert.Equal(new[] { Dark.Id }, r[Leo].TopSeries);
        Assert.Equal((2, 2), (r[Leo].Series, r[Leo].Episodes));
    }

    [Fact]
    public void RecomiendaPorGenerosLoQueNoHaEmpezadoNunca()
    {
        var r = Run(new[] { P(Ana, Alien, 6000), P(Leo, Alien, 6000), P(Eva, Dune, 6000) }, new[] { (Leo, From1.Id) });
        Assert.Equal(new[] { From.Id, Dark.Id }, r[Ana].SeriesForYou);
        Assert.Equal(new[] { Dark.Id }, r[Leo].SeriesForYou);
        Assert.Equal(new[] { Dark.Id }, r[Eva].SeriesForYou);
        Assert.Empty(r[Tele].SeriesForYou);
    }

    [Fact]
    public void ElDiaQueMasVioSumaLaMadrugadaYAgrupaLosEpisodios()
    {
        var night = new DateTime(2026, 11, 9, 23, 0, 0);
        var r = Run(new[]
        {
            P(Ana, Alien, 5000) with { Date = night }, P(Ana, Dark1, 3000) with { Date = night.AddHours(3) },
            P(Ana, From1, 100) with { Date = night }, P(Ana, Dune, 6000) with { Date = night.AddDays(3) },
            P(Leo, From1, 3000) with { Date = night },
        });
        Assert.Equal(new DateOnly(2026, 11, 9), r[Ana].Day!.Date);
        Assert.Equal(8100 / 3600d, r[Ana].Day!.Hours, 5);
        Assert.Equal(new (Guid, int?)[] { (Alien.Id, null), (Dark.Id, 1) }, r[Ana].Day!.Titles);
        Assert.Null(r[Leo].Day);
    }
}
