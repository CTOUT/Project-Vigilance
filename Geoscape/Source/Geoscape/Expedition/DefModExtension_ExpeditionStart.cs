using ProjectVigilance.Geoscape.Rules;
using Verse;

namespace ProjectVigilance.Geoscape.Expedition;

/// <summary>
/// XML DefModExtension attached to ScenarioDefs to opt scenarios in/out of the
/// Planetary Expedition Phase and configure their tech-level delivery theme without C#.
/// </summary>
public class DefModExtension_ExpeditionStart : DefModExtension
{
    public bool eligible = true;
    public ExpeditionTheme? theme;
}
