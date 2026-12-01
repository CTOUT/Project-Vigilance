using System.Collections.Generic;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.Patches;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace ProjectVigilance.Geoscape.Expedition;

/// <summary>
/// CompProperties attaching battlescape "Stake Claim Here" and inventory pickup interactions
/// to expedition claim items.
/// </summary>
public sealed class CompProperties_ExpeditionClaimItem : CompProperties
{
    public CompProperties_ExpeditionClaimItem()
    {
        compClass = typeof(CompExpeditionClaimItem);
    }
}

/// <summary>
/// Exposes a "Stake Claim Here" gizmo and an unconditional "Pick up" float menu option directly
/// on the expedition claim item (Colony Beacon, Claim Marker, or Tribal Claim Standard).
/// </summary>
public sealed class CompExpeditionClaimItem : ThingComp
{
    public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
    {
        if (parent == null || !parent.Spawned || selPawn == null || !selPawn.IsColonistPlayerControlled)
        {
            yield break;
        }

        string label = parent.LabelNoCount;
        if (!selPawn.CanReach(parent, PathEndMode.ClosestTouch, Danger.Deadly))
        {
            yield return new FloatMenuOption(
                VigilanceLoc.Tr("PV_Expedition_PickUpCannotReach", "Cannot pick up {0}: unreachable", label),
                action: null);
            yield break;
        }

        yield return new FloatMenuOption(
            VigilanceLoc.Tr("PV_Expedition_PickUpBeacon", "Pick up {0}", label),
            () =>
            {
                parent.SetForbidden(false, warnOnFail: false);
                Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, parent);
                job.count = 1;
                selPawn.jobs?.TryTakeOrderedJob(job, JobTag.Misc);
            });
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        Map? map = parent?.Map;
        WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
        if (map == null || reserve == null || !reserve.IsExpeditionActive)
        {
            yield break;
        }

        if (!map.Tile.Valid || map.Tile.tileId != reserve.ProvisionalTileId)
        {
            yield break;
        }

        yield return new Command_Action
        {
            defaultLabel = VigilanceLoc.Tr("PV_Expedition_StakeHereLabel", "Stake Claim Here"),
            defaultDesc = VigilanceLoc.Tr(
                "PV_Expedition_StakeHereDesc",
                "Make this provisional landing camp your permanent colony and deliver all staged landing reserves immediately."),
            icon = SettleUtility.SettleCommandTex,
            action = () => ExpeditionStartAndClaim_Patch.StakeClaimOnProvisionalMap(map, reserve, parent!.Position)
        };
    }
}
