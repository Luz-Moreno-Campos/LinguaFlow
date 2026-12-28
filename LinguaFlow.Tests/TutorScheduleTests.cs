using LinguaFlow.BLL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlow.Tests
{
    public class TutorScheduleTests
    {
        private static BlockInput Block(DayOfWeek day, int startHour, int endHour, int startMinute = 0, int endMinute = 0)
            => new(day, startHour * 60 + startMinute, endHour * 60 + endMinute);

        [Fact]
        public void Replace_SavesTheBlocks_MondayFirst()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[]
            {
                Block(DayOfWeek.Sunday, 9, 12),
                Block(DayOfWeek.Wednesday, 14, 18),
                Block(DayOfWeek.Monday, 10, 14)
            });

            Assert.Equal(ScheduleOutcome.Saved, result.Outcome);
            var blocks = db.Schedules.GetBlocks(db.Claire.Id);
            Assert.Equal(
                new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Sunday },
                blocks.Select(b => b.Day).ToArray());
            Assert.Equal(600, blocks[0].StartMinute);
            Assert.Equal(840, blocks[0].EndMinute);
        }

        [Fact]
        public void Replace_ReplacesTheOldScheduleAndNeverTouchesAnotherTutor()
        {
            using var db = new TestDatabase();
            db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Monday, 10, 14) });
            db.Schedules.Replace(db.Julien.Id, new[] { Block(DayOfWeek.Friday, 8, 10) });

            db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Tuesday, 13, 17) });

            var claire = db.Schedules.GetBlocks(db.Claire.Id);
            Assert.Single(claire);
            Assert.Equal(DayOfWeek.Tuesday, claire[0].Day);
            Assert.Equal(DayOfWeek.Friday, db.Schedules.GetBlocks(db.Julien.Id).Single().Day);
        }

        [Fact]
        public void Replace_WithNoBlocks_EmptiesTheSchedule()
        {
            using var db = new TestDatabase();
            db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Monday, 10, 14) });

            var result = db.Schedules.Replace(db.Claire.Id, Array.Empty<BlockInput>());

            Assert.Equal(ScheduleOutcome.Saved, result.Outcome);
            Assert.Empty(db.Schedules.GetBlocks(db.Claire.Id));
        }

        [Fact]
        public void Replace_AcceptsHalfHourStarts()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Monday, 10, 12, 30, 0) });

            Assert.Equal(ScheduleOutcome.Saved, result.Outcome);
            Assert.Equal(630, db.Schedules.GetBlocks(db.Claire.Id).Single().StartMinute);
        }

        [Theory]
        [InlineData(615, 720)]    // starts at 10:15
        [InlineData(600, 725)]    // ends at 12:05
        public void Replace_RejectsTimesThatAreNotOnTheHourOrHalfHour(int start, int end)
        {
            using var db = new TestDatabase();

            var before = db.Schedules.GetBlocks(db.Claire.Id).Count;

            var result = db.Schedules.Replace(db.Claire.Id, new[] { new BlockInput(DayOfWeek.Monday, start, end) });

            Assert.Equal(ScheduleOutcome.Invalid, result.Outcome);
            Assert.Contains("hour or the half hour", Assert.Single(result.Errors));
            Assert.Equal(before, db.Schedules.GetBlocks(db.Claire.Id).Count);
        }

        [Fact]
        public void Replace_RejectsAnEndThatIsNotAfterTheStart()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Monday, 14, 10) });

            Assert.Equal(ScheduleOutcome.Invalid, result.Outcome);
            Assert.Contains("end must be after the start", Assert.Single(result.Errors));
        }

        [Fact]
        public void Replace_RejectsABlockShorterThanTheShortestLesson()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Monday, 10, 10, 0, 30) });

            Assert.Equal(ScheduleOutcome.Invalid, result.Outcome);
            Assert.Contains("at least 1 hour", Assert.Single(result.Errors));
        }

        [Fact]
        public void Replace_AcceptsABlockThatIsExactlyOneHour()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Monday, 10, 11) });

            Assert.Equal(ScheduleOutcome.Saved, result.Outcome);
        }

        [Fact]
        public void Replace_RejectsTimesOutsideOneDay()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[] { new BlockInput(DayOfWeek.Monday, 1380, 1500) });

            Assert.Equal(ScheduleOutcome.Invalid, result.Outcome);
        }

        [Fact]
        public void Replace_AcceptsABlockThatEndsAtMidnight()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[] { new BlockInput(DayOfWeek.Friday, 1200, 1440) });

            Assert.Equal(ScheduleOutcome.Saved, result.Outcome);
            Assert.Equal(1440, db.Schedules.GetBlocks(db.Claire.Id).Single().EndMinute);
        }

        [Fact]
        public void Replace_RejectsOverlappingBlocksOnTheSameDay_AndKeepsTheOldSchedule()
        {
            using var db = new TestDatabase();
            db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Tuesday, 9, 12) });

            var result = db.Schedules.Replace(db.Claire.Id, new[]
            {
                Block(DayOfWeek.Monday, 10, 14),
                Block(DayOfWeek.Monday, 13, 16)
            });

            Assert.Equal(ScheduleOutcome.Invalid, result.Outcome);
            Assert.Contains("overlaps", Assert.Single(result.Errors));
            var kept = db.Schedules.GetBlocks(db.Claire.Id);
            Assert.Single(kept);
            Assert.Equal(DayOfWeek.Tuesday, kept[0].Day);
        }

        [Fact]
        public void Replace_AllowsTheSameTimesOnDifferentDays()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(db.Claire.Id, new[]
            {
                Block(DayOfWeek.Monday, 10, 14),
                Block(DayOfWeek.Tuesday, 10, 14)
            });

            Assert.Equal(ScheduleOutcome.Saved, result.Outcome);
            Assert.Equal(2, db.Schedules.GetBlocks(db.Claire.Id).Count);
        }

        [Fact]
        public void Replace_JoinsBlocksThatTouch()
        {
            using var db = new TestDatabase();

            db.Schedules.Replace(db.Claire.Id, new[]
            {
                Block(DayOfWeek.Monday, 12, 14),
                Block(DayOfWeek.Monday, 10, 12)
            });

            var block = db.Schedules.GetBlocks(db.Claire.Id).Single();
            Assert.Equal(600, block.StartMinute);
            Assert.Equal(840, block.EndMinute);
        }

        [Fact]
        public void Replace_ReportsEveryProblem_AndSavesNothing()
        {
            using var db = new TestDatabase();

            var before = db.Schedules.GetBlocks(db.Claire.Id).Count;

            var result = db.Schedules.Replace(db.Claire.Id, new[]
            {
                Block(DayOfWeek.Monday, 14, 10),
                new BlockInput(DayOfWeek.Tuesday, 615, 720),
                Block(DayOfWeek.Wednesday, 10, 14)
            });

            Assert.Equal(2, result.Errors.Count);
            Assert.Equal(before, db.Schedules.GetBlocks(db.Claire.Id).Count);
        }

        [Fact]
        public void Replace_UnknownTutor_IsNotFound()
        {
            using var db = new TestDatabase();

            var result = db.Schedules.Replace(9999, new[] { Block(DayOfWeek.Monday, 10, 14) });

            Assert.Equal(ScheduleOutcome.TutorNotFound, result.Outcome);
        }

        [Fact]
        public void DeletingATutor_DeletesTheirSchedule()
        {
            using var db = new TestDatabase();
            db.Schedules.Replace(db.Claire.Id, new[] { Block(DayOfWeek.Monday, 10, 14) });
            db.Schedules.Replace(db.Julien.Id, new[] { Block(DayOfWeek.Friday, 8, 10) });

            db.Tutors.DeleteTutor(db.Claire.Id);

            Assert.Equal(1, db.Context.TutorAvailabilities.AsNoTracking().Count());
            Assert.Empty(db.Schedules.GetBlocks(db.Claire.Id));
        }

        [Theory]
        [InlineData(0, "12:00 am")]
        [InlineData(600, "10:00 am")]
        [InlineData(690, "11:30 am")]
        [InlineData(720, "12:00 pm")]
        [InlineData(750, "12:30 pm")]
        [InlineData(1290, "9:30 pm")]
        [InlineData(1440, "12:00 am")]
        public void FormatTime_ShowsAmAndPm(int minute, string expected)
        {
            Assert.Equal(expected, WeeklySchedule.FormatTime(minute));
        }

        private static TutorAvailability Slot(DayOfWeek day, int startHour, int endHour)
            => new() { Day = day, StartMinute = startHour * 60, EndMinute = endHour * 60 };

        [Fact]
        public void Summarize_JoinsDaysWithTheSameTimes()
        {
            var lines = WeeklySchedule.Summarize(new[]
            {
                Slot(DayOfWeek.Saturday, 10, 15), Slot(DayOfWeek.Monday, 10, 15), Slot(DayOfWeek.Tuesday, 10, 15),
                Slot(DayOfWeek.Wednesday, 10, 15), Slot(DayOfWeek.Thursday, 10, 15), Slot(DayOfWeek.Friday, 10, 15)
            });

            var line = Assert.Single(lines);
            Assert.Equal("Monday to Saturday", line.Days);
            Assert.Equal("10:00 am to 3:00 pm", line.Times);
        }

        [Fact]
        public void Summarize_KeepsDaysWithDifferentTimesApart_MondayFirst()
        {
            var lines = WeeklySchedule.Summarize(new[]
            {
                Slot(DayOfWeek.Sunday, 9, 12), Slot(DayOfWeek.Wednesday, 14, 18), Slot(DayOfWeek.Monday, 14, 18)
            });

            Assert.Equal(2, lines.Count);
            Assert.Equal(("Monday and Wednesday", "2:00 pm to 6:00 pm"), lines[0]);
            Assert.Equal(("Sunday", "9:00 am to 12:00 pm"), lines[1]);
        }

        [Fact]
        public void Summarize_NamesDaysThatAreNotInARow()
        {
            var lines = WeeklySchedule.Summarize(new[]
            {
                Slot(DayOfWeek.Monday, 10, 16), Slot(DayOfWeek.Wednesday, 10, 16), Slot(DayOfWeek.Friday, 10, 16)
            });

            Assert.Equal("Monday, Wednesday and Friday", Assert.Single(lines).Days);
        }

        [Fact]
        public void Summarize_ShowsSeveralBlocksOfOneDayOnOneLine()
        {
            var lines = WeeklySchedule.Summarize(new[] { Slot(DayOfWeek.Monday, 9, 11), Slot(DayOfWeek.Monday, 14, 17) });

            Assert.Equal("9:00 am to 11:00 am, 2:00 pm to 5:00 pm", Assert.Single(lines).Times);
        }

        [Fact]
        public void Summarize_NoBlocks_IsEmpty()
        {
            Assert.Empty(WeeklySchedule.Summarize(Array.Empty<TutorAvailability>()));
        }
    }
}
