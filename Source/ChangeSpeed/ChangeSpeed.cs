using System.Globalization;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace ChangeSpeed
{
    public class ChangeSpeedSettings : ModSettings
    {
        public float multiplier = 10f;
        public override void ExposeData()
        {
            Scribe_Values.Look(ref multiplier, "multiplier", 10f);
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 1f) multiplier = 1f;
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
            listing.Label("Extra speed multiplier (x): " + Settings.multiplier.ToString("0.##"));
            Settings.multiplier = listing.Slider(Settings.multiplier, 1f, 1000f);
            listing.Label("Enter a larger value for speeds above the slider range:");
            Rect field = listing.GetRect(30f);
            string raw = Widgets.TextField(field, Settings.multiplier.ToString("R", CultureInfo.InvariantCulture));
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed) && parsed >= 1f)
                Settings.multiplier = parsed;
            listing.Label("No gameplay speed ceiling is applied. Extreme values can make the game unresponsive or crash.");
            listing.End();
            base.DoSettingsWindowContents(inRect);
        }
    }

    [HarmonyPatch(typeof(TickManager), "DoSingleTick")]
    public static class TickManagerExtraTicksPatch
    {
        private static bool runningExtra;
        public static void Postfix(TickManager __instance)
        {
            if (runningExtra || !ExtraSpeedButton.Enabled || Current.Game == null) return;
            runningExtra = true;
            try
            {
                // One normal tick has already happened. Run the remaining ticks synchronously.
                // Deliberately no per-frame/FPS ceiling: very large values can stall the main thread.
                for (double i = 1d; i < ChangeSpeedMod.Settings.multiplier; i += 1d)
                {
                    if (Current.Game == null) break;
                    __instance.DoSingleTick();
                }
            }
            finally { runningExtra = false; }
        }
    }

    [HarmonyPatch(typeof(TimeControls), "DoTimeControlsGUI")]
    public static class TimeControlsPatch
    {
        public static void Postfix()
        {
            Rect rect = new Rect(UI.screenWidth - 250f, UI.screenHeight - 38f, 78f, 28f);
            string label = ExtraSpeedButton.Enabled ? "FAST ON" : "FAST x" + ChangeSpeedMod.Settings.multiplier.ToString("0.#");
            if (Widgets.ButtonText(rect, label)) ExtraSpeedButton.Enabled = !ExtraSpeedButton.Enabled;
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, "Toggle additional simulation ticks. Configure the multiplier in Mod Settings.");
        }
    }

    public static class ExtraSpeedButton
    {
        public static bool Enabled;
    }
}
