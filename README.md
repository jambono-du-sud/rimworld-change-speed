# Change Speed (RimWorld 1.6)

Adds an extra speed toggle to the lower-right time-control area.

## Use
1. Install the mod folder in RimWorld's Mods directory.
2. Enable Change Speed and restart/load the game.
3. Open Options > Mod settings > Change Speed and set the multiplier.
4. Click the FAST button beside the vanilla time controls to toggle extra simulation ticks.

The multiplier is the number of additional ticks attempted for each normal tick. The setting is intentionally not capped to a gameplay-safe value; extremely large values can make the game unresponsive or crash. The game still runs on the main thread, so this is not parallel simulation.

## Build
GitHub Actions builds ChangeSpeed.zip on pushes to the default branch and on manual workflow dispatch. Download it from the workflow run's Artifacts section.

Target: RimWorld 1.6.
