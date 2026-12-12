FARMING MULTIPLIERS 0.1.2
for Melvor Idle 2 (tested on 0.11.8-alpha.1), needs Melvor Mod Loader 0.2.0+

Private mod. Not published to Nexus and kept out of the modpack.

WHAT'S NEW IN 0.1.2
  - Mill speed is now a setting (1x to 10x, default 5x), shown beside the crop
    multiplier in Mod Viewer.

WHAT'S NEW IN 0.1.1
  - Speedy Mill is now part of this mod. Do not run both: the mill speed and the
    crop multiplier live here.

Two Farming bonuses in one place:

  - Grain mill: produces faster. The mill speed multiplier cuts the mill's
    interval by that factor: 5x turns a 5 minute cycle into 1 minute
    (300,000 ms -> 60,000 ms). Default 5x, the old Speedy Mill speed.
  - Crop output: multiplies the items every Farming harvest gives, so
    allotments, herbs, trees, flowers and orchard fruit all yield more per
    harvest. 1x is normal; the setting goes up to 10x.

Both are normal game modifiers, so the mill's own time display, the harvest
results and offline progress all see them. Nothing is written to the save.

SETTINGS
  settings.json in the mod folder:
    {
      "MillSpeedMultiplier": 5,
      "CropOutputMultiplier": 1
    }
  Mod Viewer shows a Mill speed multiplier and a Crop output multiplier dropdown
  for this mod. Change the file while the game is running and it is picked up
  within a second.

SPEEDY MILL
  Speedy Mill is replaced by this mod and its folder stays in mods-disabled.
  Do not enable both, or the two 5x mill bonuses stack to 25x.

INSTALL
  Extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\FarmingMultipliers\FarmingMultipliers.dll

UNINSTALL
  Delete the folder mods\FarmingMultipliers
  Farming returns to its normal output and mill speed on the next start.

NOTES
  - This is a cheat.
  - Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.
