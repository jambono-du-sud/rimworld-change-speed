using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ChangeSpeed
{
    public class ChangeSpeedSettings : ModSettings
    {
        private const float MaxMultiplier = 1000000000000f;
        public float multiplier = 200f;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref multiplier, "multiplier", 200f);
            multiplier = Mathf.Clamp(
                float.IsNaN(multiplier) || float.IsInfinity(multiplier) ? 2f : multiplier,
                1f, MaxMultiplier);
        }
    }

    public class ChangeSpeedMod : Mod
    {
        private const float MaxMultiplier = 1000000000000f;
        public static ChangeSpeedSettings Settings;

        public ChangeSpeedMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ChangeSpeedSettings>();
            FreezeWatchdog.Start();
            new Harmony("jambono.rimworld.changespeed").PatchAll();
        }

        public override string SettingsCategory() => "Change Speed";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            listing.Label("FAST (button 2) speed: x" + Settings.multiplier.ToString("N0", CultureInfo.InvariantCulture));

            // Logarithmic slider spanning twelve orders of magnitude.
            float exponent = Mathf.Log10(Mathf.Clamp(Settings.multiplier, 1f, MaxMultiplier));
            float newExponent = listing.Slider(exponent, 0f, 12f);
            if (!Mathf.Approximately(exponent, newExponent))
                Settings.multiplier = Mathf.Pow(10f, newExponent);

            listing.Label("Exact multiplier (1 to 1,000,000,000,000):");
            Rect field = listing.GetRect(30f);
            string raw = Widgets.TextField(field, Settings.multiplier.ToString("0.##", CultureInfo.InvariantCulture));
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                && !float.IsNaN(parsed) && !float.IsInfinity(parsed))
                Settings.multiplier = Mathf.Clamp(parsed, 1f, MaxMultiplier);

            listing.Label("Click the vanilla speed button 2. The display beside the time controls shows the active multiplier.");
            listing.Label("Freeze protection: if one game update takes more than 8 seconds, extra ticks are aborted and the setting is reset to x2.");
            listing.Label("At extreme speeds the game may hit the 8-second protection and reset to x2. A hard operating-system/game lockup cannot be repaired by a mod.");
            listing.End();
            base.DoSettingsWindowContents(inRect);
        }
    }

    // Replaces the vanilla Fast (button 2) tick-rate multiplier.
    [HarmonyPatch(typeof(TickManager), "get_TickRateMultiplier")]
    public static class FastSpeedMultiplierPatch
    {
        public static void Postfix(TickManager __instance, ref float __result)
        {
            if (__instance.CurTimeSpeed != TimeSpeed.Fast)
                return;
            if (__instance.slower != null && __instance.slower.ForcedNormalSpeed)
                return;

            __result = FreezeWatchdog.AbortRequested ? 2f : ChangeSpeedMod.Settings.multiplier;
        }
    }

    // A background timer can notice that the main game update has stopped advancing.
    // It never touches Unity/RimWorld objects; it only raises a thread-safe flag.
    public static class FreezeWatchdog
    {
        private const double TimeoutSeconds = 8.0;
        private static long lastUpdateTimestamp;
        private static int monitoring;
        private static int abortRequested;
        private static Timer timer;

        public static bool AbortRequested => Volatile.Read(ref abortRequested) != 0;

        public static void Start()
        {
            timer = new Timer(Check, null, 1000, 1000);
        }

        public static void MarkUpdateStarted()
        {
            Interlocked.Exchange(ref lastUpdateTimestamp, Stopwatch.GetTimestamp());
            Volatile.Write(ref monitoring, 1);
        }

        private static void Check(object state)
        {
            if (Volatile.Read(ref monitoring) == 0)
                return;

            long last = Interlocked.Read(ref lastUpdateTimestamp);
            double elapsed = (Stopwatch.GetTimestamp() - last) / (double)Stopwatch.Frequency;
            if (elapsed > TimeoutSeconds)
                Interlocked.Exchange(ref abortRequested, 1);
        }

        public static void ResetAfterSlowUpdate()
        {
            if (!AbortRequested)
                return;

            ChangeSpeedMod.Settings.multiplier = 2f;
            Interlocked.Exchange(ref abortRequested, 0);
            Interlocked.Exchange(ref lastUpdateTimestamp, Stopwatch.GetTimestamp());
        }
    }

    // Heartbeat at the beginning of each game update. If an update stalls, the watchdog
    // causes subsequent DoSingleTick calls in that update to be skipped.
    [HarmonyPatch(typeof(TickManager), "TickManagerUpdate")]
    public static class TickManagerUpdateWatchdogPatch
    {
        public static void Prefix()
        {
            FreezeWatchdog.MarkUpdateStarted();
        }

        public static void Postfix()
        {
            FreezeWatchdog.ResetAfterSlowUpdate();
        }
    }

    [HarmonyPatch(typeof(TickManager), "DoSingleTick")]
    public static class StopTicksAfterFreezePatch
    {
        public static bool Prefix()
        {
            return !FreezeWatchdog.AbortRequested;
        }
    }

    // A persistent, high-contrast readout makes the custom speed obvious in-game.
    [HarmonyPatch(typeof(TimeControls), "DoTimeControlsGUI")]
    public static class SpeedReadoutPatch
    {
        public static void Postfix()
        {
            Rect rect = new Rect(UI.screenWidth - 430f, UI.screenHeight - 72f, 190f, 30f);
            Widgets.DrawBoxSolid(rect, new Color(0.04f, 0.04f, 0.04f, 0.9f));
            GameFont oldFont = Text.Font;
            Text.Font = GameFont.Small;
            string label = FreezeWatchdog.AbortRequested
                ? "SPEED RESETTING..."
                : "SPEED 2 = x" + ChangeSpeedMod.Settings.multiplier.ToString("N0", CultureInfo.InvariantCulture);
            Widgets.Label(rect.ContractedBy(4f), label);
            Text.Font = oldFont;
            if (Mouse.IsOver(rect))
                TooltipHandler.TipRegion(rect, "The vanilla speed-2 button uses this multiplier.");
        }
    }
}