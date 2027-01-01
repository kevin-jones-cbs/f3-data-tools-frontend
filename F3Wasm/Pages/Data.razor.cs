using Blazorise;
using Blazorise.DataGrid;
using F3Core;
using F3Core.Regions;
using F3Wasm.Data;
using F3Wasm.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Text;
using System.Web;

namespace F3Wasm.Pages
{
    public partial class Data
    {
        [Parameter]
        public string Region { get; set; }

        [Inject]
        private IJSRuntime JSRuntime { get; set; }

        public Region RegionInfo { get; set; }
        public bool IsEmbed { get; set; }

        public AllData allData { get; set; }
        public DateTime? firstNonHistoricalDate { get; set; } // for regions with historical data, this is the first date available for processing
        public OverallView currentView { get; set; }
        private DataGrid<DisplayRow> dataGrid;
        public List<DisplayRow> currentRows { get; set; }
        public DateTime lastUpdatedDate { get; set; }
        public bool showPaxModal { get; set; }
        public bool showAoChallengeModal { get; set; }
        public Pax selectedPax { get; set; }
        public DisplayRow selectedRow { get; set; }
        public int? selectedRank { get; set; }
        public List<Post> selectedPaxPosts { get; set; }
        public List<Post> selectedPaxQSourcePosts { get; set; }
        public HistoricalData selectedPaxHistoricalData { get; set; }

        Dropdown yearDropdown;
        Dropdown monthDropdown;
        public List<int> validYears { get; set; }
        public List<string> validMonths { get; set; } = new List<string> { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        public int currentYear { get; set; }
        public string currentMonth { get; set; }

        public List<WorkoutDay> allPossibleWorkoutDays { get; set; }
        private string customFilterValue;
        private string mobileSort = "posts";
        private bool mobileSortDescending = true;
        private int mobileRowsVisible = 50;

        public bool loading { get; set; }
        public bool loadingFullData { get; set; }
        private bool fullDataLoaded { get; set; }

        // Don't show the modal for these PAX
        private static List<string> OptedOutPax = new List<string>();


        protected override async Task OnInitializedAsync()
        {
            RegionInfo = await LambdaHelper.GetRegionAsync(Http, Region);
            if (RegionInfo == null)
            {
                throw new Exception("Invalid Region");
            }

            // Get IsEmbed from the query string
            var uri = new Uri(NavigationManager.Uri);
            var hasIsEmbedParam = HttpUtility.ParseQueryString(uri.Query).AllKeys.Contains("IsEmbed");

            if (hasIsEmbedParam)
            {
                var isEmbedParam = HttpUtility.ParseQueryString(uri.Query)["IsEmbed"];
                bool.TryParse(isEmbedParam, out var isEmbed);
                IsEmbed = isEmbed;
            }

            // Fast initial load - get cached InitialView with metadata
            loading = true;
            currentView = OverallView.AllTime;
            ResetMobileResults();
            var initialViewData = await LambdaHelper.GetInitialViewAsync(Http, Region);

            // Extract data from InitialViewData
            currentRows = initialViewData.CurrentRows;
            validYears = initialViewData.ValidYears;
            validMonths = initialViewData.ValidMonths;
            lastUpdatedDate = initialViewData.LastUpdatedDate;
            firstNonHistoricalDate = initialViewData.FirstNonHistoricalDate;
            await LoadMyPaxAsync();

            loading = false;
        }

        private async Task LoadFullDataAsync()
        {
            if (fullDataLoaded)
            {
                return;
            }

            allData = await LambdaHelper.GetAllDataAsync(Http, Region);

            // Remove legacy UPDATE post if present
            var lastUpdateItem = allData.Posts.FirstOrDefault(x => x.Site == "UPDATE");
            if (lastUpdateItem != null)
            {
                allData.Posts.Remove(lastUpdateItem);
            }

            allPossibleWorkoutDays = GetCurrentPossibleWorkoutDays(allData.Posts);

            fullDataLoaded = true;
        }

        private async Task EnsureFullDataLoadedAsync()
        {
            if (!fullDataLoaded)
            {
                loadingFullData = true;
                await LoadFullDataAsync();
                loadingFullData = false;
            }
        }

        public static List<DisplayRow> SetCurrentRows(
            List<Post> posts,
            DateTime? firstDay,
            DateTime lastDay,
            bool combineWithHistorical,
            List<WorkoutDay> allPossibleWorkoutDays,
            Region regionInfo,
            AllData allData,
            OverallView currentView,
            Func<List<Post>, int?> getCalDaysTo100Func)
        {
            var currentUniqueWorkoutDayCount = -1;
            if (firstDay != null)
            {
                currentUniqueWorkoutDayCount = allPossibleWorkoutDays.Where(x => x.Date >= firstDay && x.Date <= lastDay).Count();
            }

            // Group the posts by pax name
            var paxPosts = posts.GroupBy(p => p.Pax).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Date).ToList());
            var workoutDayIndexes = StreakHelpers.BuildWorkoutDayIndexes(allPossibleWorkoutDays);
            var rows = new List<DisplayRow>();

