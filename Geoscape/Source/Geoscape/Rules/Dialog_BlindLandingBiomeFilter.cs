using System;
using System.Collections.Generic;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Core.UI;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ProjectVigilance.Geoscape.Rules;

/// <summary>
/// Compact modal dialog letting players whitelist or exclude biomes for blind/automated landfall
/// without exposing planetary coordinates, neighbouring tiles, or map previews.
/// </summary>
public sealed class Dialog_BlindLandingBiomeFilter : Window
{
    private readonly GeoscapeSettings settings;
    private readonly List<BiomeDef> biomes;
    private Vector2 scrollPosition = Vector2.zero;

    public override Vector2 InitialSize => new(460f, 520f);

    public Dialog_BlindLandingBiomeFilter(GeoscapeSettings settings)
    {
        this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        settings.blindLandingExcludedBiomes ??= new List<string>();
        biomes = StartingSiteFeedbackUtility.GetSettleableBiomes();

        doCloseX = true;
        absorbInputAroundWindow = true;
        forcePause = true;
        closeOnClickedOutside = true;
    }

    public override void PostClose()
    {
        base.PostClose();
        settings.Write();
    }

    public override void DoWindowContents(Rect inRect)
    {
        using (new VigilanceUiWidgets.ImguiStateScope())
        {
            float y = inRect.y;

            Text.Font = GameFont.Medium;
            Widgets.Label(
                new Rect(inRect.x, y, inRect.width, 30f),
                VigilanceLoc.Tr("PV_BiomeFilter_DialogTitle", "Drop-Zone Biome Filter"));
            y += 32f;

            Text.Font = GameFont.Small;
            GUI.color = new Color(0.80f, 0.88f, 0.94f);
            string desc = VigilanceLoc.Tr(
                "PV_BiomeFilter_DialogDesc",
                "Checked biomes are eligible for automated blind landfall. Exact coordinates, neighbouring tiles, and map previews remain hidden.");
            float descHeight = Text.CalcHeight(desc, inRect.width);
            Widgets.Label(new Rect(inRect.x, y, inRect.width, descHeight), desc);
            GUI.color = Color.white;
            y += descHeight + 8f;

            // Preset buttons
            float halfWidth = (inRect.width - 8f) * 0.5f;
            Rect allowAllRect = new(inRect.x, y, halfWidth, 28f);
            Rect excludeExtremeRect = new(inRect.x + halfWidth + 8f, y, halfWidth, 28f);

            if (Widgets.ButtonText(allowAllRect, VigilanceLoc.Tr("PV_BiomeFilter_AllowAll", "Allow All Biomes")))
            {
                settings.blindLandingExcludedBiomes.Clear();
                SoundDefOf.Click?.PlayOneShotOnCamera();
            }

            if (Widgets.ButtonText(excludeExtremeRect, VigilanceLoc.Tr("PV_BiomeFilter_ExcludeExtreme", "Exclude Extreme")))
            {
                settings.blindLandingExcludedBiomes.Clear();
                for (int i = 0; i < StartingSiteFeedbackUtility.ExtremeBiomeDefNames.Length; i++)
                {
                    settings.blindLandingExcludedBiomes.Add(StartingSiteFeedbackUtility.ExtremeBiomeDefNames[i]);
                }
                SoundDefOf.Click?.PlayOneShotOnCamera();
            }

            y += 34f;
            Widgets.DrawLineHorizontal(inRect.x, y, inRect.width);
            y += 6f;

            // Scrollable biome list
            float footerHeight = 44f;
            float listHeight = Mathf.Max(80f, inRect.yMax - y - footerHeight);
            Rect listOuterRect = new(inRect.x, y, inRect.width, listHeight);

            if (biomes.Count == 0)
            {
                GUI.color = VigilanceUiWidgets.DisabledTextColor;
                Widgets.Label(
                    listOuterRect,
                    VigilanceLoc.Tr("PV_BiomeFilter_NoBiomesFound", "No settleable biomes loaded."));
                GUI.color = Color.white;
            }
            else
            {
                const float rowHeight = 28f;
                float contentHeight = biomes.Count * rowHeight;
                bool needsScroll = contentHeight > listOuterRect.height;
                Rect viewRect = new(0f, 0f, listOuterRect.width - (needsScroll ? 16f : 0f), contentHeight);

                Widgets.BeginScrollView(listOuterRect, ref scrollPosition, viewRect);
                for (int i = 0; i < biomes.Count; i++)
                {
                    BiomeDef biome = biomes[i];
                    Rect rowRect = new(0f, i * rowHeight, viewRect.width, rowHeight);
                    if (i % 2 == 1)
                    {
                        Widgets.DrawLightHighlight(rowRect);
                    }

                    bool isAllowed = !StartingSiteFeedbackUtility.IsBiomeExcludedForBlindLanding(
                        biome.defName,
                        settings.blindLandingExcludedBiomes);
                    bool newAllowed = isAllowed;
                    Widgets.CheckboxLabeled(rowRect.ContractedBy(4f, 0f), biome.LabelCap, ref newAllowed);

                    if (!string.IsNullOrEmpty(biome.description))
                    {
                        TooltipHandler.TipRegion(rowRect, biome.description);
                    }

                    if (newAllowed != isAllowed)
                    {
                        SetBiomeAllowed(biome.defName, newAllowed);
                    }
                }
                Widgets.EndScrollView();
            }

            // Footer summary & close button
            float footerY = inRect.yMax - 34f;
            Widgets.DrawLineHorizontal(inRect.x, footerY - 6f, inRect.width);

            int excludedCount = settings.blindLandingExcludedBiomes.Count;
            string summary = excludedCount == 0
                ? VigilanceLoc.Tr("PV_BiomeFilter_SummaryAll", "All settleable biomes allowed")
                : VigilanceLoc.Tr("PV_BiomeFilter_SummaryExcluded", "{0} biome(s) excluded", excludedCount.ToString());

            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = new Color(0.75f, 0.88f, 0.96f);
            Widgets.Label(new Rect(inRect.x, footerY, inRect.width - 110f, 30f), summary);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;

            if (Widgets.ButtonText(new Rect(inRect.xMax - 104f, footerY, 104f, 30f), VigilanceLoc.Tr("PV_BiomeFilter_Close", "Close")))
            {
                Close();
            }
        }
    }

    private void SetBiomeAllowed(string biomeDefName, bool allowed)
    {
        if (allowed)
        {
            settings.blindLandingExcludedBiomes.RemoveAll(
                entry => string.Equals(entry, biomeDefName, StringComparison.OrdinalIgnoreCase));
        }
        else if (!StartingSiteFeedbackUtility.IsBiomeExcludedForBlindLanding(biomeDefName, settings.blindLandingExcludedBiomes))
        {
            settings.blindLandingExcludedBiomes.Add(biomeDefName);
        }
    }
}
