
using MDMS.Application.Phase2Contracts;
using MailKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MailKit.Security;
using MimeKit;

namespace MDMS.Infrastructure.Phase2Operations;

public sealed class SmtpEmailService(
    IConfiguration config,
    ILogger<SmtpEmailService> logger) : IEmailDeliveryService
{
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(config["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(config["Smtp:From"] ?? config["Smtp:Username"]);

    public async Task<bool> SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        CancellationToken ct = default)
    {
        var host = config["Smtp:Host"];
        var from = config["Smtp:From"] ?? config["Smtp:Username"];

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(from))
            return false;

        using var client = new MailKit.Net.Smtp.SmtpClient();

        try
        {
            var port = int.TryParse(config["Smtp:Port"], out var p)
                ? p : 587;

            var enableSsl =
                !bool.TryParse(config["Smtp:EnableSsl"], out var ssl) || ssl;

            var socketOptions = !enableSsl
                ? SecureSocketOptions.None
                : port == 465
                    ? SecureSocketOptions.SslOnConnect
                    : SecureSocketOptions.StartTls;

            var message = new MimeMessage();

            message.From.Add(MailboxAddress.Parse(from));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;

            var body = new BodyBuilder
            {
                HtmlBody = htmlBody
            };

            message.Body = body.ToMessageBody();

            await client.ConnectAsync(host, port, socketOptions, ct);

            var username = config["Smtp:Username"];
            var password = config["Smtp:Password"];

            if (!string.IsNullOrWhiteSpace(username))
            {
                if (string.IsNullOrWhiteSpace(password))
                    return false;

                await client.AuthenticateAsync(username, password, ct);
            }

            await client.SendAsync(message, ct, progress: null);

            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "MailKit delivery failed for {Subject}.",
                subject);

            return false;
        }
        finally
        {
            if (client.IsConnected)
            {
                try
                {
                    await client.DisconnectAsync(true, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "SMTP disconnect failed.");
                }
            }
        }
    }
}
