using LinguaFlow.BLL;
using Stripe;
using Stripe.Checkout;

namespace LinguaFlowUI.Payments
{
    /// <summary>Stripe settings. Keep the real values out of the repository (user secrets or environment variables).</summary>
    public class StripeSettings
    {
        public string? SecretKey { get; set; }

        public string? WebhookSecret { get; set; }
    }

    /// <summary>Card payments through Stripe Checkout (Stripe's own payment page).</summary>
    public class StripePaymentGateway : IPaymentGateway
    {
        private readonly StripeSettings _settings;

        public StripePaymentGateway(StripeSettings settings)
        {
            _settings = settings;
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_settings.SecretKey) && !string.IsNullOrWhiteSpace(_settings.WebhookSecret);

        public async Task<string> CreateCheckoutAsync(CardCheckout checkout)
        {
            var service = new SessionService(new StripeClient(_settings.SecretKey));

            var session = await service.CreateAsync(new SessionCreateOptions
            {
                Mode = "payment",
                CustomerEmail = checkout.CustomerEmail,
                SuccessUrl = checkout.SuccessUrl,
                CancelUrl = checkout.CancelUrl,
                Metadata = new Dictionary<string, string> { ["paymentId"] = checkout.PaymentId.ToString() },
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        Quantity = 1,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = checkout.Currency,
                            UnitAmount = checkout.AmountInCents,
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = checkout.Description
                            }
                        }
                    }
                }
            });

            return session.Url;
        }

        public CardPaymentConfirmed? ReadWebhook(string payload, string signatureHeader)
        {
            Event stripeEvent;

            try
            {
                stripeEvent = EventUtility.ConstructEvent(
                    payload, signatureHeader, _settings.WebhookSecret, throwOnApiVersionMismatch: false);
            }
            catch (StripeException ex)
            {
                throw new InvalidWebhookException("The Stripe signature is not valid.", ex);
            }

            if (stripeEvent.Type != "checkout.session.completed"
                || stripeEvent.Data.Object is not Session session
                || session.PaymentStatus != "paid"
                || session.Metadata == null
                || !session.Metadata.TryGetValue("paymentId", out var id)
                || !int.TryParse(id, out var paymentId))
            {
                return null;
            }

            return new CardPaymentConfirmed(paymentId, session.AmountTotal ?? 0, session.Currency ?? string.Empty);
        }
    }
}
