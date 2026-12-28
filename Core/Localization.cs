namespace OledCare.Core;

/// <summary>
/// Zero-dependency localization helper. Defaults to English ("en") for public releases;
/// supports instant switching to Czech ("cs") via config.json.
/// </summary>
public static class L
{
    public static string Current { get; set; } = "en";

    public static bool IsCs => string.Equals(Current, "cs", StringComparison.OrdinalIgnoreCase);

    public static string Normalize(string? lang) =>
        string.Equals(lang?.Trim(), "cs", StringComparison.OrdinalIgnoreCase) ? "cs" : "en";

    public static string T(string en, string cs) => IsCs ? cs : en;
}
