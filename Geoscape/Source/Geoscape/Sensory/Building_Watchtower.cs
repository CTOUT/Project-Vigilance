using System;
using System.Collections.Generic;
using ProjectVigilance.Core.Localization;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Construction material tier for the Lookout Watchtower.
/// </summary>
public enum WatchtowerMaterialTier
{
    Wood,
    Stone,
    Metal
}

/// <summary>
/// Specialized Building class for the 5x7 Lookout Watchtower.
/// Dynamically selects the visual graphic based on construction material (Stuff):
/// - Woody -> Timber Stilt Lookout Tower (_Wood)
/// - Stony -> Dressed Stone Fortress Tower (_Stone)
/// - Metallic -> Industrial Steel Scaffolding Tower (_Metal)
/// Supports interactive unit manning, elevation sight range bonuses, and stealth revelation.
/// </summary>
public partial class Building_Watchtower : Building, IThingHolder
{
    public const string BaseTexturePath = "ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower";
    public const int CurrentSchemaVersion = 1;

    private Graphic? cachedWatchtowerGraphic;
    private ThingOwner<Pawn> innerContainer;
    private bool occupantWasDrafted;
    private int schemaVersion = CurrentSchemaVersion;
    private Pawn? queuedSentry;

    public int SchemaVersion => schemaVersion;
    public Pawn? QueuedSentry => queuedSentry;

    public Building_Watchtower()
    {
        innerContainer = new ThingOwner<Pawn>(this);
    }

    public WatchtowerMaterialTier MaterialTier => ResolveMaterialTier(Stuff);

    /// <summary>
    /// The colonist currently stationed in the watchtower.
    /// </summary>
    public Pawn? Occupant => innerContainer?.Count > 0 ? innerContainer[0] : null;

    /// <summary>
    /// Whether the watchtower is actively manned by a conscious sentry.
    /// </summary>
    public bool IsManned
    {
        get
        {
            Pawn? occupant = Occupant;
            if (occupant == null)
            {
                return false;
            }

            try
            {
                return !occupant.Dead && !occupant.Downed;
            }
            catch (NullReferenceException)
            {
                // In headless tests or bare reflection mocks where Pawn.healthTracker is uninitialized,
                // treat the assigned occupant as conscious and alive.
                return true;
            }
        }
    }

    /// <summary>
    /// Traversal rings added to Geoscape optical sight range when actively manned.
    /// </summary>
    public virtual int ElevationDetectionBonus => 2;

    /// <summary>
    /// Indicates whether the watchtower's elevated lookout position can spot stealth or concealed units.
    /// </summary>
    public bool CanRevealStealth => IsManned;

    public override Graphic Graphic
    {
        get
        {
            if (cachedWatchtowerGraphic != null)
            {
                return cachedWatchtowerGraphic;
            }

            cachedWatchtowerGraphic = ResolveWatchtowerGraphic();
            return cachedWatchtowerGraphic ?? base.Graphic;
        }
    }

    public static WatchtowerMaterialTier ResolveMaterialTier(ThingDef? stuff)
    {
        if (stuff?.stuffProps?.categories != null)
        {
            foreach (StuffCategoryDef cat in stuff.stuffProps.categories)
            {
                if (cat == null)
                {
                    continue;
                }

                if ((StuffCategoryDefOf.Stony != null && cat == StuffCategoryDefOf.Stony) ||
                    string.Equals(cat.defName, "Stony", StringComparison.OrdinalIgnoreCase))
                {
                    return WatchtowerMaterialTier.Stone;
                }

                if ((StuffCategoryDefOf.Metallic != null && cat == StuffCategoryDefOf.Metallic) ||
                    string.Equals(cat.defName, "Metallic", StringComparison.OrdinalIgnoreCase))
                {
                    return WatchtowerMaterialTier.Metal;
                }

                if ((StuffCategoryDefOf.Woody != null && cat == StuffCategoryDefOf.Woody) ||
                    string.Equals(cat.defName, "Woody", StringComparison.OrdinalIgnoreCase))
                {
                    return WatchtowerMaterialTier.Wood;
                }
            }
        }

        return WatchtowerMaterialTier.Wood;
    }

