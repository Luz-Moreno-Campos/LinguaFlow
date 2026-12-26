using System.Collections.Concurrent;
using LinguaFlow.BLL;

namespace LinguaFlow.Tests
{
    public record SentEmail(string To, string Subject, string HtmlBody);

    /// <summary>A test double that remembers the emails instead of sending them.</summary>
    public class CapturingEmailDelivery : IEmailDelivery
    {
        private readonly ConcurrentQueue<SentEmail> _emails = new();

        public IReadOnlyList<SentEmail> All => _emails.ToArray();

        public Task SendAsync(string to, string subject, string htmlBody)
        {
            _emails.Enqueue(new SentEmail(to, subject, htmlBody));
            return Task.CompletedTask;
        }
    }
}
