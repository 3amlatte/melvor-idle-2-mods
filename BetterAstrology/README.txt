BETTER ASTROLOGY 0.1.3
for Melvor Idle 2 (tested on 0.11.8-alpha), needs Melvor Mod Loader 0.2.0+

WHAT'S NEW IN 0.1.3
  - Shooty's custom owl art now matches the flatter default-pet style.

WHAT'S NEW IN 0.1.2
  - Shooty uses the custom owl portrait in the Pets tab, with or without More Pets.
  - Shooty grants +20% Astrology knowledge and 20% faster studying once obtained.
  - The settings popup uses the constellation theme and opens under its gear.
  - The colour picker and gear are part of the Show Star Minimaps row.
  - Upgrade markers now require the constellation and node requirements.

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
  - Custom Shooty portrait in the Pets tab and the ETA row, with or without
    More Pets installed.
  - Shooty's permanent bonus once obtained: +20% Astrology knowledge and 20%
    faster studying. Can be turned off in settings.
  - An exclamation mark on constellation cards when the constellation is unlocked and
    an upgrade's skill requirements are already met. Uses the same marker as Farming.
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
      "Astrology Custom Pet Icon": true,
      "Astrology Shooty Bonus": true
    }

  Multipliers are clamped to 1x-10x. Set them back to 1 to remove the bonus.
  Mod Viewer shows the multipliers as dropdowns with both the multiplier and the
  percent, e.g. 3.5x (350%), plus checkboxes for gold drops, the custom pet icon
  and the Shooty bonus.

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
  current game build. The included owl astrologer art (pet.png) is used for Shooty in
  the Pets tab and the ETA line, with or without More Pets installed. Turn off
  "Use custom pet icon" in settings to use the game's own icon instead (currently
  shown as missing artwork until the game supplies Shooty).
  Replace mods\BetterAstrology\pet.png with your own transparent PNG (square,
  512x512 or larger recommended) if you prefer different art.
  Shooty also grants a permanent +20% Astrology knowledge and 20% faster studying
  once obtained. Turn off "Shooty bonus" in settings to disable it.
  Remove any older Astrology knowledge multiplier mod before enabling this one, or both
  will change the same stat.
  Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.

LICENSE
  MIT: free to use, change and share. See the repository's LICENSE file.

