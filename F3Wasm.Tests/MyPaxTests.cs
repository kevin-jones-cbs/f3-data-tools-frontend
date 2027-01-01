using F3Core;
using F3Wasm.Models;
using Xunit;

namespace F3Wasm.Tests;

public class MyPaxTests
{
    private static readonly List<DisplayRow> Rows = new()
    {
        new() { PaxName = "RoBlox", PostCount = 50 },
        new() { PaxName = "Pixar", PostCount = 20 },
        new() { PaxName = "Citation", PostCount = 20 },
        new() { PaxName = "Peacock\n", PostCount = 18 }
    };

    [Fact]
    public void GetStanding_SharesTiedRanksAndFindsNextPaxAbove()
    {
        var mine = MyPax.GetStanding(Rows, "Peacock\n")!;

        Assert.Equal(4, mine.Rank);
        Assert.Equal(3, mine.PostsToPass);
        Assert.Equal(2, mine.NextRank);
        Assert.Equal(2, MyPax.GetStanding(Rows, "Citation")!.Rank);
    }

    [Fact]
    public void GetStanding_HandlesTopPaxAndUnknownName()
    {
        Assert.Null(MyPax.GetStanding(Rows, "RoBlox")!.Next);
        Assert.Null(MyPax.GetStanding(Rows, "Nobody"));
    }

    [Fact]
    public void GetMissingFriends_CountsSharedWorkoutsOnly()
    {
        var day = new DateTime(2026, 12, 1);
        Post At(string pax, int offset, string site) => new() { Pax = pax, Date = day.AddDays(offset), Site = site };
        var posts = new List<Post>
        {
            At("Peacock\n", 0, "Forge"), At("Peacock\n", 1, "Forge"),
            At("Pixar", 0, "Forge"),
            At("Citation", 0, "Forge"), At("Citation", 1, "Forge"),
            At("RoBlox", 0, "Elsewhere")
        };

        var friends = MyPax.GetMissingFriends(Rows, posts, "Peacock\n");

        Assert.Equal(new[] { ("Citation", 2), ("Pixar", 1) }, friends.Select(f => (f.Row.PaxName, f.SharedPosts)));
    }

    [Fact]
    public void FindSavedName_PrefersExactMatchThenIgnoresCaseAndSpaces()
    {
        var rows = new List<DisplayRow> { new() { PaxName = "RoBlox" }, new() { PaxName = "roblox" }, new() { PaxName = "Alias\n" } };

        Assert.Equal("roblox", MyPax.FindSavedName(rows, "roblox"));
        Assert.Equal("Alias\n", MyPax.FindSavedName(rows, "alias"));
        Assert.Null(MyPax.FindSavedName(rows, "Gone Guy"));
    }

    [Fact]
    public void Search_PutsNamesStartingWithTheTextFirst()
    {
        var names = MyPax.Search(Rows, "p").Select(r => r.PaxName);

        Assert.Equal(new[] { "Pixar", "Peacock\n" }, names);
        Assert.Equal("Citation", MyPax.Search(Rows, "ATI").Single().PaxName);
    }
}
