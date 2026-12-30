using Linguaflow.DAL;
using LinguaFlow.Models;

namespace LinguaFlow.BLL
{
    /// <summary>The admin's decision about one enrollment for the months FromMonth to ToMonth. A reason means "not invoiced"; no reason means "invoiced".</summary>
    public record ExclusionDecision(int EnrollmentId, DateOnly FromMonth, DateOnly ToMonth, string? Reason);

    /// <summary>
    /// The students the admin chose not to invoice for a month, and why. The reasons are kept so they can be read later,
    /// and the automatic monthly run leaves these students out.
    /// </summary>
    public class InvoiceExclusionService
    {
        public const int MaxReasonLength = 200;

        private readonly InvoiceExclusionRepository _exclusions;
        private readonly TimeProvider _clock;

        public InvoiceExclusionService(InvoiceExclusionRepository exclusions, TimeProvider clock)
        {
            _exclusions = exclusions;
            _clock = clock;
        }

        /// <summary>Enrollment id to reason, for one month (any day of it).</summary>
        public Dictionary<int, string> ReasonsForMonth(DateOnly month)
            => _exclusions.ReasonsForMonth(new DateOnly(month.Year, month.Month, 1));

        public List<InvoiceExclusion> Recent(int count = 20) => _exclusions.Recent(count);

        /// <summary>Keeps the reason of every unticked student and forgets the reason of every student who is invoiced after all.</summary>
        public void Record(IEnumerable<ExclusionDecision> decisions)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var save = new List<InvoiceExclusion>();
            var clear = new List<(int, DateOnly)>();

            foreach (var d in decisions)
            {
                var reason = d.Reason?.Trim();
                var last = new DateOnly(d.ToMonth.Year, d.ToMonth.Month, 1);

                for (var month = new DateOnly(d.FromMonth.Year, d.FromMonth.Month, 1); month <= last; month = month.AddMonths(1))
                {
                    if (string.IsNullOrEmpty(reason))
                    {
                        clear.Add((d.EnrollmentId, month));
                    }
                    else
                    {
                        save.Add(new InvoiceExclusion
                        {
                            EnrollmentId = d.EnrollmentId,
                            Month = month,
                            Reason = reason.Length > MaxReasonLength ? reason[..MaxReasonLength] : reason,
                            CreatedAt = now
                        });
                    }
                }
            }

            if (save.Count > 0 || clear.Count > 0)
            {
                _exclusions.Apply(save, clear);
            }
        }
    }
}
