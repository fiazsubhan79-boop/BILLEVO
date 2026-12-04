try
{
    Conn conn = new Conn();
    await conn.CheckConnectionOnStartupAsync();
}
catch (Exception ex)
{
    Console.WriteLine($"[DATABASE ERROR] {ex.Message}");
}

try
{
    EmailSender emailSender = new EmailSender();
    await emailSender.SendEmailAsync("fiazsubhan79@gmail.com", "BILLEVO Test", "SMTP connected successfully!");
}
catch (Exception ex)
{
    Console.WriteLine($"[SMTP ERROR] {ex.Message}");
}
