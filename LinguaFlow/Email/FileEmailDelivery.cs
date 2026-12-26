using System.Net;
using LinguaFlow.BLL;

namespace LinguaFlowUI.Email
{
    /// <summary>
    /// Development email delivery: nothing is sent. Each email is saved as an HTML file you can open in a browser,
    /// and the console shows where it was saved. No account or cost is needed.
    /// </summary>
    public class FileEmailDelivery : IEmailDelivery
    {
        private readonly string _folder;
        private readonly ILogger<FileEmailDelivery> _logger;

        public FileEmailDelivery(string folder, ILogger<FileEmailDelivery> logger)
        {
            _folder = folder;
            _logger = logger;
        }

        public async Task SendAsync(string to, string subject, string htmlBody)
        {
            Directory.CreateDirectory(_folder);

            // The file name never contains the address or subject, which come from users.
            var fileName = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}.html";
            var path = Path.Combine(_folder, fileName);

            var content =
                "<!doctype html><meta charset=\"utf-8\">" +
                "<div style=\"font-family:sans-serif;background:#f3f4f6;padding:12px;margin-bottom:16px\">" +
                $"<div><b>To:</b> {WebUtility.HtmlEncode(to)}</div>" +
                $"<div><b>Subject:</b> {WebUtility.HtmlEncode(subject)}</div>" +
                "</div>" + htmlBody;

            await File.WriteAllTextAsync(path, content);

            _logger.LogInformation("Email to {To} saved to {Path}", to, path);
        }
    }
}
