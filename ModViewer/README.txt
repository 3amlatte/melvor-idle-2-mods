MOD VIEWER 0.1.52
for Melvor Idle 2 (tested on 0.11.9-alpha).

WHAT'S NEW IN 0.1.52
  - Mod Viewer's fallback Workers page now offers 3 to 9 workers, matching the
    new Workers range.

WHAT'S NEW IN 0.1.51
  - If the private Workers mod is installed, its entry opens the same Workers
    settings page as the cog on the Workers page (Workers 1-10 and XP Given:
    0/25/50/75/100%), saving straight to Workers/settings.json.

WHAT'S NEW IN 0.1.50
  - Melvor Auto's page now saves every toggle, exclusion card and the default compost
    picker as soon as it changes, in both the shared page and Mod Viewer's fallback.
  - The log records which Melvor Auto page is in use and each settings save.

WHAT'S NEW IN 0.1.49
  - Better Astrology page: "Custom pet" sits below the divider with the other
    checkboxes; its Flat/Storybook Art row appears beneath it when ticked.

WHAT'S NEW IN 0.1.48
  - Better Astrology page: "Custom pet" checkbox; ticking it reveals the Flat and
    Storybook owl options, unticked uses the game's own Shooty art.
  - New More Pets page: "Custom skilling pets" checkbox with Flat/Storybook art when
    enabled, plus the permanent pet buff toggles.

WHAT'S NEW IN 0.1.47
  - The Melvor Auto page now renders the same settings page Melvor Auto uses for its
    F3 window when Mod Viewer is not installed.

WHAT'S NEW IN 0.1.46
  - Removed the Auto Combat hint line from the Melvor Auto page.

WHAT'S NEW IN 0.1.45
  - Melvor Auto's Auto Combat page is melee only: ranged and magic toggles are gone,
    melee starts off, and a hint explains the current limits.

WHAT'S NEW IN 0.1.44
  - Removed a private mod's dedicated settings page. Unlisted mods use the generic
    settings page, so published builds contain no private-mod references.
  - The generic settings page shows any setting whose name ends in "Multiplier" as a
    1x-10x dropdown instead of a text field.

WHAT'S NEW IN 0.1.41
  - Removed the Auto Sorter section from the Melvor Auto page, since the sorter is no
    longer part of that mod.

WHAT'S NEW IN 0.1.40
  - Reworded the Never Idle description to match the idle-fallback behaviour.

WHAT'S NEW IN 0.1.39
  - Removed the "Knowledge unlock points..." note from the Better Astrology settings.

WHAT'S NEW IN 0.1.38
  - Never Idle has a Location/Category selector for skills with more than one group.
  - Better Astrology multiplier values are shown as times (1x, 2x, ...) instead of
    percentages, and the redundant heading and intro lines are gone.

WHAT'S NEW IN 0.1.37
  - Removed the "Recolours the stars..." note from the Better Astrology colour setting.

WHAT'S NEW IN 0.1.36
  - Removed the extra "1x = 100%..." note from the Better Astrology multipliers.

WHAT'S NEW IN 0.1.35
  - Better Astrology settings are grouped: every dropdown is at the top and the
    on/off switches are together at the bottom.

WHAT'S NEW IN 0.1.34
  - Auto Farmer has a Default compost selector.

WHAT'S NEW IN 0.1.33
  - TimeSkip is listed as "Time Skip".

WHAT'S NEW IN 0.1.32
  - Never Idle has a settings page with skill and activity selectors.

WHAT'S NEW IN 0.1.31
  - Removed the extra explanatory line under "Do not bury".

WHAT'S NEW IN 0.1.30
  - Wrapped the Auto Seller help text and clipped long item names so the
    settings page no longer forces the window wide.

WHAT'S NEW IN 0.1.29
  - Bigger Pastures has a settings page with 2x/3x/4x/5x animal limits.

WHAT'S NEW IN 0.1.28
  - Auto Seller lists every item currently on the auto-sell list, with a Remove
    button for each one.

WHAT'S NEW IN 0.1.27
  - Removed the Auto Combat on/off toggle; the Melee/Ranged/Magic toggles now
    decide whether it runs.

WHAT'S NEW IN 0.1.26
  - Removed the Auto Combat style dropdown and replaced the raw option names
    with readable labels.

WHAT'S NEW IN 0.1.25
  - Auto Sorter in Mod Viewer now only shows its enable toggle; the rest of its
    options stay in the Auto Sorter window.

WHAT'S NEW IN 0.1.24
  - Section headings no longer have the "v" or ">" prefix.

