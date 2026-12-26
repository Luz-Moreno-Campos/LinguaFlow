namespace LinguaFlow.BLL
{
    /// <summary>What the card payment provider needs to know to charge one payment.</summary>
    public record CardCheckout(
        int PaymentId,
        string Description,
        long AmountInCents,
        string Currency,
        string CustomerEmail,
        string SuccessUrl,
        string CancelUrl);

    /// <summary>The provider says this payment was paid by card.</summary>
    public record CardPaymentConfirmed(int PaymentId, long AmountInCents, string Currency);

    /// <summary>The notification did not come from the provider (wrong or missing signature).</summary>
    public class InvalidWebhookException : Exception
    {
        public InvalidWebhookException(string message, Exception? inner = null) : base(message, inner)
        {
        }
    }

    /// <summary>
    /// The port to the card payment provider. The card is typed on the provider's own page,
    /// so card numbers never reach this application or its database.
    /// </summary>
    public interface IPaymentGateway
    {
        /// <summary>False when the provider keys are not set up; the card option is then hidden.</summary>
        bool IsConfigured { get; }

        /// <summary>Creates the provider's payment page and returns its address.</summary>
        Task<string> CreateCheckoutAsync(CardCheckout checkout);

        /// <summary>
        /// Checks that a notification really comes from the provider. Returns the paid payment,
        /// or null when the notification is about something else. Throws <see cref="InvalidWebhookException"/> if it is not genuine.
        /// </summary>
        CardPaymentConfirmed? ReadWebhook(string payload, string signatureHeader);
    }
}
