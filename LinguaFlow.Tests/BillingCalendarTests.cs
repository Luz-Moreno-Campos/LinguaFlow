using LinguaFlow.BLL;

namespace LinguaFlow.Tests
{
    public class BillingCalendarTests
    {
        private static LessonInput Lesson(DayOfWeek day, int hour = 10, int minutes = 60)
            => new(day, hour * 60, minutes);

        [Theory]
        [InlineData("2026-12-21", "2026-12-28")]   // Monday: the next Monday, not today
        [InlineData("2026-12-22", "2026-12-28")]   // Tuesday
        [InlineData("2026-12-26", "2026-12-28")]   // Saturday
        [InlineData("2026-12-27", "2026-12-28")]   // Sunday: the next day
        [InlineData("2026-12-29", "2027-01-04")]   // Tuesday at the end of a month: the next week starts in January
        [InlineData("2026-12-31", "2027-01-04")]
        public void FirstDayOfNextWeek_IsAlwaysAMondayAfterTheEnrollmentDate(string enrolled, string expected)
        {
            var result = BillingCalendar.FirstDayOfNextWeek(DateOnly.Parse(enrolled));

            Assert.Equal(DateOnly.Parse(expected), result);
            Assert.Equal(DayOfWeek.Monday, result.DayOfWeek);
        }

        [Fact]
        public void FirstPeriod_StartsTheWeekAfterTheEnrollment_AndChargesTheRestOfThatMonth()
        {
            // Enrolled Tuesday December 22, 2026, Mondays: the first class is Monday December 28, and December has no other Monday left.
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-12-22"), new[] { Lesson(DayOfWeek.Monday) });

            Assert.Equal(DateOnly.Parse("2026-12-28"), period.FirstClassDate);
            Assert.Equal(DateOnly.Parse("2026-12-31"), period.PeriodEnd);
            Assert.Equal(new[] { DateOnly.Parse("2026-12-28") }, period.Sessions.Select(s => s.Date).ToArray());
            Assert.Equal(1m, period.Hours);
        }

        [Fact]
        public void FirstPeriod_FromTheMiddleOfAMonth_ChargesOnlyTheClassesLeft()
        {
            // Enrolled Tuesday October 20, 2026. The next week starts Monday October 26.
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-10-20"), new[] { Lesson(DayOfWeek.Monday) });

            Assert.Equal(DateOnly.Parse("2026-10-26"), period.FirstClassDate);
            Assert.Single(period.Sessions);   // October 26 is the only Monday left in October
        }

        [Fact]
        public void FirstPeriod_EarlyInAMonth_ChargesTheMondaysThatRemain()
        {
            // Enrolled Wednesday March 4, 2026. Classes start Monday March 9: Mondays 9, 16, 23 and 30.
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-03-04"), new[] { Lesson(DayOfWeek.Monday) });

            Assert.Equal(4, period.Sessions.Count);
            Assert.Equal(4m, period.Hours);
        }

        [Fact]
        public void FirstPeriod_WhenTheNextWeekStartsInTheNextMonth_ChargesThatMonth()
        {
            // Enrolled Tuesday December 29, 2026. The next week starts Monday January 4, so January is charged in full from then.
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-12-29"), new[] { Lesson(DayOfWeek.Monday) });

            Assert.Equal(DateOnly.Parse("2027-01-04"), period.FirstClassDate);
            Assert.Equal(DateOnly.Parse("2027-01-31"), period.PeriodEnd);
            // Mondays in January 2027: 4, 11, 18 and 25
            Assert.Equal(4, period.Sessions.Count);
        }

        [Fact]
        public void FirstPeriod_WhenTheOnlyLessonDayIsInTheNextMonth_ChargesThatMonth()
        {
            // Enrolled Tuesday December 22, 2026; Fridays only. The week of Monday December 28 has its Friday on January 1,
            // so December has no class to charge and January is the first charged month.
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-12-22"), new[] { Lesson(DayOfWeek.Friday) });

            Assert.Equal(DateOnly.Parse("2027-01-01"), period.FirstClassDate);
            Assert.Equal(DateOnly.Parse("2027-01-31"), period.PeriodEnd);
            // Fridays in January 2027: 1, 8, 15, 22 and 29
            Assert.Equal(5, period.Sessions.Count);
        }

        [Fact]
        public void FirstPeriod_ALessonLaterInTheWeekThanTheFirstClassStillCountsInThatMonth()
        {
            // Mondays and Fridays, enrolled Tuesday December 22, 2026: the first class is Monday December 28.
            // December has only that Monday; the Friday (January 1) belongs to January.
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-12-22"), new[] { Lesson(DayOfWeek.Monday), Lesson(DayOfWeek.Friday) });

            Assert.Equal(DateOnly.Parse("2026-12-28"), period.FirstClassDate);
            Assert.Single(period.Sessions);
        }

        [Fact]
        public void FirstPeriod_AddsUpTheHoursOfEveryLesson()
        {
            // Mondays for 1.5 hours and Wednesdays for 2 hours; enrolled Wednesday March 4, 2026 (classes from March 9).
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-03-04"),
                new[] { Lesson(DayOfWeek.Monday, 10, 90), Lesson(DayOfWeek.Wednesday, 14, 120) });

            // Mondays 9, 16, 23, 30 (4 x 1.5) and Wednesdays 11, 18, 25 (3 x 2)
            Assert.Equal(4 * 1.5m + 3 * 2m, period.Hours);
            Assert.Equal(7, period.Sessions.Count);
        }

        [Fact]
        public void FirstPeriod_ListsTheClassesInDateOrder()
        {
            var period = BillingCalendar.FirstPeriod(DateOnly.Parse("2026-03-04"),
                new[] { Lesson(DayOfWeek.Wednesday, 9), Lesson(DayOfWeek.Monday, 9) });

            Assert.Equal(period.Sessions.OrderBy(s => s.Date).ThenBy(s => s.StartMinute), period.Sessions);
            Assert.Equal(DayOfWeek.Monday, period.Sessions[0].Date.DayOfWeek);
        }

        [Fact]
        public void FirstPeriod_WithoutLessons_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => BillingCalendar.FirstPeriod(DateOnly.Parse("2026-03-04"), Array.Empty<LessonInput>()));
        }

        [Theory]
        [InlineData(2026, 2, 28)]
        [InlineData(2028, 2, 29)]   // a leap year
        [InlineData(2026, 12, 31)]
        public void EndOfMonth_KnowsTheLengthOfEachMonth(int year, int month, int lastDay)
        {
            Assert.Equal(new DateOnly(year, month, lastDay), BillingCalendar.EndOfMonth(new DateOnly(year, month, 1)));
        }

        [Fact]
        public void Sessions_AMonthWithFiveMondaysHasFiveClasses_AndAMonthWithFourHasFour()
        {
            var mondays = new[] { Lesson(DayOfWeek.Monday) };

            // Mondays in March 2026: 2, 9, 16, 23, 30. In February 2026: 2, 9, 16, 23.
            Assert.Equal(5, BillingCalendar.Sessions(mondays, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31)).Count);
            Assert.Equal(4, BillingCalendar.Sessions(mondays, new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28)).Count);
        }

        [Fact]
        public void DateOf_UsesTheWinnipegDate_NotTheUtcDate()
        {
            // 3:00 am UTC on December 23 is still the evening of December 22 in Winnipeg.
            var moment = new DateTimeOffset(2026, 12, 23, 3, 0, 0, TimeSpan.Zero);

            Assert.Equal(new DateOnly(2026, 12, 22), WinnipegTime.DateOf(moment));
        }
    }
}
