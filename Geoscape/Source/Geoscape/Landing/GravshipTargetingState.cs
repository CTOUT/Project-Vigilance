namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Operational state machine for interactive gravship landing placement.
/// </summary>
public enum GravshipTargetingState
{
    /// <summary>No interactive targeting is active.</summary>
    Inactive,

    /// <summary>Targeting cursor is actively tracking mouse/camera raycasting on map.</summary>
    Targeting,

    /// <summary>Landing coordinates have been confirmed by player input; landing initiated.</summary>
    Confirmed,

    /// <summary>Landing sequence was cancelled back to orbit/hover.</summary>
    Cancelled
}
