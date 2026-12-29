using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches for RimWorld: Odyssey gravship launch and landing screen shake.
/// Suppresses or scales down camera shake effects when gravship motion reduction is enabled,
/// integrating with existing accessibility settings (reduceShroudMotion) and the exposed
/// reduceGravshipScreenShake mod setting, while strictly preserving default camera behavior when inactive.
/// </summary>
public static class GravshipScreenShake_Patch
{
    [ThreadStatic]
    private static bool isInGravshipCutscene;

    /// <summary>
    /// Tracks whether a gravship takeoff or landing cutscene is currently executing.
    /// </summary>
    public static bool IsInGravshipCutscene
    {
        get => isInGravshipCutscene;
        internal set => isInGravshipCutscene = value;
    }

    /// <summary>
    /// Test override for screen-shake suppression policy. When set, bypasses GeoscapeMod.Settings.
    /// </summary>
    internal static bool? ScreenShakeSuppressionOverride { get; set; }

    /// <summary>
    /// Test override for screen-shake scale factor (0.0f to 1.0f).
    /// </summary>
    internal static float? ScreenShakeScaleFactorOverride { get; set; }

    /// <summary>
    /// Resets all static overrides and scoped state between test runs.
    /// </summary>
    public static void ResetStaticState()
    {
        ScreenShakeSuppressionOverride = null;
        ScreenShakeScaleFactorOverride = null;
        isInGravshipCutscene = false;
    }

    /// <summary>
    /// Evaluates whether gravship screen-shake should be suppressed, taking into account test overrides,
    /// the explicit reduceGravshipScreenShake setting, and the global reduceShroudMotion accessibility option.
    /// </summary>
    public static bool ShouldSuppressGravshipScreenShake()
    {
        if (ScreenShakeSuppressionOverride.HasValue)
        {
            return ScreenShakeSuppressionOverride.Value;
        }

        GeoscapeSettings? settings = GeoscapeMod.Settings;
        if (settings == null)
        {
            return false;
        }

        return settings.EffectiveGravshipScreenShakeReduction;
    }

    /// <summary>
    /// Returns the effective multiplier (0.0f = fully suppressed, 1.0f = full shake) applied to gravship camera shake.
    /// </summary>
    public static float ScreenShakeScaleFactor
    {
        get
        {
            if (ScreenShakeScaleFactorOverride.HasValue)
            {
                return Math.Clamp(ScreenShakeScaleFactorOverride.Value, 0f, 1f);
            }

            return ShouldSuppressGravshipScreenShake() ? 0f : 1f;
        }
    }

    /// <summary>
    /// Filtered camera shake invocation used by transpiled gravship launch and landing cutscene sequences.
    /// </summary>
    public static void DoGravshipShake(CameraShaker? shaker, float mag, int durationTicks)
    {
        if (shaker == null)
        {
            return;
        }

        float factor = ScreenShakeScaleFactor;
        if (factor <= 0f)
        {
            return;
        }

        shaker.DoShake(mag * factor, durationTicks);
    }

    internal static IEnumerable<CodeInstruction> TranspileGravshipCutscene(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo? targetMethod = AccessTools.Method(
            typeof(CameraShaker),
            nameof(CameraShaker.DoShake),
            new[] { typeof(float), typeof(int) });

        MethodInfo? replacementMethod = AccessTools.Method(
            typeof(GravshipScreenShake_Patch),
            nameof(DoGravshipShake),
            new[] { typeof(CameraShaker), typeof(float), typeof(int) });

        if (targetMethod == null || replacementMethod == null)
        {
            foreach (CodeInstruction inst in instructions)
            {
                yield return inst;
            }

            yield break;
        }

        foreach (CodeInstruction inst in instructions)
        {
            if (inst.Calls(targetMethod))
            {
                inst.opcode = OpCodes.Call;
                inst.operand = replacementMethod;
            }

            yield return inst;
        }
    }

    [HarmonyPatch(typeof(WorldComponent_GravshipController), "BeginTakeoffCutscene")]
    public static class WorldComponent_GravshipController_BeginTakeoffCutscene_Patch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            IsInGravshipCutscene = true;
        }

        [HarmonyFinalizer]
        public static void Finalizer()
        {
            IsInGravshipCutscene = false;
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            TranspileGravshipCutscene(instructions);
    }

    [HarmonyPatch(typeof(WorldComponent_GravshipController), "BeginLandingCutscene")]
    public static class WorldComponent_GravshipController_BeginLandingCutscene_Patch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            IsInGravshipCutscene = true;
        }

        [HarmonyFinalizer]
        public static void Finalizer()
        {
            IsInGravshipCutscene = false;
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            TranspileGravshipCutscene(instructions);
    }

    [HarmonyPatch]
    public static class GravshipUtility_ArriveNewMap_Shake_Patch
    {
        [HarmonyTargetMethod]
        public static MethodBase? TargetMethod()
        {
            Type[] nestedTypes = typeof(GravshipUtility).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < nestedTypes.Length; i++)
            {
                Type nested = nestedTypes[i];
                MethodInfo[] methods = nested.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
                for (int j = 0; j < methods.Length; j++)
                {
                    MethodInfo m = methods[j];
                    if (m.Name.Contains("ArriveNewMap") && m.Name.Contains("b__1"))
                    {
                        return m;
                    }
                }
            }

            return null;
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            TranspileGravshipCutscene(instructions);
    }

    [HarmonyPatch(typeof(CameraShaker), nameof(CameraShaker.DoShake), new[] { typeof(float), typeof(int) })]
    public static class CameraShaker_DoShake_GravshipGuard_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref float mag)
        {
            if (IsInGravshipCutscene && ShouldSuppressGravshipScreenShake())
            {
                float factor = ScreenShakeScaleFactor;
                if (factor <= 0f)
                {
                    return false;
                }

                mag *= factor;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(CameraShaker), nameof(CameraShaker.DoShake), new[] { typeof(float) })]
    public static class CameraShaker_DoShakeSingle_GravshipGuard_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref float mag)
        {
            if (IsInGravshipCutscene && ShouldSuppressGravshipScreenShake())
            {
                float factor = ScreenShakeScaleFactor;
                if (factor <= 0f)
                {
                    return false;
                }

                mag *= factor;
            }

            return true;
        }
    }
}
