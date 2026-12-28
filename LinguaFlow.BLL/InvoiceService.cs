using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlow.BLL
{
    /// <summary>One enrollment to invoice, for the months from FromMonth to ToMonth (any day of those months).</summary>
    public record InvoiceRequest(int EnrollmentId, DateOnly FromMonth, DateOnly ToMonth);

    /// <summary>Why an enrollment gets no invoice.</summary>
    public enum InvoiceProblem
    {
        /// <summary>Made before lessons existed, so there is nothing to count.</summary>
        NoLessons,

        /// <summary>The first payment or an earlier invoice already covers part of the period.</summary>
        AlreadyCharged,

        /// <summary>No class falls in the period.</summary>
        NoClasses,

        /// <summary>The enrollment is not confirmed any more, or the period is not valid.</summary>
        NotBillable
    }

    /// <summary>
    /// What one enrollment would be charged for a period. When Problem is set there is no invoice and the other
    /// numbers are zero; ProblemText says why in words.
    /// </summary>
    public record InvoiceLine(
        int EnrollmentId,
        string StudentName,
        string CourseTitle,
        DateOnly PeriodStart,
        DateOnly PeriodEnd,
        int Classes,
        decimal Hours,
        decimal Subtotal,
        decimal Total,
        InvoiceProblem? Problem,
        string? ProblemText)
    {
        public string PeriodText => BillingCalendar.PeriodLabel(PeriodStart, PeriodEnd);
    }

    /// <summary>What happened when invoices were created.</summary>
    /// <param name="PaymentIds">The invoices that were created.</param>
    /// <param name="AlreadyInvoiced">Enrollments skipped because the period is already charged (by the first payment or an earlier invoice).</param>
    /// <param name="NoClasses">Enrollments skipped because they have no class in the period.</param>
    /// <param name="NoLessons">Enrollments skipped because they were made before lessons existed, so there is nothing to count.</param>
    /// <param name="CreatedByAnotherRequest">True when someone else created the same invoices at the same moment; nothing was saved by this request.</param>
    public record InvoiceRun(
        IReadOnlyList<int> PaymentIds,
        int AlreadyInvoiced,
        int NoClasses,
        int NoLessons,
        bool CreatedByAnotherRequest = false)
    {
        public int Created => PaymentIds.Count;
    }

    /// <summary>
    /// Invoices. An enrollment is charged for the classes of its weekly lessons in a period of whole calendar months
    /// (one month by default, several when a student pays ahead): hours times the hourly rate, plus taxes. A period that
    /// the first payment or an earlier invoice already covers, even in part, is not charged again, and cancelled
    /// enrollments get no more invoices.
    /// </summary>
    public class InvoiceService
    {
        private readonly EnrollmentRepository _enrollments;
        private readonly PaymentRepository _payments;
        private readonly TimeProvider _clock;

        public InvoiceService(EnrollmentRepository enrollments, PaymentRepository payments, TimeProvider clock)
        {
            _enrollments = enrollments;
            _payments = payments;
            _clock = clock;
        }

        /// <summary>Every confirmed enrollment, asked to be invoiced for one month. The starting point of the review list.</summary>
        public List<InvoiceRequest> DefaultRequests(int year, int month)
        {
            var first = new DateOnly(year, month, 1);
            return _enrollments.GetBillable().Select(e => new InvoiceRequest(e.Id, first, first)).ToList();
        }

        /// <summary>Works out what each request would be charged, without saving anything.</summary>
        public List<InvoiceLine> Preview(IEnumerable<InvoiceRequest> requests)
            => Calculate(requests).Select(c => c.Line).ToList();

        /// <summary>Creates an invoice for every request that can be invoiced.</summary>
        public InvoiceRun Create(IEnumerable<InvoiceRequest> requests)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var calculated = Calculate(requests);
            var invoices = new List<Payment>();

            foreach (var c in calculated.Where(c => c.Line.Problem == null))
            {
                var invoice = PaymentFactory.Create(
                    c.Enrollment.TutorId,
                    c.Line.PeriodStart,
                    c.Line.PeriodEnd,
                    c.Line.Hours,
                    c.Enrollment.Course.HourlyRate,
                    now);
                invoice.EnrollmentId = c.Enrollment.Id;
                invoice.TutorFee!.EnrollmentId = c.Enrollment.Id;
                invoices.Add(invoice);
            }

            var alreadyInvoiced = calculated.Count(c => c.Line.Problem == InvoiceProblem.AlreadyCharged);
            var noClasses = calculated.Count(c => c.Line.Problem == InvoiceProblem.NoClasses);
            var noLessons = calculated.Count(c => c.Line.Problem == InvoiceProblem.NoLessons);

            if (invoices.Count == 0)
            {
                return new InvoiceRun(Array.Empty<int>(), alreadyInvoiced, noClasses, noLessons);
            }

            try
            {
                _payments.AddRange(invoices);
            }
            catch (DbUpdateException)
            {
                // The database allows one charge per enrollment and period end, so a second request creating the
                // same invoices at the same moment is stopped here and nothing is saved.
                return new InvoiceRun(Array.Empty<int>(), alreadyInvoiced, noClasses, noLessons, CreatedByAnotherRequest: true);
            }

            return new InvoiceRun(invoices.Select(i => i.Id).ToList(), alreadyInvoiced, noClasses, noLessons);
        }

        /// <summary>Invoices every confirmed enrollment for one month.</summary>
        public InvoiceRun CreateForMonth(int year, int month) => Create(DefaultRequests(year, month));

        private record Calculated(Enrollment Enrollment, InvoiceLine Line);

        private List<Calculated> Calculate(IEnumerable<InvoiceRequest> requests)
        {
            var billable = _enrollments.GetBillable().ToDictionary(e => e.Id);
            var result = new List<Calculated>();

            foreach (var request in requests)
            {
                if (!billable.TryGetValue(request.EnrollmentId, out var enrollment))
                {
                    continue;
                }

                result.Add(new Calculated(enrollment, CalculateLine(enrollment, request)));
            }

            return result;
        }

        private static InvoiceLine CalculateLine(Enrollment enrollment, InvoiceRequest request)
        {
            var periodStart = new DateOnly(request.FromMonth.Year, request.FromMonth.Month, 1);
            var periodEnd = BillingCalendar.EndOfMonth(new DateOnly(request.ToMonth.Year, request.ToMonth.Month, 1));
            var student = enrollment.Student.FirstName + " " + enrollment.Student.LastName;

            InvoiceLine Problem(InvoiceProblem problem, string text)
                => new(enrollment.Id, student, enrollment.Course.Title, periodStart, periodEnd, 0, 0, 0, 0, problem, text);

            if (periodEnd < periodStart)
            {
                return Problem(InvoiceProblem.NotBillable, "The end month is before the start month.");
            }

            if (enrollment.Lessons.Count == 0)
            {
                return Problem(InvoiceProblem.NoLessons, "Made before lessons existed, so there are no classes to count.");
            }

            var covering = enrollment.Payments
                .Where(p => p.PeriodStart <= periodEnd && p.PeriodEnd >= periodStart)
                .OrderByDescending(p => p.PeriodEnd)
                .FirstOrDefault();

            if (covering != null)
            {
                return Problem(InvoiceProblem.AlreadyCharged,
                    "Already charged until " + covering.PeriodEnd!.Value.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ".");
            }

            var lessons = enrollment.Lessons
                .Select(l => new LessonInput(l.Day, l.StartMinute, l.DurationMinutes))
                .ToList();

            // The classes of the period, starting no earlier than the first class.
            var from = enrollment.FirstClassDate > periodStart ? enrollment.FirstClassDate.Value : periodStart;
            var sessions = BillingCalendar.Sessions(lessons, from, periodEnd);

            if (sessions.Count == 0)
            {
                return Problem(InvoiceProblem.NoClasses, "No class in this period.");
            }

            var hours = sessions.Sum(s => s.DurationMinutes) / 60m;
            var subtotal = Math.Round(hours * enrollment.Course.HourlyRate, 2, MidpointRounding.AwayFromZero);
            var price = PriceBreakdown.For(subtotal);

            return new InvoiceLine(enrollment.Id, student, enrollment.Course.Title, sessions[0].Date, periodEnd,
                sessions.Count, hours, price.Subtotal, price.Total, null, null);
        }
    }
}
