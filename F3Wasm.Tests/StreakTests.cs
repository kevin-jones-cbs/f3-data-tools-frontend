using F3Core;
using F3Core.Regions;
using Xunit;

namespace F3Wasm.Tests
{
    public class StreakTests
    {
        [Fact]
        public void CalculateStreak_UsesPossibleWorkoutDays()
        {
            var workoutDates = new[]
            {
                new DateTime(2026, 4, 20),
                new DateTime(2026, 4, 22),
                new DateTime(2026, 4, 24),
                new DateTime(2026, 4, 25),
                new DateTime(2026, 4, 27),
                new DateTime(2026, 4, 29),
                new DateTime(2026, 5, 1),
                new DateTime(2026, 5, 2),
            };

            var posts = workoutDates
                .Select(date => new Post { Date = date, Site = "Plumas Lake", Pax = "Spirit Fingers" })
                .ToList();

            var allPossibleWorkoutDays = workoutDates
                .Select(date => new WorkoutDay { Date = date })
                .ToList();

            var (streak, streakStart) = StreakHelpers.CalculateStreak(posts, new PlumasLake(), allPossibleWorkoutDays);

            Assert.Equal(8, streak);
            Assert.Equal(new DateTime(2026, 4, 20), streakStart);
        }

        // The region posted on May 1, 2, 4, 5 and 6, and someone typed a date in 2030 by mistake.
        [Theory]
        [InlineData(new[] { 4, 5, 6 }, 3)]       // posted on the newest day
        [InlineData(new[] { 2, 4, 5 }, 3)]       // newest day not entered yet; no workout on the 3rd
        [InlineData(new[] { 1, 2, 4 }, 0)]       // missed two workout days
        [InlineData(new[] { 1, 4, 6 }, 1)]       // gap right before the newest day
        [InlineData(new[] { 1, 2, 4, 5, 6 }, 5)] // every day there is
        public void CalculateCurrentStreak_CountsBackFromTheNewestWorkoutDays(int[] postedDays, int expected)
        {
            var workoutDays = new[] { 1, 2, 4, 5, 6 }.Select(day => new DateTime(2026, 5, day))
                .Append(new DateTime(2030, 5, 7))
                .Select(date => new WorkoutDay { Date = date }).ToList();
            var posts = postedDays.Select(day => new Post { Date = new DateTime(2026, 5, day, 5, 30, 0) }).ToList();

            var streak = StreakHelpers.CalculateCurrentStreak(posts, StreakHelpers.BuildWorkoutDayIndexes(workoutDays), new DateTime(2026, 5, 7));

            Assert.Equal(expected, streak);
        }
    }
}
