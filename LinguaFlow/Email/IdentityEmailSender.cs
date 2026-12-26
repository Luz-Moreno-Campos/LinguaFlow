using LinguaFlow.BLL;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace LinguaFlowUI.Email
{
    /// <summary>Lets the Identity pages (account confirmation, password reset) use the application's email delivery.</summary>
    public class IdentityEmailSender : IEmailSender
    {
        private readonly IEmailDelivery _delivery;

        public IdentityEmailSender(IEmailDelivery delivery)
        {
            _delivery = delivery;
        }

        public Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            return _delivery.SendAsync(email, subject, htmlMessage);
        }
    }
}
