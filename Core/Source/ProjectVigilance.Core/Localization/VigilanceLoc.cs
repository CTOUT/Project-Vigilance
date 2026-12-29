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
        if (args == null || args.Length == 0 || string.IsNullOrEmpty(fallback))
        {
            return fallback;
        }

        object[] values = new object[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            values[i] = args[i].arg?.ToString() ?? string.Empty;
        }

        try
        {
            return string.Format(fallback, values);
        }
        catch (FormatException)
        {
            return fallback;
        }
    }
}
