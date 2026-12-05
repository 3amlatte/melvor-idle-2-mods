BETTER ASTROLOGY 0.1.1
for Melvor Idle 2 (tested on 0.11.8-alpha), needs Melvor Mod Loader 0.2.0+

Quality-of-life additions for Astrology:

  - Knowledge multiplier: 1x to 10x.
  - Astrology XP multiplier: 1x to 10x.
  - Sighting gain multiplier: 1x to 10x. Scales the items from all Astrology sightings.
  - Knowledge is combined: the Current Knowledge number shows the total across all
    constellations, and unspent minor/major node points can be spent on any
    constellation, not just the one that earned them.
  - Random GP drops while studying. About 15k GP/hr at levels 1-25, 35k at 26-50,
    55k at 51-79 and 70k at 80-99. Can be turned off in the settings.
  - ETA for the next minor-node unlock, shown below the normal "Next unlock at"
    line in the Minor Nodes bubble.
  - Constellation colour setting: recolours the stars and lines on the single
    constellation and the overview cards.
  - An exclamation mark on constellation cards when an upgrade is available and the
    node's level requirements are already met. Uses the same marker as Farming.
  - Multipliers are applied before load-time offline progress, so offline study uses them.
  - If Mod Viewer is installed, settings are also in Mod Viewer.
  - A colour picker and settings gear appear next to "Show Star Minimaps".

SETTINGS
  settings.json next to the DLL:
    {
      "Astrology Knowledge Multiplier": 1,
      "Astrology XP Multiplier": 1,
      "Astrology Sighting Multiplier": 1,
      "Astrology Gold Drops": true,
      "Astrology Constellation Colour": "Gold",
      "Astrology Custom Pet Icon": true
    }

  Multipliers are clamped to 1x-10x. Set them back to 1 to remove the bonus.
  Mod Viewer shows the multipliers as dropdowns with both the multiplier and the
  percent, e.g. 3.5x (350%), plus checkboxes for gold drops and the custom pet icon.

INSTALL
  Extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\BetterAstrology\BetterAstrology.dll
  (Steam > Melvor Idle 2 > Manage > Browse local files)
  The zip already contains the mods\BetterAstrology\ folder, so extract it into the game
  folder, not into the mods folder.

UNINSTALL
  Delete the folder mods\BetterAstrology
  Nothing is written to your save.

NOTES
  Shooty is in the Astrology pet data, but the Shooty pet graphic is missing from the
  current game build. The ETA line uses the Astrology icon as a placeholder and will
  switch to Shooty automatically if the graphic is added later.
  A custom owl astrologer pet is included as pet.png and is used in the ETA line
  until the game supplies Shooty. Turn off "Use custom pet icon" in settings to
  use the game's Astrology icon instead. Replace mods\BetterAstrology\pet.png
  with your own transparent PNG (112x112 recommended) if you prefer different art.
  Remove any older Astrology knowledge multiplier mod before enabling this one, or both
  will change the same stat.
  Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.

LICENSE
  MIT: free to use, change and share. See the repository's LICENSE file.

