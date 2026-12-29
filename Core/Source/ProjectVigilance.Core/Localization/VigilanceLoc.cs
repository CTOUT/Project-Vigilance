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
                : fallback;
        }
        catch (NullReferenceException)
        {
            return fallback;
        }
    }
}
