using System.Threading.Channels;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace FruitStore.Services;

public record EmailMessage(string To, string Subject, string Html, string? ReplyTo = null);

/// <summary>Emails wait here so that no customer waits for the mail server.</summary>
public class EmailQueue
{
    private readonly Channel<EmailMessage> _channel =
        Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Enqueue(EmailMessage message) => _channel.Writer.TryWrite(message);
    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

public static class SmtpSender
{
    public static async Task SendAsync(SmtpAccount account, EmailMessage message, CancellationToken ct)
    {
        var mail = new MimeMessage { Subject = message.Subject, Body = new BodyBuilder { HtmlBody = message.Html }.ToMessageBody() };
        mail.From.Add(new MailboxAddress(account.SenderName, account.User));
        mail.To.Add(MailboxAddress.Parse(message.To));
        if (!string.IsNullOrWhiteSpace(message.ReplyTo) && MailboxAddress.TryParse(message.ReplyTo, out var reply)) mail.ReplyTo.Add(reply);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        using var client = new SmtpClient();
        // Never falls back to an unencrypted connection: the password goes over it.
        await client.ConnectAsync(account.Host, account.Port,
            account.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, timeout.Token);
        await client.AuthenticateAsync(account.User, account.Password, timeout.Token);
        await client.SendAsync(mail, timeout.Token);
        await client.DisconnectAsync(true, timeout.Token);
    }

    /// <summary>What went wrong, in words the shop owner can act on.</summary>
    public static string Explain(Exception ex) => ex switch
    {
        AuthenticationException => "الإيميل أو الباسورد مرفوض. مع Gmail لازم «باسورد تطبيقات» (App password) مش باسورد الحساب العادي.",
        SslHandshakeException or NotSupportedException => "مش قادر أعمل اتصال مشفّر موثوق بالسيرفر ده. اتأكد من العنوان والمنفذ (587 أو 465).",
        OperationCanceledException => "سيرفر الإيميل مردش. اتأكد من العنوان والمنفذ، أو إن الاستضافة سامحة بإرسال الإيميل.",
        System.Net.Sockets.SocketException => "مش قادر أوصل لسيرفر الإيميل. اتأكد من العنوان والمنفذ، أو إن الاستضافة سامحة بإرسال الإيميل.",
        SmtpCommandException e => $"سيرفر الإيميل رفض الرسالة: {e.Message}",
        SmtpProtocolException => "سيرفر الإيميل قفل الاتصال. غالباً الإيميل أو باسورد التطبيقات مش صح.",
        ParseException => "عنوان الإيميل مش مكتوب صح.",
        _ => "الإيميل ما اتبعتش. جرّب تاني بعد شوية."
    };
}

public class EmailWorker(EmailQueue queue, IServiceScopeFactory scopes, ILogger<EmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var settings = scope.ServiceProvider.GetRequiredService<IntegrationSettingsService>();
                var account = await settings.GetSmtpAsync();
                if (account == null) continue;

                for (var attempt = 1; ; attempt++)
                {
                    try
                    {
                        await SmtpSender.SendAsync(account, message, stoppingToken);
                        await settings.RecordEmailResultAsync(null);
                        break;
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning(ex, "Sending an email failed (attempt {Attempt})", attempt);
                        // A refused login or address will be refused again; only a lost connection is worth another try.
                        if (attempt < 3 && ex is not (AuthenticationException or SmtpCommandException or ParseException))
                        {
                            await Task.Delay(TimeSpan.FromSeconds(5 * attempt), stoppingToken);
                            continue;
                        }
                        await settings.RecordEmailResultAsync(SmtpSender.Explain(ex));
                        break;
                    }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "The email worker could not handle a message");
            }
        }
    }
}
