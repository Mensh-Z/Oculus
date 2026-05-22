using MimeKit;

namespace FinalGraduationProject.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _config;

        public EmailService(IConfiguration config)
        {
            _config = config;
        }

        public async Task SendEmailAsync(string to, string subject, string body)
        {
            var email = new MimeMessage();

            string smtpEmail = _config["SmtpSettings:Email"] ?? string.Empty;
            string smtpPassword = _config["SmtpSettings:Password"] ?? string.Empty;
            string smtpHost = _config["SmtpSettings:Host"] ?? string.Empty;
            int smtpPort = int.Parse(_config["SmtpSettings:Port"] ?? "587");

            email.From.Add(MailboxAddress.Parse(smtpEmail));
            email.To.Add(MailboxAddress.Parse(to));
            email.Subject = subject;
            email.Body = new TextPart(MimeKit.Text.TextFormat.Html) { Text = body };

            using var smtp = new MailKit.Net.Smtp.SmtpClient();
            await smtp.ConnectAsync(smtpHost, smtpPort, MailKit.Security.SecureSocketOptions.StartTls);
            await smtp.AuthenticateAsync(smtpEmail, smtpPassword);
            await smtp.SendAsync(email);
            await smtp.DisconnectAsync(true);
        }
    }
}