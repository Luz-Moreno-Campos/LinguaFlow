using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace Linguaflow.DAL
{
    public class InvoiceExclusionRepository
    {
        private readonly LinguaFlowContext _context;

        public InvoiceExclusionRepository(LinguaFlowContext context)
        {
            _context = context;
        }

        /// <summary>The reason of every enrollment that is left out of the invoices of one month (the first day of it).</summary>
        public Dictionary<int, string> ReasonsForMonth(DateOnly month)
        {
            return _context.InvoiceExclusions
                .Where(x => x.Month == month)
                .ToDictionary(x => x.EnrollmentId, x => x.Reason);
        }

        /// <summary>The latest choices first, with the student and the course.</summary>
        public List<InvoiceExclusion> Recent(int count)
        {
            return _context.InvoiceExclusions
                .Include(x => x.Enrollment).ThenInclude(e => e.Student)
                .Include(x => x.Enrollment).ThenInclude(e => e.Course)
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .Take(count)
                .ToList();
        }

        /// <summary>Saves the new reasons, updates the ones that exist and removes the ones to clear, all together.</summary>
        public void Apply(IEnumerable<InvoiceExclusion> toSave, IEnumerable<(int EnrollmentId, DateOnly Month)> toClear)
        {
            var save = toSave.ToList();
            var clear = toClear.ToList();
            var ids = save.Select(x => x.EnrollmentId).Concat(clear.Select(c => c.EnrollmentId)).Distinct().ToList();
            var existing = _context.InvoiceExclusions.Where(x => ids.Contains(x.EnrollmentId)).ToList();

            foreach (var item in save)
            {
                var found = existing.FirstOrDefault(x => x.EnrollmentId == item.EnrollmentId && x.Month == item.Month);
                if (found == null)
                {
                    _context.InvoiceExclusions.Add(item);
                }
                else
                {
                    found.Reason = item.Reason;
                    found.CreatedAt = item.CreatedAt;
                }
            }

            foreach (var (enrollmentId, month) in clear)
            {
                var found = existing.FirstOrDefault(x => x.EnrollmentId == enrollmentId && x.Month == month);
                if (found != null)
                {
                    _context.InvoiceExclusions.Remove(found);
                }
            }

            _context.SaveChanges();
        }
    }
}
