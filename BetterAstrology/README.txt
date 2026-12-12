BETTER ASTROLOGY 0.1.9
for Melvor Idle 2 (tested on 0.11.8-alpha), needs Melvor Mod Loader 0.2.0+

WHAT'S NEW IN 0.1.9
  - Multiplier values are shown as times (1x, 2x, ...) instead of percentages.

WHAT'S NEW IN 0.1.8
  - Restored the normal major-star rule. A major star is only available when that
    constellation has enough minor nodes unlocked (plus any shared major points), so
    knowledge alone no longer lets you unlock major nodes early.
  - The constellation node reset button now uses the game's standard button style, so
    it matches the other Astrology buttons.

WHAT'S NEW IN 0.1.7
  - When all knowledge thresholds are reached but some minor nodes are still locked by
    a skill level, the ETA line now names the missing requirement, for example
    "Farming Level 70 required", instead of saying all unlocks are complete.
  - If a locked node has no missing skill level but another requirement is not met, it
    says "Requirements not met"; if the remaining nodes are ready, it says "Ready to unlock".

WHAT'S NEW IN 0.1.5
  - Every constellation now has a small Reset button beside the Major/Minor Nodes
    tabs. It resets all unlocked nodes of the selected type for that constellation,
    so the points can be spent again.

WHAT'S NEW IN 0.1.4
  - Constellations with more minor nodes than knowledge thresholds, which is common with
    modded constellations, can now unlock every node. The missing thresholds are extended
    when the Astrology page is open.
  - A constellation's major stars can now become available from the minor nodes your
    knowledge or shared points have reached, not only the nodes already spent. This stops
    the last few nodes deadlocking behind a major star in modded constellations such as
    Leadership.
  - Fixed the last few minor nodes refusing to unlock with constellation-adding mods.

WHAT'S NEW IN 0.1.3
  - Shooty's custom owl art now defaults to the flatter default-pet style.
  - The more detailed painterly owl is still included as the "Storybook" pet art option.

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
  - Pet art setting: Flat (default, matches the game's pet style), Storybook
    (the more detailed painterly owl), or Game icon. Applies to the Pets tab and the
    ETA row.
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
      "Astrology Pet Art": "Flat",
      "Astrology Shooty Bonus": true
    }

  Multipliers are clamped to 1x-10x. Set them back to 1 to remove the bonus.
  Mod Viewer shows the multipliers as dropdowns with both the multiplier and the
  percent, e.g. 3.5x (350%), plus checkboxes for gold drops and the Shooty bonus,
  and a Pet art dropdown for Flat, Storybook or Game icon.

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
  current game build. The flat owl art (pet.png) is used by default for Shooty in the
  Pets tab and the ETA line, with or without More Pets installed.
  Set "Pet art" to Storybook in settings to use the more detailed painterly owl
  (pet-storybook.png), or Game icon to use the game's own icon (currently shown as
  missing artwork until the game supplies Shooty).
  Replace mods\BetterAstrology\pet.png (Flat) or pet-storybook.png (Storybook) with
  your own transparent PNG (square, 512x512 or larger recommended) if you prefer
  different art.
  Shooty also grants a permanent +20% Astrology knowledge and 20% faster studying
  once obtained. Turn off "Shooty bonus" in settings to disable it.
  Remove any older Astrology knowledge multiplier mod before enabling this one, or both
  will change the same stat.
  Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.

LICENSE
  MIT: free to use, change and share. See the repository's LICENSE file.