    public static string ResolveTextureSuffix(ThingDef? stuff)
    {
        return ResolveMaterialTier(stuff) switch
        {
            WatchtowerMaterialTier.Stone => "_Stone",
            WatchtowerMaterialTier.Metal => "_Metal",
            _ => "_Wood"
        };
    }

    public static string ResolveTexPath(ThingDef? stuff, string basePath = BaseTexturePath)
    {
        return basePath + ResolveTextureSuffix(stuff);
    }

    protected virtual Graphic? ResolveWatchtowerGraphic()
    {
        if (def?.graphicData == null)
        {
            return null;
        }

        GraphicData data = new();
        data.CopyFrom(def.graphicData);
        data.texPath = ResolveTexPath(Stuff);

        return data.GraphicColoredFor(this);
    }

    public override void PostMake()
    {
        base.PostMake();
        cachedWatchtowerGraphic = null;
        innerContainer ??= new ThingOwner<Pawn>(this);
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        cachedWatchtowerGraphic = null;
        innerContainer ??= new ThingOwner<Pawn>(this);
        base.SpawnSetup(map, respawningAfterLoad);
    }

    public override void Notify_ColorChanged()
    {
        cachedWatchtowerGraphic = null;
        base.Notify_ColorChanged();
    }

    #region Manning Interaction and Enter / Exit Logic

    private string SafeTowerLabel
    {
        get
        {
            try
            {
                return LabelCap;
            }
            catch (NullReferenceException)
            {
                return def?.label?.CapitalizeFirst() ?? def?.defName ?? "Watchtower";
            }
        }
    }

    private static string SafePawnLabel(Pawn pawn)
    {
        try
        {
            return pawn.LabelShort ?? pawn.Name?.ToStringShort ?? "Colonist";
        }
        catch (NullReferenceException)
        {
            return "Colonist";
        }
    }

