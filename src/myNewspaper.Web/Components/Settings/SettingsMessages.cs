namespace myNewspaper.Web.Components.Settings;

/// <summary>The fixed messages the /me forms come back with (MeEndpoints). Codes only, so nothing typed is ever in the address.</summary>
public static class SettingsMessages
{
    public static string? Section(string? code) => code switch
    {
        null => null,
        var c when c.StartsWith("request", StringComparison.Ordinal) || c == "too-many-requests" => "requests",
        _ => null,
    };

    public static string? Done(string? code) => code switch
    {
        "request-sent" => "Sent. The admin will look at it; the answer shows under Recent requests.",
        _ => null,
    };

    public static string? Error(string? code) => code switch
    {
        "too-many-requests" => "Ten requests are already waiting from the last hour. Try again later.",
        "request-invalid" => "Give the request a name (and keep the note under 500 characters).",
        _ => null,
    };
}
