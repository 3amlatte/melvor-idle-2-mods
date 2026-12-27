NEVER IDLE 0.2.0
for Melvor Idle 2 (tested on 0.11.9-alpha), needs Melvor Mod Loader 0.2.0+

WHAT'S NEW IN 0.2.0
  - Never Idle settings are now per character. Each character keeps its own
    Enabled state, Skill and Activity, saved under Characters in settings.json;
    the existing settings are migrated to the first character opened.
  - Mod Viewer's Never Idle page has a Character selector so each character's
    fallback activity can be changed independently.
  - OSAAT characters can now use Never Idle too, with their own fallback
    activity (OSAAT still enforces its one-skill-at-a-time rule on actions).

WHAT'S NEW IN 0.1.9
  - Never Idle is disabled for OSAAT ("One Skill at a Time") characters: it will
    not start its fallback activity on load, during idle time, offline progress
    or Time Skip.

WHAT'S NEW IN 0.1.8
  - Without Mod Viewer, the Never Idle window is now F5. Time Skip keeps F4, so
    the two no longer share a hotkey.

WHAT'S NEW IN 0.1.7
  - Reworded the in-game description to match what it does: it detects that the
    character is idle and starts the configured fallback activity.

WHAT'S NEW IN 0.1.6
  - Skills with more than one location or category now have a third selector:
    Skill, Location/Category, then Activity. Fishing locations, Hunting locations,
    Woodcutting categories and similar groups are no longer mixed into one list.
  - Activity names are shorter now that the location is chosen separately.

WHAT'S NEW IN 0.1.5
  - If the action that was running stops during Time Skip's offline calculation,
    Never Idle now starts the configured activity immediately instead of waiting
    until the skip ends. The rest of the skip trains that activity.

WHAT'S NEW IN 0.1.4
  - Settings changes made in Mod Viewer now apply within a second, even while the
    character is idle. Previously the mod kept the settings it loaded at startup.
  - Time Skip now asks Never Idle to start its chosen activity before the offline
    calculation, so a skip trains that activity instead of running with no action.

WHAT'S NEW IN 0.1.3
  - Activities now show their category or location and required level, such as
    "Calm Shallows (Shallow Shores, Lv 6)".
  - Lists are sorted by level, so each skill reads as a progression instead of an
    alphabetical pile.
  - Woodcutting and Mining activities now appear and start correctly.

When the character has no action running, Never Idle starts your chosen fallback
activity, so the character is never left idle. It also starts the activity before
load-time offline progress, so offline time trains the selected skill.

SETTINGS
  With Mod Viewer installed: open Mod Viewer (F2), click Never Idle, choose a skill
  and an activity, then Save.
  Without Mod Viewer: press F5 to open the Never Idle window (Time Skip keeps F4).

SUPPORTED SKILLS
  Woodcutting, Mining, Fishing, Cooking, Firemaking, Smithing, Fletching, Crafting,
  Runecrafting, Herblore, Beastcrafting, Astrology, Agility, Hunting and Thieving.

  The activity list is built from the game's data when a character is opened.
  Each entry shows its category or location and required level, and the list is
  sorted by level. If an activity's requirements or materials are missing, Never
  Idle keeps retrying and writes the reason to the log.

HOW IT WORKS
  It watches the game's active-action list. When that list is empty, it selects
  the configured activity again. Nothing is written to the save.

INSTALL
  Extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\NeverIdle\NeverIdle.dll

UNINSTALL
  Delete the folder mods\NeverIdle

Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.
