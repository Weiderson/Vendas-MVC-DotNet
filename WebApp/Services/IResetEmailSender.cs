namespace WebApp.Services;

public interface IResetEmailSender
{
    Task SendPasswordResetAsync(string email, string resetLink, CancellationToken cancellationToken);
}
