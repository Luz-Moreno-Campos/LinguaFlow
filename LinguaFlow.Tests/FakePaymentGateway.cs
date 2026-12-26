using LinguaFlow.BLL;

namespace LinguaFlow.Tests
{
    /// <summary>A card provider stand-in: it records the checkouts and accepts the signature "valid" with a payload "paymentId:cents:currency".</summary>
    public class FakePaymentGateway : IPaymentGateway
    {
        public bool IsConfigured { get; set; } = true;

        public List<CardCheckout> Checkouts { get; } = new();

        public Task<string> CreateCheckoutAsync(CardCheckout checkout)
        {
            Checkouts.Add(checkout);
            return Task.FromResult("https://checkout.fake/pay");
        }

        public CardPaymentConfirmed? ReadWebhook(string payload, string signatureHeader)
        {
            if (signatureHeader != "valid")
            {
                throw new InvalidWebhookException("bad signature");
            }

            var parts = payload.Split(':');

            return new CardPaymentConfirmed(int.Parse(parts[0]), long.Parse(parts[1]), parts[2]);
        }
    }
}
