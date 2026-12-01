using System.Net;
using System.Net.Mail;
using System.Text;

namespace WebApp.Services;

public sealed class SmtpResetEmailSender : IResetEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<SmtpResetEmailSender> _logger;

    public SmtpResetEmailSender(
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger<SmtpResetEmailSender> logger)
    {
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    public async Task SendPasswordResetAsync(
        string email,
        string resetLink,
        CancellationToken cancellationToken)
    {
        var smtp = _configuration.GetSection("Smtp");
        var host = smtp["Host"];
        var fromAddress = smtp["FromAddress"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress))
        {
            if (_environment.IsDevelopment())
            {
                _logger.LogInformation(
                    "Password reset link for {Email}: {ResetLink}",
                    email,
                    resetLink);
                return;
            }

            throw new InvalidOperationException("SMTP Host and FromAddress must be configured.");
        }

        var userName = smtp["UserName"];
        var password = smtp["Password"];
        if (string.IsNullOrWhiteSpace(userName) != string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("SMTP UserName and Password must be configured together.");
        }

        var port = smtp.GetValue<int?>("Port") ?? 587;
        var enableSsl = smtp.GetValue<bool?>("EnableSsl") ?? true;
        const string systemName = "PROJEÇÃO/API VENDA";
        using var message = new MailMessage(fromAddress, email)
        {
            Subject = $"{systemName} - Redefinição de senha",
            SubjectEncoding = Encoding.UTF8,
            Body = $"Olá,{Environment.NewLine}{Environment.NewLine}" +
                $"Recebemos uma solicitação para redefinir a senha da sua conta no {systemName}.{Environment.NewLine}{Environment.NewLine}" +
                $"Para cadastrar uma nova senha, acesse o link abaixo:{Environment.NewLine}{resetLink}{Environment.NewLine}{Environment.NewLine}" +
                $"Se você não solicitou essa alteração, ignore este e-mail. A senha só será alterada após concluir o processo pelo link.{Environment.NewLine}{Environment.NewLine}" +
                $"Atenciosamente,{Environment.NewLine}Equipe {systemName}",
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl
        };

        if (!string.IsNullOrWhiteSpace(userName))
        {
            client.Credentials = new NetworkCredential(userName, password);
        }

        await client.SendMailAsync(message, cancellationToken);
    }
}
