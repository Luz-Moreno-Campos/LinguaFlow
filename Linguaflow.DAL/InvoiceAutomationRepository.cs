using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace Linguaflow.DAL
{
    public class InvoiceAutomationRepository
    {
        private readonly LinguaFlowContext _context;

        public InvoiceAutomationRepository(LinguaFlowContext context)
        {
            _context = context;
        }

        /// <summary>The settings; the first time, the row is created switched off.</summary>
        public InvoiceAutomationSettings GetSettings()
        {
            var settings = _context.InvoiceAutomationSettings.FirstOrDefault();
            if (settings == null)
            {
                settings = new InvoiceAutomationSettings();
                _context.InvoiceAutomationSettings.Add(settings);
                _context.SaveChanges();
            }

            return settings;
        }

        public void SaveSettings(InvoiceAutomationSettings settings)
        {
            _context.SaveChanges();
        }

        public bool HasRun(DateOnly month) => _context.AutomaticInvoiceRuns.Any(r => r.Month == month);

        public AutomaticInvoiceRun? LastRun()
        {
            return _context.AutomaticInvoiceRuns.OrderByDescending(r => r.Month).FirstOrDefault();
        }

        /// <summary>
        /// Writes down that a month is being invoiced. Returns false when another run already did (the database allows
        /// one run for each month), so two runs at the same moment never invoice the same month twice.
        /// </summary>
        public bool TryClaim(AutomaticInvoiceRun run)
        {
            _context.AutomaticInvoiceRuns.Add(run);
            try
            {
                _context.SaveChanges();
                return true;
            }
            catch (DbUpdateException)
            {
                _context.Entry(run).State = EntityState.Detached;
                return false;
            }
        }

        public void Save() => _context.SaveChanges();

        public void Remove(AutomaticInvoiceRun run)
        {
            _context.AutomaticInvoiceRuns.Remove(run);
            _context.SaveChanges();
        }
    }
}
