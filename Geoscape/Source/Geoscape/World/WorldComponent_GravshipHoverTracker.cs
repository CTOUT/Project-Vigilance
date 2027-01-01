using System.Collections.Generic;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.World;

/// <summary>
/// WorldComponent that persists and tracks which player gravships are currently holding in orbit / hover
/// above a world sector following landing cancellation, preventing automatic arrival ticking and
/// offering re-entry and flight redirection gizmos.
/// </summary>
public sealed class WorldComponent_GravshipHoverTracker : WorldComponent
{
    private static WorldComponent_GravshipHoverTracker? instance;
    private HashSet<int> hoveringShipIds = new();

    // Fallback set for headless unit testing when Find.World is not instantiated
    private static readonly HashSet<int> TestHoveringShipIds = new();

    public static WorldComponent_GravshipHoverTracker? Instance =>
        instance ?? Find.World?.GetComponent<WorldComponent_GravshipHoverTracker>();

    public WorldComponent_GravshipHoverTracker(RimWorld.Planet.World world) : base(world)
    {
        instance = this;
    }

    public static bool IsHovering(Gravship? ship)
    {
        if (ship == null)
        {
            return false;
        }

        if (Instance != null)
        {
            return Instance.hoveringShipIds.Contains(ship.ID);
        }

        return TestHoveringShipIds.Contains(ship.ID);
    }

    public static void SetHovering(Gravship? ship, bool hovering)
    {
        if (ship == null)
        {
            return;
        }

        if (Instance != null)
        {
            if (hovering)
            {
                Instance.hoveringShipIds.Add(ship.ID);
            }
            else
            {
                Instance.hoveringShipIds.Remove(ship.ID);
            }
        }

        if (hovering)
        {
            TestHoveringShipIds.Add(ship.ID);
        }
        else
        {
            TestHoveringShipIds.Remove(ship.ID);
        }
    }

    public static void ResetStaticStateForTesting()
    {
        instance = null;
        TestHoveringShipIds.Clear();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref hoveringShipIds, "hoveringShipIds", LookMode.Value);
        if (hoveringShipIds == null)
        {
            hoveringShipIds = new HashSet<int>();
        }
    }
}