            // Add the pax to the display
            foreach (var pax in paxPosts)
            {
                var historicalPosts = 0;
                var historicalQs = 0;
                var historicalFirstDate = (DateTime?)null;

                if (regionInfo.HasHistoricalData && combineWithHistorical)
                {
                    var matchingHistoricalPost = allData.HistoricalData.FirstOrDefault(x => x.PaxName == pax.Key);
                    if (matchingHistoricalPost != null)
                    {
                        historicalPosts = matchingHistoricalPost.PostCount;
                        historicalQs = matchingHistoricalPost.QCount;
                        historicalFirstDate = matchingHistoricalPost.FirstPost;
                    }
                }

                var paxPostsWithData = pax.Value.Count;

                var row = new DisplayRow
                {
                    PaxName = pax.Key,
                    PostCount = paxPostsWithData + historicalPosts,
                };

                var paxFirstDate = pax.Value.Min(p => p.Date);

                if (firstDay == null)
                {
                    currentUniqueWorkoutDayCount = allPossibleWorkoutDays.Where(x => x.Date >= paxFirstDate).Count();
                }

                if (paxFirstDate != DateTime.MinValue)
                {
                    row.FirstPost = historicalFirstDate ?? paxFirstDate;
                    row.PostPercent = (double)paxPostsWithData / (double)currentUniqueWorkoutDayCount * 100;
                }

                // Get the Q count
                row.QCount = pax.Value.Where(p => p.IsQ).Count() + historicalQs;

                (var streak, var streakStart) = StreakHelpers.CalculateStreak(pax.Value, regionInfo, workoutDayIndexes);
                row.Streak = streak;

                row.QRatio = row.QCount == 0 ? 0 : (double)row.QCount / row.PostCount * 100;

                if (regionInfo.HasExtraActivity)
                {
                    row.ExtraActivityCount = pax.Value.Count(p => p.ExtraActivity);
                }

                // Kotter
                if (currentView == OverallView.Kotter)
                {
                    row.LastPost = pax.Value.Max(p => p.Date);
                    row.KotterDays = (DateTime.Now - row.LastPost.Value).Days;
                }

                // Q Kotter
                if (currentView == OverallView.QKotter)
                {
                    row.LastPost = pax.Value.Max(p => p.Date);
                    row.LastQ = pax.Value.Where(x => x.IsQ).Max(p => p.Date);
                    row.KotterDays = (DateTime.Now - row.LastQ.Value).Days;
                }

                // Ao Challenge. Find the number of unique aos for this pax, for this month
                if (currentView == OverallView.AoChallenge || currentView == OverallView.AoList)
                {
                    row.AoPosts = pax.Value.GroupBy(p => p.Site).Select(g => g.Key).Count();
                    row.AoPercent = (double)row.AoPosts / allData.Aos.Count * 100;
                }

                if (currentView == OverallView.AllTime)
                {
                    row.CurrentStreak = StreakHelpers.CalculateCurrentStreak(pax.Value, workoutDayIndexes, DateTime.Today);
                    row.CalendarDaysTo100 = getCalDaysTo100Func(pax.Value);
                }

                rows.Add(row);
            }

