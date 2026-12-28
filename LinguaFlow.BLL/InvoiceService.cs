using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlow.BLL
{
    /// <summary>What happened when the invoices of a month were created.</summary>
    /// <param name="PaymentIds">The invoices that were created.</param>
    /// <param name="AlreadyInvoiced">Enrollments skipped because that month is already charged (by the first payment or an earlier invoice).</param>
    /// <param name="NoClasses">Enrollments skipped because they have no class in that month.</param>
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
    /// Monthly invoices. For one calendar month, every confirmed enrollment is charged for the classes of its weekly
    /// lessons in that month: hours times the hourly rate, plus taxes. A month that the first payment already covers is not
    /// charged twice, and cancelled enrollments get no more invoices.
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

        public InvoiceRun CreateForMonth(int year, int month)
        {
            var monthStart = new DateOnly(year, month, 1);
            var monthEnd = BillingCalendar.EndOfMonth(monthStart);
            var now = _clock.GetUtcNow().UtcDateTime;

            var invoices = new List<Payment>();
            var alreadyInvoiced = 0;
            var noClasses = 0;
            var noLessons = 0;

            foreach (var enrollment in _enrollments.GetBillable())
            {
                if (enrollment.Lessons.Count == 0)
                {
                    noLessons++;
                    continue;
                }

                if (enrollment.Payments.Any(p => p.PeriodStart <= monthEnd && p.PeriodEnd >= monthStart))
                {
                    alreadyInvoiced++;
                    continue;
                }

                var lessons = enrollment.Lessons
                    .Select(l => new LessonInput(l.Day, l.StartMinute, l.DurationMinutes))
                    .ToList();

                // The classes of that month, starting no earlier than the first class.
                var from = enrollment.FirstClassDate > monthStart ? enrollment.FirstClassDate.Value : monthStart;
                var sessions = BillingCalendar.Sessions(lessons, from, monthEnd);

                if (sessions.Count == 0)
                {
                    noClasses++;
                    continue;
                }

                var invoice = PaymentFactory.Create(
                    enrollment.TutorId,
                    sessions[0].Date,
                    monthEnd,
                    sessions.Sum(s => s.DurationMinutes) / 60m,
                    enrollment.Course.HourlyRate,
                    now);
                invoice.EnrollmentId = enrollment.Id;
                invoice.TutorFee!.EnrollmentId = enrollment.Id;
                invoices.Add(invoice);
            }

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
                // The database allows one charge per enrollment and month, so a second request creating the
                // same invoices at the same moment is stopped here and nothing is saved.
                return new InvoiceRun(Array.Empty<int>(), alreadyInvoiced, noClasses, noLessons, CreatedByAnotherRequest: true);
            }

            return new InvoiceRun(invoices.Select(i => i.Id).ToList(), alreadyInvoiced, noClasses, noLessons);
        }
    }
}
