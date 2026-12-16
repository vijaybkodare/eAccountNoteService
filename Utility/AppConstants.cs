using Microsoft.Extensions.Configuration;

namespace eAccountNoteService.Utility;

public static class AppConstants
{
    public static int MINOTP { get; private set; } = 1000;
    public static int MAXOTP { get; private set; } = 9999;
    public static int MINPSW { get; private set; } = 1000;
    public static int MAXPSW { get; private set; } = 9999;
    public static int ACCESSKEYLEN { get; private set; } = 10;
    public static bool useBearerToken { get; private set; } = false;
    public static int bearerTokenExpiryMinutes { get; private set; } = 43200;
    public static string FILEPATH { get; private set; } = string.Empty;

    public static void Initialize(IConfiguration configuration)
    {
        var s = configuration.GetSection("AppSettings");

        useBearerToken = string.Equals(s["useBearerToken"], "Yes", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(s["useBearerToken"], "true", StringComparison.OrdinalIgnoreCase);

        bearerTokenExpiryMinutes = ParseInt(s["bearerTokenExpiryMinutes"], 43200);
        if (bearerTokenExpiryMinutes <= 0)
        {
            bearerTokenExpiryMinutes = 43200;
        }

        FILEPATH = s["filePath"] ?? string.Empty;

        int otpLength = ParseInt(s["otpLength"], 5);
        int pswLength = ParseInt(s["pswLength"], 4);
        ACCESSKEYLEN = ParseInt(s["accessKeyLength"], 10);

        if (otpLength < 4) otpLength = 4;
        MINOTP = 1000;
        MAXOTP = 9999;
        while (otpLength > 4)
        {
            MINOTP = int.Parse(MINOTP + "0");
            MAXOTP = int.Parse(MAXOTP + "9");
            otpLength--;
        }

        if (pswLength < 4) pswLength = 4;
        MINPSW = 1000;
        MAXPSW = 9999;
        while (pswLength > 4)
        {
            MINPSW = int.Parse(MINPSW + "0");
            MAXPSW = int.Parse(MAXPSW + "9");
            pswLength--;
        }
    }

    private static int ParseInt(string? value, int fallback)
    {
        return int.TryParse(value, out var v) ? v : fallback;
    }
}