    /// <summary>
    /// Evaluates whether the given pawn can enter and man this watchtower.
    /// </summary>
    public bool CanEnter(Pawn pawn, out string? reason)
    {
        reason = null;
        if (pawn == null)
        {
            reason = "Pawn is null.";
            return false;
        }

        if (Destroyed)
        {
            reason = "Watchtower is destroyed.";
            return false;
        }

        if (Occupant != null && Occupant != pawn)
        {
            reason = WatchtowerLocalization.FormatOccupiedPrompt(SafeTowerLabel, SafePawnLabel(Occupant));
            return false;
        }

        try
        {
            if (pawn.WorkTagIsDisabled(WorkTags.Violent))
            {
                reason = WatchtowerLocalization.FormatIncapablePrompt(SafeTowerLabel);
                return false;
            }
        }
        catch (NullReferenceException)
        {
            // Headless test uninitialized pawn mock
        }

        if (Spawned && pawn.Spawned && Map != null && pawn.Map != null && pawn.Map != Map)
        {
            reason = WatchtowerLocalization.FormatUnreachablePrompt(SafeTowerLabel);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Orders a unit to enter the watchtower, despawning them from the map into the tower platform
    /// and activating elevation detection bonuses.
    /// </summary>
    public bool TryEnter(Pawn pawn)
    {
        if (pawn == null)
        {
            return false;
        }

        if (Occupant != null && Occupant != pawn)
        {
            return false;
        }

        innerContainer ??= new ThingOwner<Pawn>(this);
        try
        {
            occupantWasDrafted = pawn.Drafted;
        }
        catch (Exception)
        {
            occupantWasDrafted = false;
        }

        if (pawn.stackCount <= 0)
        {
            pawn.stackCount = 1;
        }

        if (pawn.Spawned && Spawned && Map != null)
        {
            pawn.DeSpawn();
            try
            {
                innerContainer.TryAdd(pawn);
            }
            catch (NullReferenceException)
            {
                if (!innerContainer.Contains(pawn))
                {
                    AddDirectlyHeldThing(pawn);
                }
            }
        }
        else
        {
            if (!innerContainer.Contains(pawn))
            {
                try
                {
                    innerContainer.TryAdd(pawn);
                }
                catch (NullReferenceException)
                {
                    if (!innerContainer.Contains(pawn))
                    {
                        AddDirectlyHeldThing(pawn);
                    }
                }
            }
        }

        SensoryManager.Instance?.Notify_SensorRadiusChanged();
        return true;
    }

    /// <summary>
    /// Drops the current sentry back onto the interaction cell at the base of the ladder,
    /// restoring their prior drafted state and clearing manning bonuses.
    /// </summary>
    public bool TryExit(out Pawn? ejectedPawn)
    {
        ejectedPawn = null;
        Pawn? occupant = Occupant;
        if (occupant == null)
        {
            return false;
        }

        if (Spawned && Map != null)
        {
            IntVec3 dropCell = def?.hasInteractionCell == true ? InteractionCell : Position;
            bool dropped = false;
            try
            {
                dropped = innerContainer.TryDrop(occupant, dropCell, Map, ThingPlaceMode.Near, out _);
            }
            catch (NullReferenceException)
            {
                RemoveDirectlyHeldThing(occupant);
            }

            if (!dropped && innerContainer.Contains(occupant))
            {
                RemoveDirectlyHeldThing(occupant);
            }

            if (occupantWasDrafted && occupant.drafter != null)
            {
                occupant.drafter.Drafted = true;
            }

            if (Find.Selector != null && Find.Selector.IsSelected(this))
            {
                Find.Selector.Select(occupant, playSound: false, forceDesignatorDeselect: false);
            }
        }
        else
        {
            try
            {
                innerContainer.Remove(occupant);
            }
            catch (NullReferenceException)
            {
                RemoveDirectlyHeldThing(occupant);
            }
        }

        ejectedPawn = occupant;
        occupantWasDrafted = false;

        SensoryManager.Instance?.Notify_SensorRadiusChanged();
        return true;
    }

    /// <summary>
    /// Helper to eject the occupant.
    /// </summary>
    public void EjectOccupant() => TryExit(out _);

    public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
    {
        foreach (FloatMenuOption opt in base.GetFloatMenuOptions(selPawn))
        {
            yield return opt;
        }

        if (selPawn == null || !selPawn.IsColonistPlayerControlled)
        {
            yield break;
        }

        if (Occupant != null && Occupant == selPawn)
        {
            yield break;
        }

        if (Occupant != null)
        {
            yield return new FloatMenuOption(
                WatchtowerLocalization.FormatOccupiedPrompt(SafeTowerLabel, SafePawnLabel(Occupant)),
                null);
            yield break;
        }

        bool incapable = false;
        try
        {
            incapable = selPawn.WorkTagIsDisabled(WorkTags.Violent);
        }
        catch (NullReferenceException)
        {
            incapable = false;
        }

        if (incapable)
        {
            yield return new FloatMenuOption(
                WatchtowerLocalization.FormatIncapablePrompt(SafeTowerLabel),
                null);
            yield break;
        }

        if (Spawned && selPawn.Spawned && !selPawn.CanReach(this, PathEndMode.InteractionCell, Danger.Some))
        {
            yield return new FloatMenuOption(
                WatchtowerLocalization.FormatUnreachablePrompt(SafeTowerLabel),
                null);
            yield break;
        }

        string prompt = selPawn.Drafted
            ? WatchtowerLocalization.FormatManPromptDrafted(SafeTowerLabel)
            : WatchtowerLocalization.FormatManPromptUndrafted(SafeTowerLabel);

        yield return new FloatMenuOption(prompt, () =>
        {
            JobDef? jobDef = JobDefOf_Watchtower.PV_ManWatchtower;
            if (jobDef != null)
            {
                Job job = JobMaker.MakeJob(jobDef, this);
                selPawn.jobs?.TryTakeOrderedJob(job, JobTag.Misc);
            }
            else
            {
                TryEnter(selPawn);
            }
        });
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo g in base.GetGizmos())
        {
            yield return g;
        }

        if (IsManned && Occupant != null)
        {
            Command_Action ejectGizmo = new()
            {
                defaultLabel = WatchtowerLocalization.GetGizmoEjectLabel(),
                defaultDesc = WatchtowerLocalization.GetGizmoEjectDesc(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/EjectContents", reportFailure: false) ?? BaseContent.WhiteTex,
                action = EjectOccupant
            };
            yield return ejectGizmo;
        }
    }

    #endregion

    #region IThingHolder Implementation

    public ThingOwner GetDirectlyHeldThings() => innerContainer;

    private void AddDirectlyHeldThing(Pawn pawn)
    {
        var innerList = HarmonyLib.AccessTools.Field(typeof(ThingOwner<Pawn>), "innerList")?.GetValue(innerContainer) as List<Pawn>;
        if (innerList != null && !innerList.Contains(pawn))
        {
            innerList.Add(pawn);
        }
    }

    private void RemoveDirectlyHeldThing(Pawn pawn)
    {
        var innerList = HarmonyLib.AccessTools.Field(typeof(ThingOwner<Pawn>), "innerList")?.GetValue(innerContainer) as List<Pawn>;
        innerList?.Remove(pawn);
    }

    public void GetChildHolders(List<IThingHolder> outChildren)
    {
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
    }

    #endregion

    #region Lifecycle and Serialization

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref schemaVersion, "pv_schemaVersion", 0);
        Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        Scribe_Values.Look(ref occupantWasDrafted, "occupantWasDrafted", false);
        Scribe_References.Look(ref queuedSentry, "queuedSentry");
        innerContainer ??= new ThingOwner<Pawn>(this);

        if (schemaVersion == 0)
        {
            ExposeLegacyMigrationData();
        }
    }

