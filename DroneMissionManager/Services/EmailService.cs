using System.Net;
using System.Net.Mail;

namespace DroneMissionManager.Services;

// SMTP ayarları yalnızca ortam değişkenlerinden okunur; parola hiçbir dosyaya yazılmaz.
//   DRONE_SMTP_HOST, DRONE_SMTP_PORT (varsayılan 587), DRONE_SMTP_USER,
//   DRONE_SMTP_PASSWORD, DRONE_SMTP_FROM, DRONE_SMTP_SSL (varsayılan true)
public sealed record SmtpSettings(string Host, int Port, string? User, string? Password, string From, bool UseSsl)
{
    public const string HostVariable = "DRONE_SMTP_HOST";

    public static SmtpSettings? FromEnvironment()
    {
        string? host = Read(HostVariable);
        string? from = Read("DRONE_SMTP_FROM") ?? Read("DRONE_SMTP_USER");
        if (host == null || from == null)
            return null;
        int port = int.TryParse(Read("DRONE_SMTP_PORT"), out int value) ? value : 587;
        bool ssl = !string.Equals(Read("DRONE_SMTP_SSL"), "false", StringComparison.OrdinalIgnoreCase);
        return new SmtpSettings(host, port, Read("DRONE_SMTP_USER"), Read("DRONE_SMTP_PASSWORD"), from, ssl);
    }

    // Ayarlar ekranında gösterilir; parola gösterilmez.
    public string Endpoint => $"{Host}:{Port}" + (UseSsl ? " · TLS" : "");

    private static string? Read(string name)
    {
        string? value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

public sealed class EmailService
{
    private readonly SmtpSettings settings;

    public EmailService(SmtpSettings settings) => this.settings = settings;

    public static bool IsConfigured => SmtpSettings.FromEnvironment() != null;

    public void Send(string to, string subject, string body)
    {
        using SmtpClient client = new(settings.Host, settings.Port)
        {
            EnableSsl = settings.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15_000
        };
        if (settings.User != null)
            client.Credentials = new NetworkCredential(settings.User, settings.Password);
        using MailMessage message = new(new MailAddress(settings.From, "DroneMissionManager"), new MailAddress(to))
        {
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        client.Send(message);
    }
}
