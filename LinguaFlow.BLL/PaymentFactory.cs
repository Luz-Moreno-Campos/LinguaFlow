using LinguaFlow.Models;

namespace LinguaFlow.BLL
{
    /// <summary>
    /// Builds a payment for some hours of class, with the tutor's fee for it. The first payment of an enrollment and
    /// every monthly invoice are made the same way: hours times the hourly rate, plus the taxes, and the tutor earns
    /// 60% of the amount before tax.
    /// </summary>
    public static class PaymentFactory
    {
        /// <summary>Share of the amount before tax that goes to the tutor.</summary>
        public const decimal TutorFeeRate = 0.60m;

        public static Payment Create(int tutorId, DateOnly periodStart, DateOnly periodEnd, decimal hours, decimal hourlyRate, DateTime now)
        {
            var subtotal = Math.Round(hours * hourlyRate, 2, MidpointRounding.AwayFromZero);
            var price = PriceBreakdown.For(subtotal);

            return new Payment
            {
                Amount = price.Total,
                Subtotal = price.Subtotal,
                GstAmount = price.Gst,
                RstAmount = price.Rst,
                PeriodStart = periodStart,
                PeriodEnd = periodEnd,
                Hours = hours,
                HourlyRate = hourlyRate,
                Status = "Pending",
                Method = "Pending",
                CreatedAt = now,
                TutorFee = new TutorFee
                {
                    TutorId = tutorId,
                    FeeAmount = Math.Round(subtotal * TutorFeeRate, 2),
                    Status = "Pending",
                    CreatedAt = now
                }
            };
        }
    }
}
