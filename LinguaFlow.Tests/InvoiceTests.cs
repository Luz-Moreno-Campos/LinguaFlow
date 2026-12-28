using LinguaFlow.BLL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlow.Tests
{
    /// <summary>
    /// Monthly invoices. The clock shows Tuesday December 22, 2026, so classes start Monday December 28 and the first
    /// payment covers the rest of December. The business course costs $200 an hour in these tests.
    /// </summary>
    public class InvoiceTests
    {
        private static LessonInput Lesson(DayOfWeek day, int hour = 10, int minutes = 60) => new(day, hour * 60, minutes);

        /// <summary>Enrolls Ana with Claire and records the first payment, so the enrollment is confirmed.</summary>
        private static Enrollment ConfirmedEnrollment(TestDatabase db, params LessonInput[] lessons)
        {
            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, lessons);
            Assert.True(result.Succeeded, string.Join("; ", result.LessonErrors));
            var enrollment = db.Enrollments.GetById(result.Enrollment!.Id);
            Assert.Equal(MarkPaidOutcome.Updated, db.Payments.MarkAsPaid(enrollment.FirstPayment!.Id, "E-transfer"));
            return db.Enrollments.GetById(enrollment.Id);
        }

        [Fact]
        public void AnInvoice_ChargesTheClassesOfThatMonth_WithTaxesAndTheTutorFee()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));

            // January 2027 has Mondays 4, 11, 18 and 25: 4 hours at $200.
            var run = db.Invoices.CreateForMonth(2027, 1);

            Assert.Equal(1, run.Created);
            var after = db.Enrollments.GetById(enrollment.Id);
            Assert.Equal(2, after.Payments.Count);
            var invoice = after.Payments.Single(p => p.Id == run.PaymentIds[0]);
            Assert.Equal(new DateOnly(2027, 1, 4), invoice.PeriodStart);
            Assert.Equal(new DateOnly(2027, 1, 31), invoice.PeriodEnd);
            Assert.Equal(4m, invoice.Hours);
            Assert.Equal(200m, invoice.HourlyRate);
            Assert.Equal((800m, 40m, 56m, 896m), (invoice.Subtotal, invoice.GstAmount, invoice.RstAmount, invoice.Amount));
            Assert.Equal(PaymentStatus.Pending, invoice.Status);
            var fee = after.TutorFees.Single(f => f.PaymentId == invoice.Id);
            Assert.Equal(480m, fee.FeeAmount);
            Assert.Equal(db.Claire.Id, fee.TutorId);
            Assert.Equal(PaymentStatus.Pending, fee.Status);
        }

        [Theory]
        [InlineData(2027, 2, 4)]   // Mondays 1, 8, 15, 22
        [InlineData(2027, 3, 5)]   // Mondays 1, 8, 15, 22, 29
        [InlineData(2027, 4, 4)]   // Mondays 5, 12, 19, 26
        public void AMonthWithFourOrFiveOfADay_IsChargedForThatManyHours(int year, int month, int hours)
        {
            using var db = new TestDatabase();
            ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));

            var run = db.Invoices.CreateForMonth(year, month);

            Assert.Equal(hours, db.Context.Payments.AsNoTracking().Single(p => p.Id == run.PaymentIds[0]).Hours);
        }

        [Fact]
        public void SeveralLessons_AreAddedUp()
        {
            using var db = new TestDatabase();
            ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday, 10, 90), Lesson(DayOfWeek.Wednesday, 14, 60));

            // January 2027: 4 Mondays at 1.5 hours and 4 Wednesdays (6, 13, 20, 27) at 1 hour.
            var run = db.Invoices.CreateForMonth(2027, 1);

            Assert.Equal(10m, db.Context.Payments.AsNoTracking().Single(p => p.Id == run.PaymentIds[0]).Hours);
        }

        [Fact]
        public void TheMonthTheFirstPaymentCovers_IsNotChargedAgain()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));

            // The first payment covers Monday December 28, the only class left in December.
            var run = db.Invoices.CreateForMonth(2026, 12);

            Assert.Equal(0, run.Created);
            Assert.Equal(1, run.AlreadyInvoiced);
            Assert.Single(db.Enrollments.GetById(enrollment.Id).Payments);
        }

        [Fact]
        public void CreatingTheSameMonthTwice_DoesNotChargeTwice()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            db.Invoices.CreateForMonth(2027, 1);

            var second = db.Invoices.CreateForMonth(2027, 1);

            Assert.Equal(0, second.Created);
            Assert.Equal(1, second.AlreadyInvoiced);
            Assert.Equal(2, db.Enrollments.GetById(enrollment.Id).Payments.Count);
            Assert.Equal(2, db.Context.TutorFees.AsNoTracking().Count());
        }

        [Fact]
        public void WhenTheFirstClassIsInTheNextMonth_ThatMonthIsNotChargedTwiceEither()
        {
            using var db = new TestDatabase();
            // Tuesday December 29: classes start Monday January 4 and the first payment covers all of January.
            db.Clock.Set(DateTimeOffset.Parse("2026-12-29T12:00:00-06:00"));
            ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));

            var december = db.Invoices.CreateForMonth(2026, 12);
            var january = db.Invoices.CreateForMonth(2027, 1);
            var february = db.Invoices.CreateForMonth(2027, 2);

            Assert.Equal((0, 1), (december.Created, december.NoClasses));
            Assert.Equal((0, 1), (january.Created, january.AlreadyInvoiced));
            Assert.Equal(1, february.Created);
        }

        [Fact]
        public void AnEnrollmentStillWaitingForItsFirstPayment_GetsNoInvoice()
        {
            using var db = new TestDatabase();
            Assert.True(db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, new[] { Lesson(DayOfWeek.Monday) }).Succeeded);

            var run = db.Invoices.CreateForMonth(2027, 1);

            Assert.Equal(0, run.Created);
            Assert.Single(db.Context.Payments.AsNoTracking());
        }

        [Fact]
        public void ACancelledEnrollment_GetsNoMoreInvoices()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Cancelled, "Student stopped", "admin@linguaflow.com");

            var run = db.Invoices.CreateForMonth(2027, 1);

            Assert.Equal(0, run.Created);
            Assert.Single(db.Enrollments.GetById(enrollment.Id).Payments);
        }

        [Fact]
        public void AnEnrollmentMadeBeforeLessonsExisted_IsSkippedAndCounted()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            db.Context.EnrollmentLessons.RemoveRange(db.Context.EnrollmentLessons.Where(l => l.EnrollmentId == enrollment.Id));
            db.Context.SaveChanges();
            db.Context.ChangeTracker.Clear();

            var run = db.Invoices.CreateForMonth(2027, 1);

            Assert.Equal((0, 1), (run.Created, run.NoLessons));
        }

        [Fact]
        public void EveryConfirmedEnrollmentGetsItsOwnInvoice()
        {
            using var db = new TestDatabase();
            ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            var ben = db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id, new[] { Lesson(DayOfWeek.Tuesday, 9, 120) });
            db.Payments.MarkAsPaid(db.Enrollments.GetById(ben.Enrollment!.Id).FirstPayment!.Id, "E-transfer");

            var run = db.Invoices.CreateForMonth(2027, 1);

            Assert.Equal(2, run.Created);
            // Ben: Tuesdays January 5, 12, 19, 26 at 2 hours = 8 hours at $100.55 = $804.40.
            var invoice = db.Context.Payments.AsNoTracking().Single(p => p.Enrollment.StudentId == db.Ben.Id && p.PeriodStart == new DateOnly(2027, 1, 5));
            Assert.Equal(804.40m, invoice.Subtotal);
        }

        [Fact]
        public void TheDatabase_RefusesTwoChargesForTheSameMonthOfAnEnrollment()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            var duplicate = PaymentFactory.Create(db.Claire.Id, new DateOnly(2026, 12, 29), new DateOnly(2026, 12, 31), 1m, 200m, DateTime.UtcNow);
            duplicate.EnrollmentId = enrollment.Id;
            duplicate.TutorFee!.EnrollmentId = enrollment.Id;
            db.Context.Payments.Add(duplicate);

            Assert.Throws<DbUpdateException>(() => db.Context.SaveChanges());
        }

        [Fact]
        public void TheReference_OfAnInvoiceNamesTheMonth_ButTheFirstPaymentKeepsTheOldOne()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            db.Invoices.CreateForMonth(2027, 1);
            var after = db.Enrollments.GetById(enrollment.Id);

            var first = NotificationService.ReferenceFor(after, after.FirstPayment!);
            var invoice = NotificationService.ReferenceFor(after, after.Payments.Single(p => p.Id != after.FirstPayment!.Id));

            Assert.Equal(NotificationService.ReferenceFor(after.Id), first);
            Assert.Equal(first + "-202701", invoice);
        }

        private static InvoiceRequest Request(Enrollment e, int fromMonth, int toMonth, int year = 2027)
            => new(e.Id, new DateOnly(year, fromMonth, 1), new DateOnly(year, toMonth, 1));

        [Fact]
        public void AStudentPayingAhead_GetsOneInvoiceForSeveralMonths_WithTheClassesOfAllOfThem()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));

            // January to March 2027: Mondays 4, 11, 18, 25, then 1, 8, 15, 22, then 1, 8, 15, 22, 29 = 13 hours at $200.
            var run = db.Invoices.Create(new[] { Request(enrollment, 1, 3) });

            Assert.Equal(1, run.Created);
            var invoice = db.Context.Payments.AsNoTracking().Single(p => p.Id == run.PaymentIds[0]);
            Assert.Equal((new DateOnly(2027, 1, 4), new DateOnly(2027, 3, 31)), (invoice.PeriodStart!.Value, invoice.PeriodEnd!.Value));
            Assert.Equal(13m, invoice.Hours);
            Assert.Equal((2600m, 130m, 182m, 2912m), (invoice.Subtotal, invoice.GstAmount, invoice.RstAmount, invoice.Amount));
            Assert.Equal(1560m, db.Context.TutorFees.AsNoTracking().Single(f => f.PaymentId == invoice.Id).FeeAmount);
            Assert.Equal("January to March 2027", BillingCalendar.PeriodLabel(invoice));
        }

        [Fact]
        public void TheMonthsAStudentAlreadyPaidAhead_AreLeftOutOfTheNormalMonthlyRuns()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            db.Invoices.Create(new[] { Request(enrollment, 1, 3) });

            var january = db.Invoices.CreateForMonth(2027, 1);
            var february = db.Invoices.CreateForMonth(2027, 2);
            var march = db.Invoices.CreateForMonth(2027, 3);
            var april = db.Invoices.CreateForMonth(2027, 4);

            Assert.Equal((0, 1), (january.Created, january.AlreadyInvoiced));
            Assert.Equal((0, 1), (february.Created, february.AlreadyInvoiced));
            Assert.Equal((0, 1), (march.Created, march.AlreadyInvoiced));
            Assert.Equal(1, april.Created);
            Assert.Equal(3, db.Enrollments.GetById(enrollment.Id).Payments.Count);
        }

        [Fact]
        public void TheReviewSaysUntilWhichMonthAStudentHasPaid()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            db.Invoices.Create(new[] { Request(enrollment, 1, 3) });

            var line = Assert.Single(db.Invoices.Preview(new[] { Request(enrollment, 2, 2) }));

            Assert.Equal(InvoiceProblem.AlreadyCharged, line.Problem);
            Assert.Equal("Already charged until March 2027.", line.ProblemText);
        }

        [Fact]
        public void APeriodThatOnlyPartlyOverlapsAnEarlierInvoice_IsNotCharged()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            db.Invoices.CreateForMonth(2027, 2);

            var run = db.Invoices.Create(new[] { Request(enrollment, 1, 3) });

            Assert.Equal((0, 1), (run.Created, run.AlreadyInvoiced));
            Assert.Equal(2, db.Enrollments.GetById(enrollment.Id).Payments.Count);
        }

        [Fact]
        public void APeriodThatEndsBeforeItStarts_IsNotCharged()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));

            var line = Assert.Single(db.Invoices.Preview(new[] { Request(enrollment, 3, 1) }));

            Assert.Equal(InvoiceProblem.NotBillable, line.Problem);
            Assert.Equal(0, db.Invoices.Create(new[] { Request(enrollment, 3, 1) }).Created);
        }

        [Fact]
        public void LookingAtTheList_CreatesNothing()
        {
            using var db = new TestDatabase();
            var enrollment = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));

            var line = Assert.Single(db.Invoices.Preview(new[] { Request(enrollment, 1, 1) }));

            Assert.Equal((4, 4m, 896m), (line.Classes, line.Hours, line.Total));
            Assert.Equal("Ana Lopez", line.StudentName);
            Assert.Single(db.Context.Payments.AsNoTracking());
        }

        [Fact]
        public void OnlyTheRequestedEnrollments_AreInvoiced()
        {
            using var db = new TestDatabase();
            var ana = ConfirmedEnrollment(db, Lesson(DayOfWeek.Monday));
            var ben = db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id, new[] { Lesson(DayOfWeek.Tuesday, 9, 120) });
            db.Payments.MarkAsPaid(db.Enrollments.GetById(ben.Enrollment!.Id).FirstPayment!.Id, "E-transfer");

            var run = db.Invoices.Create(new[] { Request(ana, 1, 1) });

            Assert.Equal(1, run.Created);
            Assert.Single(db.Enrollments.GetById(ben.Enrollment!.Id).Payments);
            Assert.Equal(2, db.Enrollments.GetById(ana.Id).Payments.Count);
        }

        [Fact]
        public void ARequestForAnEnrollmentThatIsNotConfirmed_IsIgnored()
        {
            using var db = new TestDatabase();
            var pending = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, new[] { Lesson(DayOfWeek.Monday) }).Enrollment!;

            var run = db.Invoices.Create(new[] { Request(pending, 1, 1) });

            Assert.Equal(0, run.Created);
            Assert.Empty(db.Invoices.Preview(new[] { Request(pending, 1, 1) }));
        }

        [Theory]
        [InlineData(2027, 1, 1, "January 2027")]
        [InlineData(2027, 1, 3, "January to March 2027")]
        [InlineData(2026, 11, 2027, "November 2026 to January 2027")]
        public void ThePeriodText_NamesTheMonths(int year, int firstMonth, int third, string expected)
        {
            var start = new DateOnly(year, firstMonth, 4);
            var end = third > 100 ? new DateOnly(third, 1, 31) : new DateOnly(year, third, 28);

            Assert.Equal(expected, BillingCalendar.PeriodLabel(start, end));
        }
    }
}
