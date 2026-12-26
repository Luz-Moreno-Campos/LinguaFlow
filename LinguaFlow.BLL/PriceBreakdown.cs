namespace LinguaFlow.BLL
{
    /// <summary>
    /// The price of a course split into the course price and the two taxes, each rounded to cents.
    /// The rates are the Manitoba ones (5% GST and 7% retail sales tax). They are demo settings:
    /// this project does not decide whether tutoring is taxable, so check that before using it for real.
    /// </summary>
    public readonly record struct PriceBreakdown(decimal Subtotal, decimal Gst, decimal Rst)
    {
        public const decimal GstRate = 0.05m;
        public const decimal RstRate = 0.07m;

        public decimal Total => Subtotal + Gst + Rst;

        public static PriceBreakdown For(decimal coursePrice)
        {
            return new PriceBreakdown(
                coursePrice,
                Math.Round(coursePrice * GstRate, 2, MidpointRounding.AwayFromZero),
                Math.Round(coursePrice * RstRate, 2, MidpointRounding.AwayFromZero));
        }
    }
}
