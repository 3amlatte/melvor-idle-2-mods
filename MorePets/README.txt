MORE PETS 0.1.8
for Melvor Idle 2 (tested on 0.11.9-alpha), needs Melvor Mod Loader 0.2.0+

WHAT'S NEW IN 0.1.8
  - The game's pet completion numbers now include More Pets' pets as well as the
    default ones: the Pets entry in the Completion Log sidebar and the category
    header/progress bar count the 12 dungeon-boss pets too (for example 1 / 37
    instead of 1 / 25).

WHAT'S NEW IN 0.1.7
  - All pet artwork now defaults to the game's own icons, since 0.11.9 added all
    remaining pet artwork.
  - New "Custom skilling pets" setting (off by default). When enabled, the included
    art overrides the game's icons; choose Flat or Storybook art. Storybook uses the
    storybook owl for Shooty and the flat art for the other skill pets.
  - When Better Astrology is installed it controls Shooty's art instead, as before.

WHAT'S NEW IN 0.1.6
  - Pets-page refreshes run once a second and only while the page is visible.
  - The Better Astrology pet-art setting is cached until its file changes.

WHAT'S NEW IN 0.1.5
  - New flat art for Prayer (temple goat), Defence (walrus guard),
    Ranged (squirrel archer), Slayer (grim reaper) and Hitpoints (piglet nurse).
  - Refreshed silhouettes for all seven custom skill pets.

WHAT'S NEW IN 0.1.4
  - Astrology (Shooty) art added. When Better Astrology is enabled, it owns
    Shooty and More Pets skips that override.
  - Updated Magic art and refreshed all skill-pet silhouettes.

WHAT'S NEW IN 0.1.3
  - Custom art for the missing base-game Magic, Prayer, Defence, Ranged and
    Slayer pets. Hitpoints art is used automatically when hitpointspet.png is
    added.

Adds collectible pets based on dungeon bosses.

INSTALL
  Extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\MorePets\MorePets.dll
  (Steam > Melvor Idle 2 > Manage > Browse local files)
  The zip already contains the mods\MorePets\ folder, so extract it into the game folder,
  not into the mods folder.

WHERE TO FIND THEM
  Completion Log -> Pets -> More Pets -> Dungeon Bosses
  Default pets are under their own collapsible "Default Pets" section.

SUB CATEGORIES
  Dungeon Bosses (first release)
    Twelve pets, one for each of the listed dungeon bosses.
  More subcategories are planned for future updates.

DROP RATES
  Enemy combat level 50 or less:   1 / 5,000
  Enemy combat level 51 to 83:     1 / 3,500
  Enemy combat level 84 or higher: 1 / 2,500

  Pets can drop repeatedly. The pet count keeps going up; the permanent buff is
  only applied once per pet.

PERMANENT BUFFS
  Nine stance pets: +20% max hit and -20% attack interval for one stance.
    Lil Eraxi, the Blighted Scar            Focused (Magic)
    Lil Scar Golem                          Empowered (Magic)
    Lil King Black Dragon                   Stab (Melee)
    Lil Mesmeris, the Slumbering Princess   Powerful (Ranged)
    Lil Qazarak, the Shiftsand Guardian     Accurate (Ranged)
    Lil Kythiss, the Venom Queen            Slash (Melee)
    Lil Zuraxa, the Brood Mother            Long-Range (Ranged)
    Lil Blood Summoner                      Crush (Melee)
    Lil Magmor, the Molten Behemoth         Block (Melee)

  Three global pets:
    Lil Morgis, the Grave Corruptor          +20% global gold
    Lil Ghelbak, the Hob Chief               -20% global action interval
    Lil Kraken, the Drowned Overlord         +20% global skill XP

CUSTOM SKILL PET ART
  The game's own pet artwork is used by default. Tick "Custom skilling pets" on the
  More Pets page in Mod Viewer to override it with the included images from the
  skillpets folder; untick it to restore the game's icons. The Art choice (Flat or
  Storybook) appears when the setting is on:
    Astrology (Shooty) skillpets\astrologypet.png (Flat)
                       skillpets\astrologypet-storybook.png (Storybook)
    Magic (Jinx)       skillpets\magicpet.png
    Prayer (Pip)       skillpets\prayerpet.png
    Defence (Aaron)    skillpets\defencepet.png
    Ranged (Sparrow)   skillpets\rangedpet.png
    Slayer (Arya)      skillpets\slayerpet.png
    Hitpoints (Toby)   skillpets\hitpointspet.png
  Storybook uses astrologypet-storybook.png for Shooty where available; the other
  skill pets use their flat art.
  Each image has a matching *-silhouette.png used for unowned-pet previews.
  Add a new <skill>pet.png to skillpets and run make-silhouettes.py to create
  its silhouette automatically.
  When Better Astrology is installed, it owns Shooty's art and More Pets skips it;
  set "Custom pet" in Better Astrology to choose Flat or Storybook for Shooty.
  If the game ever ships a pet with no icon, the included art is still used as a
  fallback even with the setting off.

SETTINGS
  Open Mod Viewer (F2), click More Pets, and toggle any buff.
  Settings are saved in settings.json inside this mod folder and take effect
  without restarting.

TOOLTIPS
  Hover a pet to see how many you have obtained, enemy kills, where the enemy
  is found, its drop rate, and the buff.

STATE
  Pet counts are stored per character in state\<character>.json in this folder.

NOTES
  - Hovering over a default pet shows its skill and whether it is obtained.
  - Clicking a default pet opens the normal pet description.
  - Clicking a More Pets pet opens its full details.
  - The mod reads the live enemy combat level, so drop rates follow the game data.
  - Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.

LICENSE
  MIT. See the project repository for details.
