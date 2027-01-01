using F3Core;
using F3Wasm.Models;
using Microsoft.JSInterop;

namespace F3Wasm.Pages
{
    // "Which PAX are you?": the choice is saved in this browser only, once per region.
    public partial class Data
    {
        private const int NearMeRows = 4;

        private List<DisplayRow> allTimeRows = new();
        private string? myName;
        private bool askWhoIAm;
        private bool showMyPaxPicker;
        private bool nearMe;
        private MyStanding? myAllTime;
        private MyStanding? myStanding;
        private List<MissingFriend> myMissingFriends = new();
        private (string Title, string Detail) myStatus;

        private string MyStorageKey => $"f3-me-{RegionInfo.QueryStringValue}";

        private async Task LoadMyPaxAsync()
        {
            allTimeRows = currentRows.Where(r => !string.IsNullOrWhiteSpace(r.PaxName)).ToList();
            if (IsEmbed) return;

            string? saved = null;
            try { saved = await JSRuntime.InvokeAsync<string?>("localStorage.getItem", MyStorageKey); }
            catch (JSException) { } // Browsers with storage turned off just get asked each visit.

            // An empty value means they tapped "Not now". A name no longer in the data gets asked again.
            myName = string.IsNullOrEmpty(saved) ? null : MyPax.FindSavedName(allTimeRows, saved);
            askWhoIAm = myName == null && saved != "";
            RefreshMyStats();
        }

        private async Task SaveMyPaxAsync(string? name)
        {
            myName = string.IsNullOrEmpty(name) ? null : name;
            askWhoIAm = name == null;
            showMyPaxPicker = false;
            nearMe = false;
            RefreshMyStats();

            try
            {
                if (name == null) await JSRuntime.InvokeVoidAsync("localStorage.removeItem", MyStorageKey);
                else await JSRuntime.InvokeVoidAsync("localStorage.setItem", MyStorageKey, name);
            }
            catch (JSException) { } // Storage is off: the choice still works for this visit.
        }

        // Call after the name, the view or its rows change.
        private void RefreshMyStats()
        {
            myAllTime = myName == null ? null : MyPax.GetStanding(allTimeRows, myName);
            myStanding = myName == null ? null : MyPax.GetStanding(currentRows, myName);
            if (myName == null || allData == null) return;

            if (currentView == OverallView.Kotter)
                myMissingFriends = MyPax.GetMissingFriends(currentRows, allData.Posts, myName);

            myStatus = currentView switch
            {
                OverallView.QKotter => GetMyQStatus(),
                OverallView.QSource => myStanding == null
                    ? ("No Q Source posts yet", "Your first one puts you on this list")
                    : ($"{MyPax.Count(myStanding.Row.PostCount, "Q Source post")}, {MyPax.Count(myStanding.Row.QCount, "Q")}", $"#{myStanding.Rank} of {currentRows.Count:N0} in Q Source"),
                OverallView.AoList => GetMyAoStatus(),
                _ => default
            };
        }

        private (string, string) GetMyQStatus()
        {
            var lastQ = allData.Posts.Where(p => p.IsQ && p.Pax == myName).Select(p => (DateTime?)p.Date).Max();
            var qCount = myAllTime?.Row.QCount ?? 0;
            if (lastQ == null)
                return qCount == 0 ? ("You haven't led a Q yet", "Your VQ is waiting") : ("No recent Q on record", $"{MyPax.Count(qCount, "Q")} in all");

            var days = (DateTime.Now - lastQ.Value).Days;
            var title = days <= 0 ? "You led a Q today" : $"{MyPax.Count(days, "day")} since your last Q";
            return (title, $"Last Q {lastQ:M/d/yy}, {MyPax.Count(qCount, "Q")} in all");
        }

        private (string, string) GetMyAoStatus()
        {
            if (myStanding == null) return ("No AOs yet this month", "One post gets you started");

            var today = DateTime.Now;
            var sites = allData.Posts
                .Where(p => p.Date.Year == today.Year && p.Date.Month == today.Month && p.Pax == myName)
                .Select(p => p.Site).Distinct().OrderBy(s => s);
            return ($"{MyPax.Count(myStanding.Row.AoPosts, "AO")} this month, {myStanding.Row.AoPercent:0}% coverage", $"You hit {string.Join(", ", sites)}");
        }

        private async Task ToggleNearMe()
        {
            nearMe = !nearMe;
            await OnCustomFilterValueChanged(string.Empty);
        }

        private bool IsMe(DisplayRow row) => row.PaxName == myName;

        // On the leaderboard, tied PAX share a rank so the list agrees with the card and the PAX details.
        private int GetMobileRank(DisplayRow row, int index) =>
            IsLeaderboardView && mobileSort == "posts" && mobileSortDescending
                ? MyPax.RankByPosts(currentRows, row.PostCount)
                : index + 1;
    }
}