            DataHelper.ApplyRecentActivity(rows, allData.Posts, DateTime.Today);

            if (currentView == OverallView.Kotter || currentView == OverallView.QKotter)
            {
                rows = rows.OrderBy(r => r.KotterDays).ToList();
            }
            else if (currentView == OverallView.AoChallenge || currentView == OverallView.AoList)
            {
                rows = rows.OrderByDescending(r => r.AoPosts).ToList();
            }
            else
            {
                rows = rows.OrderByDescending(r => r.PostCount).ToList();
            }

            return rows;
        }

        public int? GetCalDaysTo100(List<Post> selectedPaxPosts)
        {
            // Get the 100th post for the selected pax
            var pax100thPost = selectedPaxPosts.OrderBy(x => x.Date).Skip(99).FirstOrDefault();
            var notYet = false;
            if (pax100thPost == null)
            {
                // No 100 yet, so just count today
                pax100thPost = new Post() { Date = DateTime.Now };
                notYet = true;
            }

            var pax1stPost = selectedPaxPosts.FirstOrDefault();

            // Get the number of days between their first post and 100th post
            var days = (pax100thPost.Date - pax1stPost.Date).Days;

            // Get the number of days since their first post
            return notYet ? 9999 : days;
        }

        public static List<WorkoutDay> GetCurrentPossibleWorkoutDays(List<Post> posts)
        {
            var currentUniqueWorkoutDays = new List<WorkoutDay>();
            foreach (var post in posts)
            {
                DateTime postDateWithoutTime = post.Date.Date;
                //bool isEvening = post.Site.Contains("moon", StringComparison.OrdinalIgnoreCase);
                var key = $"{postDateWithoutTime.ToShortDateString()}";

                // Check if the day and isEvening is already in the list
                if (currentUniqueWorkoutDays.Any(x => x.Date == postDateWithoutTime))
                {
                    continue;
                }

                currentUniqueWorkoutDays.Add(new WorkoutDay() { Date = postDateWithoutTime });
            }

            return currentUniqueWorkoutDays;
        }

