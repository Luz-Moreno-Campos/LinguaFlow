namespace LinguaFlow.BLL
{
    /// <summary>
    /// The way the application sends an email. The business code only knows this interface,
    /// so the delivery can change (a file in development, a real mail provider later) without touching it.
    /// </summary>
    public interface IEmailDelivery
    {
        Task SendAsync(string to, string subject, string htmlBody);
    }
}
