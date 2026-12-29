using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.World;

public partial class MapComponent_OverlandAmbush
{
    public override void MapComponentOnGUI()
    {
        base.MapComponentOnGUI();

        if (Find.CurrentMap != map) return;

        // Do not render tactical HUD banners on ordinary colony, settlement, pocket, or non-encounter maps
        bool isOverlandEncounter = !map.IsPocketMap && (map.Parent is CaravansBattlefield || HasEncounterState);
        if (!isOverlandEncounter) return;

        // Do not render banners if there are no player colonists on the map (e.g. formed into a caravan, escaped, evacuated)
        int currentTick = Find.TickManager?.TicksGame ?? -1;
        if (currentTick != cachedColonistScanTick)
        {
            cachedColonistScanTick = currentTick;
            cachedHasAnyColonist = false;
            cachedHasMobileColonist = false;
            cachedHasDownedColonist = false;

            var allMapPawns = map.mapPawns?.AllPawnsSpawned;
            if (allMapPawns != null)
            {
                for (int i = 0; i < allMapPawns.Count; i++)
                {
                    Pawn p = allMapPawns[i];
                    if (p.Faction == Faction.OfPlayer && p.IsColonist)
                    {
                        cachedHasAnyColonist = true;
                        if (!p.Dead)
                        {
                            if (p.Downed)
                            {
                                cachedHasDownedColonist = true;
                            }
                            else if (p.IsFreeColonist)
                            {
                                cachedHasMobileColonist = true;
                            }
                        }
                    }
                }
            }
        }

        if (!cachedHasAnyColonist) return;

        bool hasMobileColonist = cachedHasMobileColonist;
        bool hasDownedColonist = cachedHasDownedColonist;

        float topY = 16f;
        var colonistBar = Find.ColonistBar;
        if (colonistBar != null && colonistBar.Entries != null && colonistBar.Entries.Count > 0)
        {
            float maxBottom = 0f;
            var drawLocs = colonistBar.DrawLocs;
            if (drawLocs != null && drawLocs.Count > 0)
            {
                for (int i = 0; i < drawLocs.Count; i++)
                {
                    float bottom = drawLocs[i].y + colonistBar.Size.y;
                    if (bottom > maxBottom)
                    {
                        maxBottom = bottom;
                    }
                }
            }
            else
            {
                maxBottom = 21f + colonistBar.Size.y;
            }

            if (maxBottom > 0f)
            {
                float labelPadding = 24f * colonistBar.Scale + 8f;
                topY = Mathf.Max(topY, maxBottom + labelPadding);
            }
        }

        if (isActive && !ambushSprung)
        {
            if (!hasMobileColonist) return;

            float width = 390f;
            float height = 40f;
            Rect rect = new Rect((UI.screenWidth - width) / 2f, topY, width, height);

            Widgets.DrawBoxSolid(rect, new Color(0.08f, 0.12f, 0.10f, 0.95f));
            Widgets.DrawHighlightIfMouseover(rect);
            GUI.color = new Color(0.4f, 0.9f, 0.4f);
            Widgets.DrawBox(rect, 2);
            GUI.color = Color.white;

            Rect labelRect = new Rect(rect.x + 12f, rect.y + 8f, 215f, 24f);
            Text.Font = GameFont.Small;
            GUI.color = new Color(0.4f, 0.9f, 0.4f);
            Widgets.Label(labelRect, "Concealment: Holding Fire");
            GUI.color = Color.white;

            Rect btnRect = new Rect(rect.x + 235f, rect.y + 6f, 145f, 28f);
            if (Widgets.ButtonText(btnRect, "Quietly Disengage"))
            {
                IncursionTacticalRetreatUtility.PromptStealthDisengage(map, this);
            }
        }
        else
        {
            bool hasActiveThreats = GenHostility.AnyHostileActiveThreatToPlayer(map, countDormantPawnsAsHostile: false);
            if (IncursionTacticalRetreatUtility.ShouldShowReformCaravanUi(
                    isPlayerHome: map.IsPlayerHome,
                    isPocketMap: map.IsPocketMap,
                    isSettlementParent: map.Parent is Settlement,
                    isTemporaryBattlefieldParent: map.Parent is CaravansBattlefield,
                    hasActiveThreats: hasActiveThreats,
                    hasCombatOrAmbushState: HasCombatOrAmbushState))
            {
                if (hasMobileColonist)
                {
                    float width = 310f;
                    float height = 40f;
                    Rect rect = new Rect((UI.screenWidth - width) / 2f, topY, width, height);

                    Widgets.DrawBoxSolid(rect, new Color(0.08f, 0.12f, 0.15f, 0.95f));
                    Widgets.DrawHighlightIfMouseover(rect);
                    GUI.color = new Color(0.2f, 0.85f, 0.5f);
                    Widgets.DrawBox(rect, 2);
                    GUI.color = Color.white;

                    Rect labelRect = new Rect(rect.x + 12f, rect.y + 8f, 135f, 24f);
                    Text.Font = GameFont.Small;
                    GUI.color = new Color(0.3f, 0.9f, 1f);
                    Widgets.Label(labelRect, "Sector Clear");
                    GUI.color = Color.white;

                    Rect btnRect = new Rect(rect.x + 155f, rect.y + 6f, 145f, 28f);
                    if (Widgets.ButtonText(btnRect, "Reform Caravan"))
                    {
                        IncursionTacticalRetreatUtility.OpenReformCaravanDialog(map);
                    }
                }
                else if (hasDownedColonist)
                {
                    float width = 340f;
                    float height = 40f;
                    Rect rect = new Rect((UI.screenWidth - width) / 2f, topY, width, height);

                    Widgets.DrawBoxSolid(rect, new Color(0.18f, 0.05f, 0.05f, 0.95f));
                    Widgets.DrawHighlightIfMouseover(rect);
                    GUI.color = new Color(0.95f, 0.25f, 0.25f);
                    Widgets.DrawBox(rect, 2);
                    GUI.color = Color.white;

                    Rect labelRect = new Rect(rect.x + 12f, rect.y + 8f, width - 24f, 24f);
                    Text.Font = GameFont.Small;
                    GUI.color = new Color(1f, 0.4f, 0.4f);
                    Widgets.Label(labelRect, "Squad Incapacitated (Relief Required)");
                    GUI.color = Color.white;
                }
            }
        }
    }
}
