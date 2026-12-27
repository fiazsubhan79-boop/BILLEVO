using System;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Text.Json;
using System.Threading.Tasks;

public class EmailSender
{
    private const string DefaultHost = "smtp.gmail.com";
    private const int DefaultPort = 587;
    private const string DefaultSenderEmail = "support.billevo@gmail.com";
    private const string DefaultAppPassword = "ikac ypkv kfky ulin";

    private static (string Host, int Port, string Email, string AppPassword) LoadSmtpSettings()
    {
        string host = DefaultHost;
        int port = DefaultPort;
        string email = DefaultSenderEmail;
        string appPassword = DefaultAppPassword;

        string[] candidates =
        {
            Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "backend", "appsettings.json"),
            Path.Combine(AppContext.BaseDirectory, "appsettings.json")
        };

        foreach (string path in candidates)
        {
            if (!File.Exists(path)) continue;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("Smtp", out JsonElement smtp))
                {
                    if (smtp.TryGetProperty("Host", out var h) && !string.IsNullOrWhiteSpace(h.GetString()))
                        host = h.GetString()!.Trim();
                    if (smtp.TryGetProperty("Port", out var p) && p.TryGetInt32(out int parsedPort) && parsedPort > 0)
                        port = parsedPort;
                    if (smtp.TryGetProperty("Email", out var e) && !string.IsNullOrWhiteSpace(e.GetString()))
                        email = e.GetString()!.Trim();
                    if (smtp.TryGetProperty("AppPassword", out var pw) && !string.IsNullOrWhiteSpace(pw.GetString()))
                        appPassword = pw.GetString()!.Trim();
                }
                break;
            }
            catch
            {
                // Keep default settings if appsettings.json cannot be parsed
            }
        }

        return (host, port, email, appPassword);
    }

    public async Task SendEmailAsync(string toEmail, string subject, string body)
    {
        var (smtpHost, smtpPort, senderEmail, appPassword) = LoadSmtpSettings();

        using var client = new SmtpClient(smtpHost, smtpPort)
        {
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(senderEmail, appPassword),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            EnableSsl = true,
            Timeout = 15000
        };

        using var mailMessage = new MailMessage(senderEmail, toEmail, subject, body);

        try
        {
            await client.SendMailAsync(mailMessage);
            Console.WriteLine("[SMTP] Email sent successfully.");
        }
        catch (SmtpException ex)
        {
            string inner = ex.InnerException?.Message ?? string.Empty;
            string detail = string.IsNullOrWhiteSpace(inner) ? ex.Message : $"{ex.Message} ({inner})";

            if (detail.Contains("5.7.9", StringComparison.OrdinalIgnoreCase) ||
                detail.Contains("534", StringComparison.OrdinalIgnoreCase) ||
                detail.Contains("535", StringComparison.OrdinalIgnoreCase) ||
                detail.Contains("net_io_connectionclosed", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Gmail rejected SMTP login/send for {senderEmail}. Please sign in to {senderEmail} in a web browser, verify any security alert, and update a fresh Gmail App Password in backend/appsettings.json. Details: {detail}",
                    ex);
            }

            throw new InvalidOperationException($"SMTP error: {detail}", ex);
        }
    }
}
