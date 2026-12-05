using System;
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
            multiplier = Mathf.Clamp(multiplier, 1f, 1000000f);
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
            listing.Label("Extra speed multiplier: " + Settings.multiplier.ToString("0.##") + "x");
            Settings.multiplier = listing.Slider(Settings.multiplier, 1f, 1000000f);
            listing.Label("The extra-speed button runs additional game ticks per update. Very high values can freeze or crash the game.");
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
                int extra = Mathf.Clamp(Mathf.CeilToInt(ChangeSpeedMod.Settings.multiplier) - 1, 0, 1000000);
                for (int i = 0; i < extra; i++)
                {
                    if (Current.Game == null) break;
                    __instance.DoSingleTick();
                }
            }
            finally { runningExtra = false; }
        }
    }

    [StaticConstructorOnStartup]
    public static class ExtraSpeedButton
    {
        public static bool Enabled;
        private static readonly Texture2D Icon = ContentFinder<Texture2D>.Get("UI/Commands/DesirePower", false);
        static ExtraSpeedButton() { LongEventHandler.ExecuteWhenFinished(AddButton); }
        private static void AddButton()
        {
            // The button is injected into the time controls by drawing alongside the existing speed controls.
            Log.Message("[Change Speed] Loaded. Extra-speed toggle is available through the time-control gizmo patch.");
        }
    }

    [HarmonyPatch(typeof(TimeControls), "DoTimeControlsGUI")]
    public static class TimeControlsPatch
    {
        public static void Postfix()
        {
            // Draw a compact toggle adjacent to the vanilla time controls.
            Rect rect = new Rect(UI.screenWidth - 250f, UI.screenHeight - 38f, 62f, 28f);
            string label = ExtraSpeedButton.Enabled ? "FAST ON" : "FAST x" + ChangeSpeedMod.Settings.multiplier.ToString("0.#");
            if (Widgets.ButtonText(rect, label)) ExtraSpeedButton.Enabled = !ExtraSpeedButton.Enabled;
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, "Toggle additional game ticks. Configure the multiplier in Mod Settings.");
        }
    }
}
