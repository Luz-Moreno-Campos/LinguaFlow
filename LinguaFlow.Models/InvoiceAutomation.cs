namespace LinguaFlow.Models
{
    /// <summary>The settings of the automatic monthly invoices. There is only one row. It starts switched off.</summary>
    public class InvoiceAutomationSettings
    {
        public const int DefaultDay = 20;

        public int Id { get; set; }

        /// <summary>When true, the application creates and emails the next month's invoices by itself.</summary>
        public bool Enabled { get; set; }

        /// <summary>The day of the month (1 to 28, Winnipeg time) on which the next month's invoices are created.</summary>
        public int DayOfMonth { get; set; } = DefaultDay;
    }

    /// <summary>
    /// One automatic run: the month it invoiced, when it ran and what it did. A month has at most one run, which is
    /// how the application knows it must not invoice that month again.
    /// </summary>
    public class AutomaticInvoiceRun
    {
        public int Id { get; set; }

        /// <summary>The first day of the month that was invoiced.</summary>
        public DateOnly Month { get; set; }

        public DateTime RanAt { get; set; }

        public int Created { get; set; }
        public int AlreadyInvoiced { get; set; }
        public int NoClasses { get; set; }
        public int NoLessons { get; set; }

        /// <summary>Students left out because the admin had saved a reason for that month.</summary>
        public int LeftOut { get; set; }
    }
}
