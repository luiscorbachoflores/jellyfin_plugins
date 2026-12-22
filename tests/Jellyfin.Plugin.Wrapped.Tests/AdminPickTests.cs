using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Wrapped.Core;
using Xunit;

namespace Jellyfin.Plugin.Wrapped.Tests;

public class AdminPickTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();
    private static readonly IReadOnlyList<Guid> List = new[] { A, B, C };

    [Fact]
    public void FirstOneNotSeen()
    {
        Assert.Equal(A, AdminPick.Choose(List, _ => false, Guid.NewGuid()));
        Assert.Equal(C, AdminPick.Choose(List, id => id != C, Guid.NewGuid()));
    }

    [Fact]
    public void SeenThemAllGetsOneOfTheListAlwaysTheSame()
    {
        var user = Guid.NewGuid();
        var first = AdminPick.Choose(List, _ => true, user);
        Assert.Contains(first!.Value, List);
        Assert.Equal(first, AdminPick.Choose(List, _ => true, user));
    }

    [Fact]
    public void SeenThemAllSpreadsAcrossPeople()
    {
        var picks = Enumerable.Range(0, 60).Select(_ => AdminPick.Choose(List, _ => true, Guid.NewGuid())).Distinct().Count();
        Assert.True(picks > 1);
    }

    [Fact]
    public void EmptyListNothing() => Assert.Null(AdminPick.Choose(Array.Empty<Guid>(), _ => false, Guid.NewGuid()));
}
