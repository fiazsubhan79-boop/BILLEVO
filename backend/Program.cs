Conn conn = new Conn();
await conn.CheckConnectionOnStartupAsync();

EmailSender emailSender = new EmailSender();
await emailSender.SendEmailAsync("receiver@gmail.com", "BILLEVO Test", "SMTP connected successfully!");
