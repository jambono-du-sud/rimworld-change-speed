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
        private const float MaxMultiplier = 1e30f;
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
        private const float MaxMultiplier = 1e30f;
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

            // Logarithmic slider spanning thirty orders of magnitude.
            float exponent = Mathf.Log10(Mathf.Clamp(Settings.multiplier, 1f, MaxMultiplier));
            float newExponent = listing.Slider(exponent, 0f, 30f);
            if (!Mathf.Approximately(exponent, newExponent))
                Settings.multiplier = Mathf.Pow(10f, newExponent);

            listing.Label("Exact multiplier (1 to 1e30):");
            Rect field = listing.GetRect(30f);
            string raw = Widgets.TextField(field, Settings.multiplier.ToString("0.##", CultureInfo.InvariantCulture));
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                && !float.IsNaN(parsed) && !float.IsInfinity(parsed))
                Settings.multiplier = Mathf.Clamp(parsed, 1f, MaxMultiplier);

            listing.Label("Click the vanilla speed button 2 to use this multiplier.");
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
        private static readonly object Sync = new object();
        private static long lastUpdateTimestamp;
        private static bool monitoring;
        private static int abortRequested;
        private static bool started;
        private static Timer timer;

        // This property is read for every attempted game tick, so keep it lock-free.
        public static bool AbortRequested => Volatile.Read(ref abortRequested) != 0;

        public static void Start()
        {
            lock (Sync)
            {
                if (started)
                    return;

                started = true;
                timer = new Timer(Check, null, 1000, 1000);
            }
        }

        // Monitoring is active only while TickManagerUpdate is executing.
        // This prevents an idle or paused game from triggering the watchdog.
        public static void MarkUpdateStarted()
        {
            lock (Sync)
            {
                lastUpdateTimestamp = Stopwatch.GetTimestamp();
                monitoring = true;
            }
        }

        private static void Check(object state)
        {
            lock (Sync)
            {
                if (!monitoring || Volatile.Read(ref abortRequested) != 0)
                    return;

                double elapsed =
                    (Stopwatch.GetTimestamp() - lastUpdateTimestamp)
                    / (double)Stopwatch.Frequency;

                if (elapsed > TimeoutSeconds)
                    Volatile.Write(ref abortRequested, 1);
            }
        }

        public static void ResetAfterUpdate()
        {
            lock (Sync)
            {
                monitoring = false;

                if (Volatile.Read(ref abortRequested) == 0)
                    return;

                // Preserve the existing fallback behavior after a genuinely
                // overlong game update.
                ChangeSpeedMod.Settings.multiplier = 2f;
                Volatile.Write(ref abortRequested, 0);
            }
        }
    }

    // Replaces the vanilla frame-time-limited update loop.
    // Vanilla stops ticking after about 45 ms to protect frame responsiveness.
    // This version keeps the tick-count limit but removes the elapsed-time limit.
    // The watchdog still aborts an overlong update after 8 seconds.
    [HarmonyPatch(typeof(TickManager), "TickManagerUpdate")]
    public static class TickManagerUpdateWatchdogPatch
    {
        private static readonly System.Reflection.FieldInfo RealTimeField =
            AccessTools.Field(typeof(TickManager), "realTimeToTickThrough");
        private static readonly System.Reflection.MethodInfo CurTimePerTickGetter =
            AccessTools.PropertyGetter(typeof(TickManager), "CurTimePerTick");

        public static bool Prefix(TickManager __instance)
        {
            FreezeWatchdog.MarkUpdateStarted();

            if (__instance.Paused)
                return false;

            float curTimePerTick = (float)CurTimePerTickGetter.Invoke(__instance, null);
            float realTimeToTickThrough = (float)RealTimeField.GetValue(__instance);

            if (Mathf.Abs(Time.deltaTime - curTimePerTick) < curTimePerTick * 0.1f)
                realTimeToTickThrough += curTimePerTick;
            else
                realTimeToTickThrough += Time.deltaTime;

            int num = 0;
            float tickRateMultiplier = __instance.TickRateMultiplier;

            // Deliberately no vanilla ~45 ms stopwatch cutoff.
            // Stop only when the requested tick budget is reached, the game pauses,
            // or the freeze watchdog requests an abort.
            while (realTimeToTickThrough > 0f
                && (float)num < tickRateMultiplier * 2f
                && !FreezeWatchdog.AbortRequested)
            {
                __instance.DoSingleTick();
                realTimeToTickThrough -= curTimePerTick;
                num++;

                if (__instance.Paused)
                    break;
            }

            if (realTimeToTickThrough > 0f)
                realTimeToTickThrough = 0f;

            RealTimeField.SetValue(__instance, realTimeToTickThrough);
            return false; // Skip vanilla TickManagerUpdate.
        }

        public static void Postfix()
        {
            FreezeWatchdog.ResetAfterUpdate();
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
}