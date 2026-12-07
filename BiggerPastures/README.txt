BIGGER PASTURES 0.1.4
for Melvor Idle 2 (tested on 0.11.7-alpha), needs Melvor Mod Loader 0.2.0+

Multiplies the number of animals every Ranching enclosure can hold: each pen type, current and
upgraded, gets the chosen multiple of its normal limit. A 6-animal pasture becomes 12 at 2x,
18 at 3x, and so on.

CHOOSING THE SIZE
  Open Mod Viewer (F2), click Bigger Pastures, and pick 2x, 3x, 4x or 5x. 2x is the default.
  Changes save to mods\BiggerPastures\settings.json and apply immediately.

HOW IT WORKS
  The animal limit is part of the enclosure's game data and is read every time the game checks
  whether an animal fits or whether breeding is allowed. The mod sets that value for every
  enclosure type, so the Ranching screen, the build/upgrade panel and the breeding logic all
  use the new limit.

  Nothing is written to the save. Uninstalling and reopening the game restores the original
  limits; animals above the old limit stay until you move them or the pen changes.

INSTALL
  Extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\BiggerPastures\BiggerPastures.dll
  (Steam > Melvor Idle 2 > Manage > Browse local files)
  The zip already contains the mods\BiggerPastures\ folder, so extract it into the game folder,
  not into the mods folder.

UNINSTALL
  Delete the folder mods\BiggerPastures

This is a cheat: it lets each pasture hold more animals than designed.
Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.

LICENSE
  MIT: free to use, change and share. See the repository's LICENSE file.
