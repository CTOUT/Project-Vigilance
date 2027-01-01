using Verse;

namespace ProjectVigilance.Core.Localization;

/// <summary>
/// Safe keyed localisation lookup helpers with deterministic English fallback when XML keys are unavailable.
/// </summary>
public static class VigilanceLoc
{
    public static string Tr(string key, string fallback)
    {
        try
        {
            return !string.IsNullOrEmpty(key) && key.CanTranslate()
                ? key.Translate().ToString()
                : fallback;
        }
        catch (NullReferenceException)
        {
            return fallback;
        }
    }

    public static string Tr(string key, string fallback, params NamedArgument[] args)
    {
        try
        {
            return !string.IsNullOrEmpty(key) && key.CanTranslate()
                ? key.Translate(args).ToString()
                : FormatFallback(fallback, args);
        }
        catch (NullReferenceException)
        {
            return FormatFallback(fallback, args);
        }
    }

    private static string FormatFallback(string fallback, NamedArgument[]? args)
    {
        if (string.IsNullOrEmpty(fallback) || args == null || args.Length == 0)
        {
            return fallback;
        }

        string result = fallback;
        for (int i = 0; i < args.Length; i++)
        {
            NamedArgument arg = args[i];
            if (!string.IsNullOrEmpty(arg.label))
            {
                result = result.Replace("{" + arg.label + "}", arg.arg?.ToString() ?? string.Empty);
            }
            result = result.Replace("{" + i + "}", arg.arg?.ToString() ?? string.Empty);
        }
        return result;
    }
}
