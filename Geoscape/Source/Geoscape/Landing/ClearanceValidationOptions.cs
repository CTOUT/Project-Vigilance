namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Configuration options customizing landing footprint hazard validation and tolerance.
/// </summary>
public sealed class ClearanceValidationOptions
{
    /// <summary>
    /// If true, candidate cells covered by map fog of war are accepted rather than rejected.
    /// Default is false (landing into unrevealed fog is disallowed).
    /// </summary>
    public bool AllowFoggedCells { get; set; } = false;

    /// <summary>
    /// If true, pawns and animals inside the footprint do not hard-block clearance (e.g. non-hostile scatter mode).
    /// Default is false (entities block landing to avoid unintended squashing).
    /// </summary>
    public bool AllowEntities { get; set; } = false;

    /// <summary>
    /// If true, sacred flora and unique cultural/natural entities (Anima, Gauranlen, Polux trees, monoliths)
    /// do not block landing.
    /// Default is false (sacred entities strictly block landing).
    /// </summary>
    public bool AllowSacredObjects { get; set; } = false;

    /// <summary>
    /// If true, verifies clearance in thruster exhaust exclusion zones.
    /// Default is true.
    /// </summary>
    public bool CheckThrusters { get; set; } = true;

    /// <summary>
    /// If true, requires the landing footprint to connect with solid ground, preventing 100% water/void suspension.
    /// Default is false (gravships possess anti-gravity hover propulsion and can land/hover over water).
    /// </summary>
    public bool RequireGroundConnection { get; set; } = false;

    /// <summary>
    /// Minimum distance in cells from map borders required for valid landing.
    /// Default is 1.
    /// </summary>
    public int MinEdgeDistance { get; set; } = 1;

    /// <summary>
    /// If true, overhead roofs or mountain overhangs are permitted.
    /// Default is false.
    /// </summary>
    public bool AllowRoofs { get; set; } = false;

    /// <summary>
    /// Minimum fraction of footprint cells that must reside on solid land (0.0f to 1.0f).
    /// Default is 0.0f.
    /// </summary>
    public float MinGroundConnectionRatio { get; set; } = 0.0f;

    /// <summary>
    /// Optional craft currently performing relocation; its hull, substructure, and components
    /// are exempted from obstruction checks because the craft is vacating its current position.
    /// </summary>
    public Verse.Thing? RelocatingCraft { get; set; } = null;

    public ClearanceValidationOptions()
    {
        if (GeoscapeMod.Settings != null)
        {
            AllowEntities = GeoscapeMod.Settings.allowLandingOnCreatures;
            AllowSacredObjects = GeoscapeMod.Settings.allowLandingOnSacredObjects;
        }
    }

    public static ClearanceValidationOptions Default => new();
}