WHAT'S NEW IN 0.1.23
  - The global keep-1 toggle moved out of Auto Seller; it is now a per-item
    checkbox in the bank item panel.

WHAT'S NEW IN 0.1.22
  - Added the "Auto-sell but keep 1" toggle and clearer Auto Seller labels.
  - Renamed the Auto Sorter option to "Auto sort new items".

WHAT'S NEW IN 0.1.21
  - Fixed the corrupted characters in the collapsible section headings.

WHAT'S NEW IN 0.1.20
  - Auto Combat has separate weapon/armour upgrade toggles and a combat style
    selector.

WHAT'S NEW IN 0.1.19
  - Melvor Auto settings include Auto Combat and Auto Seller options.

WHAT'S NEW IN 0.1.18
  - Better Astrology settings include the Pet art dropdown: Flat, Storybook
    or Game icon.

Requires Melvor Mod Loader 0.2.0 or newer.
  Windows: https://www.nexusmods.com/melvoridle2/mods/2
  macOS:   https://github.com/3amlatte/Mod-Loader-for-MacOS
Install the loader first; Mod Viewer will not load without it.

Press F2, click the loader's Mods button, or press F1 to open a list of every installed mod, both
enabled and disabled.

GROUPS
  Mod authors can include group.txt in the mod package; Mod Viewer reads it automatically.
  The first non-empty line is the group name. Users do not need to edit anything. Mods in
  this repository get group.txt and 3am.mod generated by the build. For third-party mods
  that do not ship a group, create mods\ModViewer-groups.json and map a group to folder or
  assembly names:
        {
          "Some Developer": ["AstrologyKnowledgeMultiplier", "DungeonCompletions"]
        }
  The older 3am.mod marker is still recognised as "3am Mods". Groups appear with 3am Mods
  first, other groups alphabetically, and Other mods last. Click any group heading to
  collapse or expand it.

THEMES
  The Theme drop-down in the header switches the whole viewer palette:
    AI        dark navy + gold
    Dark      black + grey (default)
    Light     warm paper + dark text
    Midnight  deep blue + periwinkle
    Forest    dark green + mint
    Sakura    plum + pink
    Contrast  black + yellow
  The choice is saved in mods\ModViewer-settings.json, outside the mod folder, so updating
  Mod Viewer does not reset it. When TimeSkip is installed, its window uses the same theme.
  Buttons, checkboxes and text fields are themed too, so the green default controls no longer
  stand out.

FOLDER
  The "Mods Folder" button in the footer opens the game's mods folder in Explorer
  (Finder on macOS).

ENABLED / DISABLED
  Unchecking Enabled moves the mod's folder (or loose DLL) from mods\ to mods-disabled\.
  Checking it moves it back. The loader only scans mods\, so a disabled mod does not load on
  the next start. A running mod keeps running until then, and a banner reminds you to restart
  to see the updated list. The "Restart Game" button quits and launches Melvor Idle 2 again
  through Steam (on macOS through /bin/sh and "open", instead of PowerShell).

SETTINGS AND MOD WINDOWS
  Click a mod's name to open its settings, or, if it has no settings, its own window.
  Hover over an option for a short explanation.
    - Mods with a settings.json show an editor: checkboxes for true/false, text boxes for
      numbers/strings.
    - Melvor Auto has a dedicated settings page: its toggles, collapsible Auto Farmer and
      Auto Ranching groups, and icon-card checklists for bones and openables. Those lists
      come from available.json.
    - TimeSkip has no settings file, so clicking its name opens its skip window.
    - Astrology Knowledge Multiplier does not register a loader window; Mod Viewer opens its
      panel through the loaded mod instance.
  Settings changes are written immediately. Melvor Auto reloads them while the game runs;
  other mods may need the restart.

INSTALL
  Windows: extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\ModViewer\ModViewer.dll
  (Steam > Melvor Idle 2 > Manage > Browse local files)
  The zip already contains the mods\ModViewer\ folder, so extract it into the game folder,
  not into the mods folder.

  macOS: extract the zip into ~/Library/Application Support/MelvorModLoader, so it ends up
  in ~/Library/Application Support/MelvorModLoader/mods/ModViewer/ModViewer.dll
  (the experimental macOS loader uses that folder; F2 may need Fn on Apple keyboards).

UNINSTALL
  Delete the mods/ModViewer folder (mods is the game folder on Windows and
  ~/Library/Application Support/MelvorModLoader on macOS).
  Nothing is written to your save.

Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.

LICENSE
  MIT: free to use, change and share. See the repository's LICENSE file.
