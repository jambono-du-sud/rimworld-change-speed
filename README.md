# Change Speed (RimWorld 1.6)

Overrides the vanilla **FAST (button 2)** speed with a configurable simulation speed multiplier.

## Use
1. Install the `ChangeSpeed` folder in RimWorld's `Mods` directory.
2. Enable **Change Speed** and restart/load the game.
3. Open **Options > Mod settings > Change Speed** and set the multiplier.
4. Click the vanilla **FAST (button 2)** time control to use the configured multiplier.

The multiplier can be configured from x1 to x1,000,000,000,000. The slider is logarithmic; use the text field to enter an exact value. Very high values can make the game unresponsive or crash. Simulation remains on the game's main thread and is not parallelized.

## Freeze protection
A background watchdog monitors only an active `TickManagerUpdate`. If one update lasts longer than eight seconds, subsequent single-tick calls are skipped and the configured multiplier is reset to x2 when that update returns. Time spent paused or idle in menus is not monitored.

This cannot interrupt a single tick that blocks indefinitely, nor recover from a hard operating-system/game lockup.

## Build
GitHub Actions builds `ChangeSpeed.zip` on pushes to the default branch and on manual workflow dispatch. Download it from the workflow run's Artifacts section.

Target: RimWorld 1.6.
