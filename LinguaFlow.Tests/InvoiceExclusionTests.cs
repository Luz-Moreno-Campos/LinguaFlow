using LinguaFlow.BLL;
using LinguaFlow.Models;

namespace LinguaFlow.Tests
{
    /// <summary>The reasons for not invoicing a student are kept: one for each enrollment and month.</summary>
    public class InvoiceExclusionTests
    {
        private static readonly DateOnly January = new(2027, 1, 1);

        private static Enrollment Enrolled(TestDatabase db)
        {
            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));
            Assert.True(result.Succeeded);
            return result.Enrollment!;
        }

        [Fact]
        public void AReason_IsKeptForTheMonth_AndOnlyForThatMonth()
        {
            using var db = new TestDatabase();
            var enrollment = Enrolled(db);

            db.Exclusions.Record(new[] { new ExclusionDecision(enrollment.Id, January, January, "  On holiday  ") });

            Assert.Equal("On holiday", db.Exclusions.ReasonsForMonth(new DateOnly(2027, 1, 15))[enrollment.Id]);
            Assert.Empty(db.Exclusions.ReasonsForMonth(new DateOnly(2027, 2, 1)));
            Assert.Empty(db.Exclusions.ReasonsForMonth(new DateOnly(2026, 12, 1)));
        }

        [Fact]
        public void AReasonForSeveralMonths_IsKeptForEachOfThem()
        {
            using var db = new TestDatabase();
            var enrollment = Enrolled(db);

            db.Exclusions.Record(new[] { new ExclusionDecision(enrollment.Id, January, new DateOnly(2027, 3, 1), "Abroad") });

            foreach (var month in new[] { 1, 2, 3 })
            {
                Assert.Equal("Abroad", db.Exclusions.ReasonsForMonth(new DateOnly(2027, month, 1))[enrollment.Id]);
            }

            Assert.Empty(db.Exclusions.ReasonsForMonth(new DateOnly(2027, 4, 1)));
        }

        [Fact]
        public void ANewReason_ReplacesTheOldOneOfThatMonth_WithoutADuplicate()
        {
            using var db = new TestDatabase();
            var enrollment = Enrolled(db);

            db.Exclusions.Record(new[] { new ExclusionDecision(enrollment.Id, January, January, "Old reason") });
            db.Exclusions.Record(new[] { new ExclusionDecision(enrollment.Id, January, January, "New reason") });

            Assert.Equal("New reason", Assert.Single(db.Exclusions.ReasonsForMonth(January)).Value);
            Assert.Single(db.Exclusions.Recent());
        }

        [Fact]
        public void InvoicingTheStudentAfterAll_ForgetsTheReason()
        {
            using var db = new TestDatabase();
            var enrollment = Enrolled(db);
            db.Exclusions.Record(new[] { new ExclusionDecision(enrollment.Id, January, January, "On holiday") });

            db.Exclusions.Record(new[] { new ExclusionDecision(enrollment.Id, January, January, null) });

            Assert.Empty(db.Exclusions.ReasonsForMonth(January));
        }

        [Fact]
        public void ALongReason_IsCutAt200Characters_AndTheLatestChoicesComeFirst()
        {
            using var db = new TestDatabase();
            var ana = Enrolled(db);
            db.Exclusions.Record(new[] { new ExclusionDecision(ana.Id, January, January, new string('x', 300)) });

            db.Clock.Set(db.Clock.GetUtcNow().AddDays(1));
            var other = db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id, db.Lessons(db.Julien.Id)).Enrollment!;
            db.Exclusions.Record(new[] { new ExclusionDecision(other.Id, January, January, "Second") });

            var recent = db.Exclusions.Recent();
            Assert.Equal(new[] { "Second", new string('x', 200) }, recent.Select(x => x.Reason).ToArray());
            Assert.Equal("Ben", recent[0].Enrollment.Student.FirstName);
        }
    }
}