        #region Show AllTime, Years, Month, etc.
        private async Task ShowAllTime()
        {
            // For AllTime view, we can use the cached version if available
            // But if full data is loaded, recalculate for accuracy
            if (!fullDataLoaded)
            {
                // Use the pre-loaded cached data that's already displayed
                await RefreshDropdowns();
                return;
            }

            await Task.Delay(1);
            loading = true;
            currentView = OverallView.AllTime;
            ResetMobileResults();
            currentRows = SetCurrentRows(allData.Posts, null, DateTime.Now, true, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();
            loading = false;

            await RefreshDropdowns();
        }

        private async Task ShowYear(int year)
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            await Task.Delay(1);
            loading = true;
            currentView = OverallView.Year;
            ResetMobileResults();
            currentYear = year;
            var posts = allData.Posts.Where(p => p.Date.Year == year).ToList();

            var firstDay = new DateTime(year, 1, 1);
            // For current year, use today's date. For past years, use Dec 31st
            var lastDay = year == DateTime.Now.Year
                ? DateTime.Now
                : new DateTime(year, 12, 31);
            currentRows = SetCurrentRows(posts, firstDay, lastDay, false, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();
            loading = false;
            await RefreshDropdowns();
        }

        private async Task ShowMonth(string month)
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            loading = true;
            currentView = OverallView.Month;
            ResetMobileResults();
            currentMonth = month;
            if (currentYear == 0)
            {
                currentYear = DateTime.Now.Year;
            }

            var monthInt = DateTime.ParseExact(month, "MMM", System.Globalization.CultureInfo.InvariantCulture).Month;

            var posts = allData.Posts.Where(p => p.Date.Month == monthInt && p.Date.Year == currentYear).ToList();

            var firstDay = new DateTime(currentYear, monthInt, 1);
            var lastDay = firstDay.AddMonths(1).AddDays(-1);
            currentRows = SetCurrentRows(posts, firstDay, lastDay, false, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();
            loading = false;
            await RefreshDropdowns();
        }

        private async Task ShowKotter()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            loading = true;
            await Task.Delay(1);
            currentView = OverallView.Kotter;
            ResetMobileResults();
            var paxLastPostDates = allData.Posts.GroupBy(p => p.Pax).Select(g => new { Name = g.Key, MaxDate = g.Max(x => x.Date), Region = allData.Pax.FirstOrDefault(p => p.Name == g.Key)?.NamingRegion }).ToList();

            // Only show pax who haven't posted in the last 14 days, less than a year ago, where this is their home region.
            var posts = allData.Posts.Where(p => paxLastPostDates.Any(x =>
                        x.Name == p.Pax &&
                        !p.Pax.Contains("2.0") &&
                        x.MaxDate < DateTime.Now.AddDays(-14) &&
                        x.MaxDate > DateTime.Now.AddDays(-365) &&
                        (RegionInfo.RosterSheetColumns.Contains(RosterSheetColumn.NamingRegionName) ? x.Region == RegionInfo.DisplayName :
                         RegionInfo.RosterSheetColumns.Contains(RosterSheetColumn.NamingRegionYN) ? x.Region == "N" :
                         true)
                           )).ToList();

            var firstDay = new DateTime(DateTime.Now.Year, 1, 1);
            var lastDay = DateTime.Now;
            currentRows = SetCurrentRows(posts, firstDay, lastDay, true, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();
            loading = false;
            await RefreshDropdowns();
        }

        private async Task ShowQKotter()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            loading = true;
            await Task.Delay(1);
            currentView = OverallView.QKotter;
            ResetMobileResults();
            var paxLastQPostDates = allData.Posts.Where(p => p.IsQ).GroupBy(p => p.Pax).Select(g => new { Name = g.Key, MaxDate = g.Max(x => x.Date), Region = allData.Pax.FirstOrDefault(p => p.Name == g.Key)?.NamingRegion }).ToList();

            // Only show pax who haven't posted in the last 30 days, less than a year ago, where this is their home region.
            var posts = allData.Posts.Where(p => paxLastQPostDates.Any(x =>
                                            x.Name == p.Pax &&
                                            x.MaxDate < DateTime.Now.AddDays(-30) &&
                                            x.MaxDate > DateTime.Now.AddDays(-365))).ToList();

            var firstDay = new DateTime(DateTime.Now.Year, 1, 1);
            var lastDay = DateTime.Now;
            currentRows = SetCurrentRows(posts, firstDay, lastDay, true, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();
            loading = false;
            await RefreshDropdowns();
        }

        private async Task ShowAoChallenge()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            loading = true;
            await Task.Delay(1);
            currentView = OverallView.AoChallenge;
            ResetMobileResults();

            var posts = allData.Posts.Where(p => (p.Date.Month == 11 || (p.Date.Month == 12 && p.Date.Day <= 14) ) && p.Date.Year == DateTime.Now.Year).ToList();

            var firstDay = new DateTime(DateTime.Now.Year, 11, 1);
            var lastDay = new DateTime(DateTime.Now.Year, 12, 13);
            currentRows = SetCurrentRows(posts, firstDay, lastDay, false, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();

            loading = false;
            await RefreshDropdowns();
        }

        private async Task ShowAoList()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            loading = true;
            await Task.Delay(1);
            currentView = OverallView.AoList;
            ResetMobileResults();

            var posts = allData.Posts.Where(p => p.Date.Month == DateTime.Now.Month && p.Date.Year == DateTime.Now.Year).ToList();

            var firstDay = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            var lastDay = DateTime.Now;
            currentRows = SetCurrentRows(posts, firstDay, lastDay, false, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();

            loading = false;
            await RefreshDropdowns();
        }

        private async Task ShowQSource()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            loading = true;
            await Task.Delay(1);
            currentView = OverallView.QSource;
            ResetMobileResults();

            var posts = allData.QSourcePosts;

            var firstDay = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            var lastDay = DateTime.Now;
            currentRows = SetCurrentRows(posts, null, DateTime.Now, false, allPossibleWorkoutDays, RegionInfo, allData, currentView, GetCalDaysTo100);
            RefreshMyStats();

            loading = false;
            await RefreshDropdowns();
        }

