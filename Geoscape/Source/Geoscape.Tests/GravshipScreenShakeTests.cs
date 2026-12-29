using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Patches;
using RimWorld;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class GravshipScreenShakeTests
{
    private static readonly MethodInfo MockTargetMethod =
        AccessTools.Method(typeof(CameraShaker), nameof(CameraShaker.DoShake), new[] { typeof(float), typeof(int) })!;

    [TestInitialize]
    public void Setup()
    {
        GeoscapeTestHarness.ResetAllStaticState();
        GeoscapeTestHarness.EnsureEnvironmentInitialised();

        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        var tickManager = (TickManager)RuntimeHelpers.GetUninitializedObject(typeof(TickManager));
        AccessTools.Field(typeof(TickManager), "ticksGameInt")?.SetValue(tickManager, 100);
        AccessTools.Field(typeof(Game), "tickManager")?.SetValue(game, tickManager);
        AccessTools.Field(typeof(Current), "gameInt")?.SetValue(null, game);

        GeoscapeMod.Settings.reduceGravshipScreenShake = false;
        GeoscapeMod.Settings.reduceShroudMotion = false;
    }

    [TestCleanup]
    public void Cleanup()
    {
        AccessTools.Field(typeof(Current), "gameInt")?.SetValue(null, null);
        GeoscapeTestHarness.ResetAllStaticState();
    }

    private static CameraShaker CreateTestCameraShaker()
    {
        var shaker = (CameraShaker)RuntimeHelpers.GetUninitializedObject(typeof(CameraShaker));
        var extType = typeof(CameraShaker).Assembly.GetType("Verse.ExtendedShakeRequest");
        if (extType != null)
        {
            var listType = typeof(List<>).MakeGenericType(extType);
            AccessTools.Field(typeof(CameraShaker), "extendedShakeRequests")?.SetValue(shaker, Activator.CreateInstance(listType));
            AccessTools.Field(typeof(CameraShaker), "unpausedExtendedShakeRequests")?.SetValue(shaker, Activator.CreateInstance(listType));
        }

        return shaker;
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, true)]
    [DataRow(false, true, true)]
    [DataRow(true, true, true)]
    public void ShouldSuppressGravshipScreenShake_EvaluatesSettingsCombinations(
        bool reduceGravshipScreenShake,
        bool reduceShroudMotion,
        bool expectedSuppressed)
    {
        GeoscapeMod.Settings.reduceGravshipScreenShake = reduceGravshipScreenShake;
        GeoscapeMod.Settings.reduceShroudMotion = reduceShroudMotion;

        bool actual = GravshipScreenShake_Patch.ShouldSuppressGravshipScreenShake();
        Assert.AreEqual(expectedSuppressed, actual);
        Assert.AreEqual(expectedSuppressed, GeoscapeMod.Settings.EffectiveGravshipScreenShakeReduction);
    }

    [TestMethod]
    public void ShouldSuppressGravshipScreenShake_HonorsStaticOverride()
    {
        GeoscapeMod.Settings.reduceGravshipScreenShake = false;
        GeoscapeMod.Settings.reduceShroudMotion = false;

        GravshipScreenShake_Patch.ScreenShakeSuppressionOverride = true;
        Assert.IsTrue(GravshipScreenShake_Patch.ShouldSuppressGravshipScreenShake());

        GravshipScreenShake_Patch.ScreenShakeSuppressionOverride = false;
        Assert.IsFalse(GravshipScreenShake_Patch.ShouldSuppressGravshipScreenShake());

        GravshipScreenShake_Patch.ScreenShakeSuppressionOverride = null;
        Assert.IsFalse(GravshipScreenShake_Patch.ShouldSuppressGravshipScreenShake());
    }

    [TestMethod]
    public void ScreenShakeScaleFactor_DefaultsToOneWhenInactive_ZeroWhenSuppressed()
    {
        GeoscapeMod.Settings.reduceGravshipScreenShake = false;
        GeoscapeMod.Settings.reduceShroudMotion = false;
        Assert.AreEqual(1.0f, GravshipScreenShake_Patch.ScreenShakeScaleFactor, 0.001f);

        GeoscapeMod.Settings.reduceGravshipScreenShake = true;
        Assert.AreEqual(0.0f, GravshipScreenShake_Patch.ScreenShakeScaleFactor, 0.001f);

        GravshipScreenShake_Patch.ScreenShakeScaleFactorOverride = 0.35f;
        Assert.AreEqual(0.35f, GravshipScreenShake_Patch.ScreenShakeScaleFactor, 0.001f);

        GravshipScreenShake_Patch.ScreenShakeScaleFactorOverride = 1.5f;
        Assert.AreEqual(1.0f, GravshipScreenShake_Patch.ScreenShakeScaleFactor, 0.001f, "Values above 1.0f clamp to 1.0f");

        GravshipScreenShake_Patch.ScreenShakeScaleFactorOverride = -0.5f;
        Assert.AreEqual(0.0f, GravshipScreenShake_Patch.ScreenShakeScaleFactor, 0.001f, "Values below 0.0f clamp to 0.0f");
    }

    [TestMethod]
    public void DoGravshipShake_SuppressesShakeWhenReductionEnabled()
    {
        CameraShaker shaker = CreateTestCameraShaker();

        GeoscapeMod.Settings.reduceGravshipScreenShake = true;
        GravshipScreenShake_Patch.DoGravshipShake(shaker, 0.2f, 120);

        var requests = (System.Collections.IList)AccessTools.Field(typeof(CameraShaker), "extendedShakeRequests")!.GetValue(shaker)!;
        Assert.AreEqual(0, requests.Count, "No camera shake request must be enqueued when suppression is active.");
    }

    [TestMethod]
    public void DoGravshipShake_PreservesDefaultShakeWhenReductionDisabled()
    {
        CameraShaker shaker = CreateTestCameraShaker();

        GeoscapeMod.Settings.reduceGravshipScreenShake = false;
        GeoscapeMod.Settings.reduceShroudMotion = false;
        GravshipScreenShake_Patch.DoGravshipShake(shaker, 0.2f, 120);

        var requests = (System.Collections.IList)AccessTools.Field(typeof(CameraShaker), "extendedShakeRequests")!.GetValue(shaker)!;
        Assert.AreEqual(1, requests.Count, "Camera shake request must be enqueued when reduction is inactive.");

        object request = requests[0]!;
        float mag = (float)AccessTools.Field(request.GetType(), "mag")!.GetValue(request)!;
        Assert.AreEqual(0.2f, mag, 0.0001f, "Camera shake must execute normally with original magnitude when reduction is inactive.");
    }

    [TestMethod]
    public void DoGravshipShake_AppliesPartialScalingWhenConfigured()
    {
        CameraShaker shaker = CreateTestCameraShaker();

        GravshipScreenShake_Patch.ScreenShakeScaleFactorOverride = 0.5f;
        GravshipScreenShake_Patch.DoGravshipShake(shaker, 0.2f, 120);

        var requests = (System.Collections.IList)AccessTools.Field(typeof(CameraShaker), "extendedShakeRequests")!.GetValue(shaker)!;
        Assert.AreEqual(1, requests.Count);

        object request = requests[0]!;
        float mag = (float)AccessTools.Field(request.GetType(), "mag")!.GetValue(request)!;
        Assert.AreEqual(0.1f, mag, 0.0001f, "Camera shake magnitude must scale down proportionately.");
    }

    [TestMethod]
    public void DoGravshipShake_SafelyHandlesNullShaker()
    {
        GravshipScreenShake_Patch.DoGravshipShake(null, 0.2f, 120);
    }

    [TestMethod]
    public void CameraShakerGuard_PreservesNonGravshipShakeRegardlessOfSettings()
    {
        GeoscapeMod.Settings.reduceGravshipScreenShake = true;
        GeoscapeMod.Settings.reduceShroudMotion = true;
        GravshipScreenShake_Patch.IsInGravshipCutscene = false;

        float mag = 0.8f;
        bool shouldRun = GravshipScreenShake_Patch.CameraShaker_DoShake_GravshipGuard_Patch.Prefix(ref mag);

        Assert.IsTrue(shouldRun, "Non-gravship camera shake must never be intercepted.");
        Assert.AreEqual(0.8f, mag, 0.0001f, "Magnitude must be unaffected outside gravship cutscene.");

        float magSingle = 0.5f;
        bool shouldRunSingle = GravshipScreenShake_Patch.CameraShaker_DoShakeSingle_GravshipGuard_Patch.Prefix(ref magSingle);
        Assert.IsTrue(shouldRunSingle, "Non-gravship single-parameter shake must never be intercepted.");
        Assert.AreEqual(0.5f, magSingle, 0.0001f);
    }

    [TestMethod]
    public void CameraShakerGuard_InterceptsAndSuppressesShakeInsideCutsceneWhenReductionActive()
    {
        GeoscapeMod.Settings.reduceGravshipScreenShake = true;
        GravshipScreenShake_Patch.IsInGravshipCutscene = true;

        float mag = 0.2f;
        bool shouldRun = GravshipScreenShake_Patch.CameraShaker_DoShake_GravshipGuard_Patch.Prefix(ref mag);

        Assert.IsFalse(shouldRun, "Prefix must return false to suppress shake during gravship cutscene when reduction is active.");

        float magSingle = 0.2f;
        bool shouldRunSingle = GravshipScreenShake_Patch.CameraShaker_DoShakeSingle_GravshipGuard_Patch.Prefix(ref magSingle);
        Assert.IsFalse(shouldRunSingle, "Single-parameter prefix must return false to suppress shake.");
    }

    [TestMethod]
    public void CameraShakerGuard_AllowsShakeInsideCutsceneWhenReductionInactive()
    {
        GeoscapeMod.Settings.reduceGravshipScreenShake = false;
        GeoscapeMod.Settings.reduceShroudMotion = false;
        GravshipScreenShake_Patch.IsInGravshipCutscene = true;

        float mag = 0.2f;
        bool shouldRun = GravshipScreenShake_Patch.CameraShaker_DoShake_GravshipGuard_Patch.Prefix(ref mag);

        Assert.IsTrue(shouldRun, "Prefix must return true when reduction is inactive.");
        Assert.AreEqual(0.2f, mag, 0.0001f, "Magnitude must be unchanged.");
    }

    [TestMethod]
    public void TranspileGravshipCutscene_SubstitutesDoShakeWithDoGravshipShake()
    {
        List<CodeInstruction> mockInstructions = new()
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldc_R4, 0.2f),
            new CodeInstruction(OpCodes.Ldc_I4, 120),
            new CodeInstruction(OpCodes.Callvirt, MockTargetMethod),
            new CodeInstruction(OpCodes.Ret)
        };

        List<CodeInstruction> transpiled = GravshipScreenShake_Patch.TranspileGravshipCutscene(mockInstructions).ToList();

        Assert.AreEqual(mockInstructions.Count, transpiled.Count);
        CodeInstruction replaced = transpiled[3];
        Assert.AreEqual(OpCodes.Call, replaced.opcode);
        MethodInfo expectedReplacement = AccessTools.Method(
            typeof(GravshipScreenShake_Patch),
            nameof(GravshipScreenShake_Patch.DoGravshipShake),
            new[] { typeof(CameraShaker), typeof(float), typeof(int) })!;
        Assert.AreEqual(expectedReplacement, replaced.operand);
    }

    [TestMethod]
    public void CutsceneTargetMethods_VerifyTargetSignaturesExistInOdyssey()
    {
        MethodInfo? takeoffMethod = AccessTools.Method(typeof(WorldComponent_GravshipController), "BeginTakeoffCutscene");
        Assert.IsNotNull(takeoffMethod, "WorldComponent_GravshipController.BeginTakeoffCutscene must exist.");

        MethodInfo? landingMethod = AccessTools.Method(typeof(WorldComponent_GravshipController), "BeginLandingCutscene");
        Assert.IsNotNull(landingMethod, "WorldComponent_GravshipController.BeginLandingCutscene must exist.");

        MethodBase? arriveMapLambda = GravshipScreenShake_Patch.GravshipUtility_ArriveNewMap_Shake_Patch.TargetMethod();
        Assert.IsNotNull(arriveMapLambda, "GravshipUtility ArriveNewMap arrival shake target must be resolvable.");
    }

    [TestMethod]
    public void CutsceneCutsceneState_LifecycleTracksScopedFlagCleanly()
    {
        Assert.IsFalse(GravshipScreenShake_Patch.IsInGravshipCutscene);

        GravshipScreenShake_Patch.WorldComponent_GravshipController_BeginTakeoffCutscene_Patch.Prefix();
        Assert.IsTrue(GravshipScreenShake_Patch.IsInGravshipCutscene);

        GravshipScreenShake_Patch.WorldComponent_GravshipController_BeginTakeoffCutscene_Patch.Finalizer();
        Assert.IsFalse(GravshipScreenShake_Patch.IsInGravshipCutscene);

        GravshipScreenShake_Patch.WorldComponent_GravshipController_BeginLandingCutscene_Patch.Prefix();
        Assert.IsTrue(GravshipScreenShake_Patch.IsInGravshipCutscene);

        GravshipScreenShake_Patch.WorldComponent_GravshipController_BeginLandingCutscene_Patch.Finalizer();
        Assert.IsFalse(GravshipScreenShake_Patch.IsInGravshipCutscene);
    }

    [TestMethod]
    public void GeoscapeSettings_ResetToDefaults_RestoresGravshipScreenShakeDefault()
    {
        GeoscapeMod.Settings.reduceGravshipScreenShake = true;
        GeoscapeMod.Settings.ResetToDefaults();
        Assert.IsFalse(GeoscapeMod.Settings.reduceGravshipScreenShake, "ResetToDefaults must restore reduceGravshipScreenShake to false.");
    }

    [TestMethod]
    public void GravshipScreenShakeLocalization_KeysExistAndProvideFallback()
    {
        const string labelKey = "PV_Settings_OdysseyReduceScreenShake";
        const string descKey = "PV_Settings_OdysseyReduceScreenShake_Desc";

        string label = ProjectVigilance.Core.Localization.VigilanceLoc.Tr(labelKey, "Reduce Gravship Screen-Shake");
        string desc = ProjectVigilance.Core.Localization.VigilanceLoc.Tr(
            descKey,
            "Suppresses intense camera shaking during Odyssey gravship takeoff and landing sequences. Automatically active when Reduce Shroud Motion is enabled.");

        Assert.IsFalse(string.IsNullOrWhiteSpace(label), "Label string must not be empty.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(desc), "Desc string must not be empty.");
        Assert.IsTrue(label.Contains("Gravship", System.StringComparison.OrdinalIgnoreCase) || label.Contains("Shake", System.StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void GravshipScreenShakeLocalization_KeyedXmlContainsRequiredEntries()
    {
        string? repoRoot = null;
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")) &&
                Directory.Exists(Path.Combine(dir.FullName, "Geoscape")))
            {
                repoRoot = dir.FullName;
                break;
            }
            dir = dir.Parent;
        }

        Assert.IsNotNull(repoRoot, "Repo root must be resolved.");
        string xmlPath = Path.Combine(repoRoot, "Geoscape", "1.7", "Languages", "English", "Keyed", "Geoscape_Settings.xml");
        Assert.IsTrue(File.Exists(xmlPath), "Geoscape_Settings.xml must exist.");

        XDocument doc = XDocument.Load(xmlPath);
        XElement? labelElem = doc.Root?.Element("PV_Settings_OdysseyReduceScreenShake");
        XElement? descElem = doc.Root?.Element("PV_Settings_OdysseyReduceScreenShake_Desc");

        Assert.IsNotNull(labelElem, "PV_Settings_OdysseyReduceScreenShake element must exist in XML.");
        Assert.IsNotNull(descElem, "PV_Settings_OdysseyReduceScreenShake_Desc element must exist in XML.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(labelElem.Value));
        Assert.IsFalse(string.IsNullOrWhiteSpace(descElem.Value));
    }
}
