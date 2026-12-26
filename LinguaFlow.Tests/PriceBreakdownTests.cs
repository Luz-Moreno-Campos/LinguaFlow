using LinguaFlow.BLL;

namespace LinguaFlow.Tests
{
    public class PriceBreakdownTests
    {
        [Theory]
        [InlineData(200, 10, 14, 224)]
        [InlineData(100.55, 5.03, 7.04, 112.62)]   // 5.0275 and 7.0385 round to the cent
        [InlineData(0.10, 0.01, 0.01, 0.12)]       // 0.005 rounds up, never to even
        public void For_SplitsThePriceIntoSubtotalAndBothTaxes(double price, double gst, double rst, double total)
        {
            var result = PriceBreakdown.For((decimal)price);

            Assert.Equal((decimal)price, result.Subtotal);
            Assert.Equal((decimal)gst, result.Gst);
            Assert.Equal((decimal)rst, result.Rst);
            Assert.Equal((decimal)total, result.Total);
        }
    }
}
