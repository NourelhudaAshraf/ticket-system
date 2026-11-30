namespace API.Infrastructure.Settings;

// General app settings ("App" configuration section).
public class AppOptions
{
    public const string SectionName = "App";

    // Address of the React app, used to build links in emails (e.g. {ClientBaseUrl}/tickets/{id}).
    // http://localhost:5173 in Development; the real site address in production.
    public string ClientBaseUrl { get; set; } = string.Empty;

    // How long a bell notification stays unread before it is emailed (FR-156). 60 in normal use;
    // set it to 1 while testing so you don't wait an hour.
    public int EmailDelayMinutes { get; set; } = 60;
}
