using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;

public class EmailSender
{
    private readonly string senderEmail = "support.billevo@gmail.com";
    private readonly string appPassword = "ikac ypkv kfky ulin";

    public async Task SendEmailAsync(string toEmail, string subject, string body)
    {
        using var client = new SmtpClient("smtp.gmail.com", 587)
        {
            Credentials = new NetworkCredential(senderEmail, appPassword),
            EnableSsl = true
        };

        var mailMessage = new MailMessage(senderEmail, toEmail, subject, body);
        await client.SendMailAsync(mailMessage);

        Console.WriteLine("[SMTP] Email sent successfully.");
    }
}