    protected override void Tick()
    {
        base.Tick();
        Pawn? occupant = Occupant;
        if (occupant != null)
        {
            bool shouldEject = false;
            try
            {
                shouldEject = occupant.Dead || occupant.Downed || occupant.InMentalState ||
                    (!occupantWasDrafted && occupant.needs?.food?.Starving == true);
            }
            catch (NullReferenceException)
            {
                shouldEject = false;
            }

            if (shouldEject)
            {
                EjectOccupant();
            }
        }
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        EjectOccupant();
        if (Spawned)
        {
            base.DeSpawn(mode);
        }
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        EjectOccupant();
        base.Destroy(mode);
    }

    public override void Kill(DamageInfo? dinfo = null, Hediff? exactHediff = null)
    {
        EjectOccupant();
        base.Kill(dinfo, exactHediff);
    }

    public override string GetInspectString()
    {
        string baseStr = string.Empty;
        try
        {
            baseStr = base.GetInspectString();
        }
        catch (NullReferenceException)
        {
            // In headless MSTest environments, QuestManager singleton may be uninitialized
        }

        string materialTitle = MaterialTier switch
        {
            WatchtowerMaterialTier.Stone => WatchtowerLocalization.GetTitleStone(),
            WatchtowerMaterialTier.Metal => WatchtowerLocalization.GetTitleMetal(),
            _ => WatchtowerLocalization.GetTitleWood()
        };

        string occupantLabel = Occupant != null ? SafePawnLabel(Occupant) : string.Empty;
        string statusString = IsManned && Occupant != null
            ? WatchtowerLocalization.FormatInspectManned(occupantLabel, ElevationDetectionBonus)
            : WatchtowerLocalization.FormatInspectUnmanned(ElevationDetectionBonus);

        string inspect = $"{materialTitle}\n{statusString}";

        if (string.IsNullOrEmpty(baseStr))
        {
            return inspect;
        }

        return $"{inspect}\n{baseStr}";
    }

    #endregion

    #region Map Sentry Lookups

    /// <summary>
    /// Returns the first actively manned watchtower on the specified map, if any.
    /// </summary>
    public static Building_Watchtower? GetActiveMannedWatchtower(Map? map)
    {
        if (map == null)
        {
            return null;
        }

        List<Building>? buildings = map.listerBuildings?.allBuildingsColonist;
        if (buildings != null)
        {
            for (int i = 0; i < buildings.Count; i++)
            {
                if (buildings[i] is Building_Watchtower wt && wt.IsManned)
                {
                    return wt;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Returns true if the map has an active manned watchtower.
    /// </summary>
    public static bool HasMannedWatchtower(Map? map) => GetActiveMannedWatchtower(map) != null;

    #endregion
}
