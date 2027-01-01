namespace EduPlatform.Modules.Identity.Infrastructure.Mail;

/// <summary>SMTP connection settings. Points at Mailpit in development.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 1025;

    public bool UseSsl { get; set; }

    public string? Username { get; set; }

    public string? Password { get; set; }

    public int TimeoutSeconds { get; set; } = 15;
}
