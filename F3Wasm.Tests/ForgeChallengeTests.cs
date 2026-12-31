using F3Core;
using F3Wasm.Components.Challenges;
using Xunit;

namespace F3Wasm.Tests
{
    public class ForgeChallengeTests
    {
        [Fact]
        public void CountDistinctPreRunMonths_CountsAtMostOnePerCalendarMonthInTargetYear()
        {
            var posts = new List<Post>
            {
                // Two preruns in January 2027 -> counts as 1
                new Post { Date = new DateTime(2027, 1, 5), ExtraActivity = true },
                new Post { Date = new DateTime(2027, 1, 19), ExtraActivity = true },
                // Non-prerun in February 2027 -> does not count
                new Post { Date = new DateTime(2027, 2, 3), ExtraActivity = false },
                // Prerun in March 2027 -> counts as 1
                new Post { Date = new DateTime(2027, 3, 12), ExtraActivity = true },
                // Prerun in previous year -> ignored
                new Post { Date = new DateTime(2026, 12, 20), ExtraActivity = true },
            };

            var count = Forge.CountDistinctPreRunMonths(posts, 2027);

            Assert.Equal(2, count);
        }

        [Fact]
        public void CalculateChallengePercent_CapsEachRequirementAndReaches100WhenComplete()
        {
            var percentComplete = Forge.CalculateChallengePercent(
                totalPosts: 250,
                completedSites: 8,
                completedSitesMax: 8,
                qCount: 15,
                qSourceAttendCount: 12,
                qSourceLeadCount: 4,
                numberOfFngs: 3,
                numberOfFiveKs: 2,
                numberOfLongRuns: 2,
                preRunMonths: 12);

            Assert.Equal(100, percentComplete);

            var missingNewRequirements = Forge.CalculateChallengePercent(
                totalPosts: 200,
                completedSites: 8,
                completedSitesMax: 8,
                qCount: 10,
                qSourceAttendCount: 10,
                qSourceLeadCount: 2,
                numberOfFngs: 1,
                numberOfFiveKs: 1,
                numberOfLongRuns: 0,
                preRunMonths: 0);

            Assert.True(missingNewRequirements < 100);
        }
    }
}
