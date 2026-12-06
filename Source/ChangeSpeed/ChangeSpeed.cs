using System.Globalization;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ChangeSpeed
{
    public class ChangeSpeedSettings : ModSettings
    {
        public float multiplier = 200f;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref multiplier, "multiplier", 200f);
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 1f)
                multiplier = 1f;
        }
    }

    public class ChangeSpeedMod : Mod
    {
        public static ChangeSpeedSettings Settings;

        public ChangeSpeedMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ChangeSpeedSettings>();
            new Harmony("jambono.rimworld.changespeed").PatchAll();
        }

        public override string SettingsCategory() => "Change Speed";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            listing.Label("Vanilla speed 2 multiplier: x" + Settings.multiplier.ToString("0.##"));
            if (Settings.multiplier <= 1000f)
                Settings.multiplier = listing.Slider(Settings.multiplier, 1f, 1000f);
            else
                listing.Label("Current value is above the slider range.");

            listing.Label("Exact multiplier (you can enter 200, 1000, or a larger value):");
            Rect field = listing.GetRect(30f);
            string raw = Widgets.TextField(field, Settings.multiplier.ToString("R", CultureInfo.InvariantCulture));
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                && !float.IsNaN(parsed) && !float.IsInfinity(parsed) && parsed >= 1f)
                Settings.multiplier = parsed;

            listing.Label("Click the game's normal speed-2 button to use this multiplier. Other speed buttons are unchanged.");
            listing.Label("There is no configured upper limit. Very high values can make the game freeze or become unresponsive.");
            listing.End();
            base.DoSettingsWindowContents(inRect);
        }
    }

    // Replace the game's normal Fast (the button labelled 2) tick-rate multiplier.
    // The vanilla TickManager still runs every simulation system and retains its normal
    // pause / forced-normal-speed behaviour.
    [HarmonyPatch(typeof(TickManager), "get_TickRateMultiplier")]
    public static class FastSpeedMultiplierPatch
    {
        public static void Postfix(TickManager __instance, ref float __result)
        {
            if (__instance.CurTimeSpeed != TimeSpeed.Fast)
                return;

            if (__instance.slower != null && __instance.slower.ForcedNormalSpeed)
                return;

            float configured = ChangeSpeedMod.Settings.multiplier;
            if (!float.IsNaN(configured) && !float.IsInfinity(configured) && configured >= 1f)
                __result = configured;
        }
    }
}