        private async Task ShowGoldStandard()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();
            currentView = OverallView.GoldStandard;
            ResetMobileResults();
        }

        private async Task ShowTerracottaChallenge()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();
            currentView = OverallView.TerracottaChallenge;
            ResetMobileResults();
        }

        private async Task ShowSouthForkChallenge()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();
            currentView = OverallView.SouthForkChallenge;
            ResetMobileResults();
        }

        private async Task ShowForgeChallenge()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();
            currentView = OverallView.ForgeChallenge;
            ResetMobileResults();
        }

        private async Task ShowTowerChallenge()
        {
            // This view requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();
            currentView = OverallView.TowerChallenge;
            ResetMobileResults();
        }

        private async Task RefreshDropdowns()
        {
            await Task.Delay(1);
            if (yearDropdown != null && monthDropdown != null)
            {
                await yearDropdown.Show();
                await yearDropdown.Hide();
                await monthDropdown.Show();
                await monthDropdown.Hide();
            }
        }

        #endregion

        // Filter
        private Task OnCustomFilterValueChanged(string e)
        {
            customFilterValue = e;
            mobileRowsVisible = 50;
            return dataGrid?.Reload() ?? Task.CompletedTask;
        }

        private async Task OnSearchInput(ChangeEventArgs e)
        {
            customFilterValue = e.Value?.ToString() ?? string.Empty;
            mobileRowsVisible = 50;
            nearMe = false;

            if (dataGrid != null)
                await dataGrid.Reload();
        }

        private bool OnCustomFilter(DisplayRow model)
        {
            if (string.IsNullOrEmpty(customFilterValue))
                return true;

            return model.PaxName?.Contains(customFilterValue, StringComparison.OrdinalIgnoreCase) == true;
        }

        private bool IsLeaderboardView => currentView == OverallView.AllTime
            || currentView == OverallView.Year
            || currentView == OverallView.Month;

        private bool IsChallengeView => currentView == OverallView.GoldStandard
            || currentView == OverallView.TerracottaChallenge
            || currentView == OverallView.SouthForkChallenge
            || currentView == OverallView.ForgeChallenge
            || currentView == OverallView.TowerChallenge;

        private string CurrentViewTitle => currentView switch
        {
            OverallView.Year => $"{currentYear} leaderboard",
            OverallView.Month => $"{currentMonth} {currentYear} leaderboard",
            OverallView.Kotter => "Kotter report",
            OverallView.QKotter => "Q Kotter report",
            OverallView.QSource => "Q Source activity",
            OverallView.AoList => $"{DateTime.Now:MMM} AO activity",
            OverallView.GoldStandard => "Gold Standard",
            OverallView.TerracottaChallenge => $"Forged in Fire {DateTime.Now.Year}",
            OverallView.SouthForkChallenge => "High Water Mark",
            OverallView.ForgeChallenge => "The Forge Challenge",
            OverallView.TowerChallenge => "The Tower Challenge",
            _ => "Leaderboard"
        };

        private IEnumerable<DisplayRow> GetMobileRows()
        {
            IEnumerable<DisplayRow> rows = currentRows?.Where(OnCustomFilter) ?? Enumerable.Empty<DisplayRow>();

            IEnumerable<DisplayRow> ApplySort<TKey>(Func<DisplayRow, TKey> selector) => mobileSortDescending
                ? rows.OrderByDescending(selector)
                : rows.OrderBy(selector);

            return mobileSort switch
            {
                "name" => ApplySort(row => row.PaxName),
                "posts" => ApplySort(row => row.PostCount),
                "qs" => ApplySort(row => row.QCount),
                "first-post" => ApplySort(row => row.FirstPost ?? DateTime.MinValue),
                "rate" => ApplySort(row => row.PostPercent),
                "streak" => ApplySort(row => row.Streak),
                "streak-now" => ApplySort(row => row.CurrentStreak),
                "q-ratio" => ApplySort(row => row.QRatio),
                "pre-runs" => ApplySort(row => row.ExtraActivityCount),
                "heat" => ApplySort(row => row.RecentPostCount),
                "days" => ApplySort(row => row.KotterDays),
                "aos" => ApplySort(row => row.AoPosts),
                _ => ApplySort(row => row.PostCount)
            };
        }

        private void OnMobileSortChanged(ChangeEventArgs e)
        {
            mobileSort = e.Value?.ToString() ?? "posts";
            mobileSortDescending = mobileSort != "name";
            mobileRowsVisible = 50;
        }

        private void ToggleMobileSortDirection()
        {
            mobileSortDescending = !mobileSortDescending;
            mobileRowsVisible = 50;
        }

        private string MobileSortDirectionButtonLabel => mobileSort switch
        {
            "name" => mobileSortDescending ? "Currently Z to A; change to A to Z" : "Currently A to Z; change to Z to A",
            "first-post" => mobileSortDescending ? "Currently newest first; change to oldest first" : "Currently oldest first; change to newest first",
            _ => mobileSortDescending ? "Currently highest first; change to lowest first" : "Currently lowest first; change to highest first"
        };

        private void ShowMoreMobileRows()
        {
            mobileRowsVisible += 50;
        }

        private void ResetMobileResults()
        {
            (mobileSort, mobileSortDescending) = currentView switch
            {
                OverallView.Kotter or OverallView.QKotter => ("days", false),
                OverallView.AoList or OverallView.AoChallenge => ("aos", true),
                _ => ("posts", true)
            };
            mobileRowsVisible = 50;
            nearMe = false;
        }

        // Modals
        private Task ShowModal()
        {
            showPaxModal = true;

            return Task.CompletedTask;
        }

        private Task HideModal()
        {
            showPaxModal = false;

            return Task.CompletedTask;
        }

        private Task OnModalClosing(ModalClosingEventArgs e)
        {
            selectedPax = null;
            selectedRow = null;
            selectedRank = null;

            return Task.CompletedTask;
        }

        private async Task SelectedRowChanged(DisplayRow row)
        {
            if (OptedOutPax.Contains(row.PaxName))
            {
                // Don't show modal for opted out pax
                return;
            }

            // Modal requires full data - ensure it's loaded
            await EnsureFullDataLoadedAsync();

            selectedPaxPosts = allData.Posts.Where(p => p.Pax == row.PaxName).OrderByDescending(x => x.Date).ToList();
            selectedPaxQSourcePosts = allData.QSourcePosts?.Where(p => p.Pax == row.PaxName).OrderByDescending(x => x.Date).ToList();
            selectedPaxHistoricalData = allData.HistoricalData?.FirstOrDefault(p => p.PaxName == row.PaxName);
            selectedPax = allData.Pax.FirstOrDefault(p => p.Name.Equals(row.PaxName, StringComparison.InvariantCultureIgnoreCase ));
            selectedRow = row;
            selectedRank = IsLeaderboardView && currentRows != null
                ? currentRows.Count(r => r.PostCount > row.PostCount) + 1
                : null;

            if (currentView == OverallView.AoChallenge || currentView == OverallView.AoList)
            {
                showAoChallengeModal = true;
            }
            else
            {
                await ShowModal();
            }
        }

        private async Task ExportToCsv()
        {
            var properties = typeof(DisplayRow).GetProperties();
            var csv = new StringBuilder();

            // Add header row
            csv.AppendLine(string.Join(",", properties.Select(p => p.Name)));

            // Add data rows
            foreach (var item in currentRows)
            {
                csv.AppendLine(string.Join(",", properties.Select(p => p.GetValue(item, null))));
            }

            await JSRuntime.InvokeVoidAsync("downloadFile", $"F3_{RegionInfo.QueryStringValue}_{DateTime.Now.ToShortDateString()}_{currentView}.csv", csv.ToString());
        }
    }
}
