using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Geoscape.Migration;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

public partial class Building_Watchtower
{
    private Pawn? legacyOccupant;
    private List<Pawn>? legacyOwners;
    private int legacyHealth = -1;

    /// <summary>
    /// Deserialization handler for pre-1.7 watchtower records.
    /// Preserves health percentages, sentry occupants, and queue data.
    /// </summary>
    private void ExposeLegacyMigrationData()
    {
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Scribe_References.Look(ref legacyOccupant, "currentManningPawn");
            if (legacyOccupant == null)
            {
                Scribe_References.Look(ref legacyOccupant, "occupant");
            }
            if (legacyOccupant == null)
            {
                Scribe_References.Look(ref legacyOccupant, "sentry");
            }
            if (legacyOccupant == null)
            {
                Scribe_References.Look(ref legacyOccupant, "assignedPawn");
            }

            Scribe_Collections.Look(ref legacyOwners, "owners", LookMode.Reference);
            if (legacyOwners == null)
            {
                Scribe_Collections.Look(ref legacyOwners, "assignedPawns", LookMode.Reference);
            }

            Scribe_Values.Look(ref legacyHealth, "health", -1);
        }
        else if (Scribe.mode == LoadSaveMode.ResolvingCrossRefs)
        {
            Scribe_References.Look(ref legacyOccupant, "currentManningPawn");
            if (legacyOccupant == null)
            {
                Scribe_References.Look(ref legacyOccupant, "occupant");
            }
            if (legacyOccupant == null)
            {
                Scribe_References.Look(ref legacyOccupant, "sentry");
            }
            if (legacyOccupant == null)
            {
                Scribe_References.Look(ref legacyOccupant, "assignedPawn");
            }

            Scribe_Collections.Look(ref legacyOwners, "owners", LookMode.Reference);
            if (legacyOwners == null)
            {
                Scribe_Collections.Look(ref legacyOwners, "assignedPawns", LookMode.Reference);
            }

            Pawn? candidate = legacyOccupant;
            if (candidate == null && legacyOwners != null && legacyOwners.Count > 0)
            {
                for (int i = 0; i < legacyOwners.Count; i++)
                {
                    if (legacyOwners[i] != null)
                    {
                        candidate = legacyOwners[i];
                        break;
                    }
                }
            }

            if (candidate != null && Occupant == null)
            {
                MigrateLegacyOccupant(candidate);
            }

            if (legacyOwners != null && legacyOwners.Count > 1 && queuedSentry == null)
            {
                for (int i = 0; i < legacyOwners.Count; i++)
                {
                    Pawn? next = legacyOwners[i];
                    if (next != null && next != candidate)
                    {
                        MigrateLegacyQueue(next);
                        break;
                    }
                }
            }
        }
        else if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            int hpToScale = legacyHealth > 0 ? legacyHealth : HitPoints;
            if (hpToScale > 0)
            {
                MigrateLegacyHealthPercentage(hpToScale, 300);
            }

            if (Stuff == null)
            {
                ThingDef? defaultStuff = WatchtowerSaveMigrationUtility.ResolveDefaultStuffForTier(WatchtowerMaterialTier.Wood);
                if (defaultStuff != null)
                {
                    SetStuffDirectSafe(defaultStuff);
                }
            }

            schemaVersion = CurrentSchemaVersion;
        }
    }

    /// <summary>
    /// Safely assigns a legacy sentry or occupant into the 5x7 watchtower's inner container.
    /// </summary>
    public void MigrateLegacyOccupant(Pawn? pawn)
    {
        if (pawn == null || Destroyed)
        {
            return;
        }

        try
        {
            if (pawn.Dead)
            {
                return;
            }
        }
        catch (NullReferenceException)
        {
            // Headless mock pawn
        }

        innerContainer ??= new ThingOwner<Pawn>(this);

        if (innerContainer.Count > 0)
        {
            if (queuedSentry == null && pawn != Occupant)
            {
                queuedSentry = pawn;
            }
            return;
        }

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
        }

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

        SensoryManager.Instance?.Notify_SensorRadiusChanged();
    }

    /// <summary>
    /// Preserves secondary or queued sentry assignment data from legacy watchtower records.
    /// </summary>
    public void MigrateLegacyQueue(Pawn? pawn)
    {
        if (pawn == null)
        {
            return;
        }

        queuedSentry = pawn;
    }

    /// <summary>
    /// Preserves the exact health percentage of a legacy watchtower instance when upgrading its base HP to 5x7 (400).
    /// </summary>
    /// <param name="savedHealth">The historical hit points stored in the savegame record.</param>
    /// <param name="legacyBaseMax">The historical base MaxHitPoints (default 300 for 3x3 watchtower).</param>
    public void MigrateLegacyHealthPercentage(int savedHealth, int legacyBaseMax = 300)
    {
        if (savedHealth <= 0)
        {
            return;
        }

        float stuffFactor = 1f;
        try
        {
            stuffFactor = Stuff?.stuffProps?.statFactors?.GetStatValueFromList(StatDefOf.MaxHitPoints, 1f) ?? 1f;
        }
        catch (Exception)
        {
            stuffFactor = 1f;
        }

        int legacyMaxHp = Mathf.Max(1, Mathf.RoundToInt(legacyBaseMax * stuffFactor));
        int currentMaxHp = 0;
        try
        {
            currentMaxHp = MaxHitPoints;
        }
        catch (Exception)
        {
            currentMaxHp = 0;
        }

        if (currentMaxHp <= 0)
        {
            currentMaxHp = Mathf.Max(1, Mathf.RoundToInt(400f * stuffFactor));
        }

        if (savedHealth >= legacyMaxHp)
        {
            HitPoints = currentMaxHp;
        }
        else
        {
            float ratio = Mathf.Clamp01((float)savedHealth / legacyMaxHp);
            HitPoints = Mathf.Clamp(Mathf.RoundToInt(currentMaxHp * ratio), 1, currentMaxHp);
        }
    }

    /// <summary>
    /// Sets stuff definition directly with fallback reflection handling for bare test mocks.
    /// </summary>
    public void SetStuffDirectSafe(ThingDef stuffDef)
    {
        if (stuffDef == null)
        {
            return;
        }

        try
        {
            SetStuffDirect(stuffDef);
        }
        catch (Exception)
        {
            AccessTools.Field(typeof(Thing), "stuffInt")?.SetValue(this, stuffDef);
        }

        cachedWatchtowerGraphic = null;
    }
}
