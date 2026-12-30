using Linguaflow.DAL;
using LinguaFlow.Models;

namespace LinguaFlow.BLL
{
    /// <summary>What a check of the automatic invoices found.</summary>
    public enum AutomaticInvoiceOutcome
    {
        /// <summary>The admin has not switched the automatic invoices on.</summary>
        SwitchedOff,

        /// <summary>The chosen day of the month has not come yet.</summary>
        NotDueYet,

        /// <summary>The next month was already invoiced (by an earlier check or by another server).</summary>
        AlreadyDone,

        /// <summary>The invoices of the next month were created and emailed.</summary>
        Ran
    }

    /// <summary>
    /// The automatic monthly invoices. From the chosen day of each month, the next month is invoiced for every
    /// confirmed enrollment, except the students the admin saved a reason for, and the students are emailed. Checking
    /// again is harmless: a month that has a run is never invoiced twice.
    /// </summary>
    public class AutomaticInvoiceService
    {
        public const int FirstDay = 1;

        /// <summary>The last day that every month has.</summary>
        public const int LastDay = 28;

        private readonly InvoiceAutomationRepository _repository;
        private readonly InvoiceService _invoices;
        private readonly InvoiceExclusionService _exclusions;
        private readonly NotificationService _notifications;
        private readonly TimeProvider _clock;

        public AutomaticInvoiceService(
            InvoiceAutomationRepository repository,
            InvoiceService invoices,
            InvoiceExclusionService exclusions,
            NotificationService notifications,
            TimeProvider clock)
        {
            _repository = repository;
            _invoices = invoices;
            _exclusions = exclusions;
            _notifications = notifications;
            _clock = clock;
        }

        public InvoiceAutomationSettings GetSettings() => _repository.GetSettings();

        public AutomaticInvoiceRun? LastRun() => _repository.LastRun();

        /// <summary>Switches the automatic invoices on or off and sets the day. Returns false when the day is not from 1 to 28.</summary>
        public bool SaveSettings(bool enabled, int dayOfMonth)
        {
            if (dayOfMonth < FirstDay || dayOfMonth > LastDay)
            {
                return false;
            }

            var settings = _repository.GetSettings();
            settings.Enabled = enabled;
            settings.DayOfMonth = dayOfMonth;
            _repository.SaveSettings(settings);
            return true;
        }

        /// <summary>Invoices the next month when the automatic invoices are on, the chosen day has come and the month has no run yet.</summary>
        public async Task<AutomaticInvoiceOutcome> RunIfDueAsync()
        {
            var settings = _repository.GetSettings();
            if (!settings.Enabled)
            {
                return AutomaticInvoiceOutcome.SwitchedOff;
            }

            var today = WinnipegTime.DateOf(_clock.GetUtcNow());
            if (today.Day < settings.DayOfMonth)
            {
                return AutomaticInvoiceOutcome.NotDueYet;
            }

            var month = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
            if (_repository.HasRun(month))
            {
                return AutomaticInvoiceOutcome.AlreadyDone;
            }

            // Written down first, so a second check at the same moment stops here.
            var run = new AutomaticInvoiceRun { Month = month, RanAt = _clock.GetUtcNow().UtcDateTime };
            if (!_repository.TryClaim(run))
            {
                return AutomaticInvoiceOutcome.AlreadyDone;
            }

            try
            {
                var saved = _exclusions.ReasonsForMonth(month);
                var requests = _invoices.DefaultRequests(month.Year, month.Month);
                var wanted = requests.Where(r => !saved.ContainsKey(r.EnrollmentId)).ToList();

                var result = _invoices.Create(wanted);
                if (result.CreatedByAnotherRequest)
                {
                    // An admin created the same invoices at the same moment: nothing was saved here, so try again later.
                    _repository.Remove(run);
                    return AutomaticInvoiceOutcome.AlreadyDone;
                }

                run.Created = result.Created;
                run.AlreadyInvoiced = result.AlreadyInvoiced;
                run.NoClasses = result.NoClasses;
                run.NoLessons = result.NoLessons;
                run.LeftOut = requests.Count - wanted.Count;
                _repository.Save();

                foreach (var paymentId in result.PaymentIds)
                {
                    await _notifications.SendInvoiceAsync(paymentId);
                }
            }
            catch
            {
                // Nothing was invoiced, so the month must not look done: the next check tries again.
                _repository.Remove(run);
                throw;
            }

            return AutomaticInvoiceOutcome.Ran;
        }
    }
}
