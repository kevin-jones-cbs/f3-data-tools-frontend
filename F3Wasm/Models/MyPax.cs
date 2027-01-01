using F3Core;

namespace F3Wasm.Models;

/// <summary>Where one PAX stands in a list, and who is next above them.</summary>
public record MyStanding(DisplayRow Row, int Rank, DisplayRow? Next, int NextRank)
{
    public int PostsToPass => Next == null ? 0 : Next.PostCount - Row.PostCount + 1;
}

public record MissingFriend(DisplayRow Row, int SharedPosts);

public static class MyPax
{
    /// <summary>"FiA" for the women's regions, "F3" for the rest. Their display names say which.</summary>
    public static string OrgName(string regionName) => regionName.Contains("FiA") ? "FiA" : "F3";

    /// <summary>Finds a saved name's row. Prefers an exact match, since "RoBlox" and "roblox" can be separate rows.</summary>
    public static string? FindSavedName(List<DisplayRow> rows, string saved) =>
        (rows.FirstOrDefault(r => r.PaxName == saved)
            ?? rows.FirstOrDefault(r => string.Equals(r.PaxName.Trim(), saved.Trim(), StringComparison.OrdinalIgnoreCase)))?.PaxName;

    public static int RankByPosts(IEnumerable<DisplayRow> rows, int postCount) =>
        rows.Count(r => r.PostCount > postCount) + 1;

    public static MyStanding? GetStanding(List<DisplayRow> rows, string name)
    {
        var mine = rows.FirstOrDefault(r => r.PaxName == name);
        if (mine == null) return null;

        var next = rows.Where(r => r.PostCount > mine.PostCount).MinBy(r => r.PostCount);
        return new MyStanding(mine, RankByPosts(rows, mine.PostCount), next,
            next == null ? 0 : RankByPosts(rows, next.PostCount));
    }

    /// <summary>The PAX in <paramref name="missingRows"/> who shared the most workouts with this PAX.</summary>
    public static List<MissingFriend> GetMissingFriends(List<DisplayRow> missingRows, List<Post> allPosts, string name, int count = 3)
    {
        var myWorkouts = allPosts.Where(p => p.Pax == name).Select(p => (p.Date, p.Site)).ToHashSet();
        var shared = allPosts.Where(p => myWorkouts.Contains((p.Date, p.Site)))
            .GroupBy(p => p.Pax)
            .ToDictionary(g => g.Key, g => g.Select(p => (p.Date, p.Site)).Distinct().Count());

        return missingRows
            .Where(r => r.PaxName != name && shared.ContainsKey(r.PaxName))
            .Select(r => new MissingFriend(r, shared[r.PaxName]))
            .OrderByDescending(f => f.SharedPosts)
            .Take(count)
            .ToList();
    }

    /// <summary>Names containing the search text, with names that start with it first.</summary>
    public static List<DisplayRow> Search(List<DisplayRow> rows, string? text, int count = 6)
    {
        var query = text?.Trim() ?? "";
        return rows.Where(r => r.PaxName.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.PaxName.Trim().StartsWith(query, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(r => r.PostCount)
            .Take(count)
            .ToList();
    }

    public static string Count(int n, string word) => $"{n:N0} {word}{(n == 1 ? "" : "s")}";
}
