MASTERY ETA 0.1.10
for Melvor Idle 2 (tested on 0.11.9-alpha), needs Melvor Mod Loader 0.2.0+

WHAT'S NEW IN 0.1.10
  - Firemaking now tracks all mastery tasks that burning logs advances,
    including the condition-based output tasks such as "Gain Ash",
    "Gain Charcoal", "Gain Soot" and "Gain Cinder", not just the tiered
    "Burn ..." task.
  - Firemaking Burn tasks show an immediate ETA based on the burn interval
    instead of "Calculating ETA" during the first 10-second burn, then switch
    to the measured rate as soon as progress arrives.
  - Burn task icons now use the log's own icon instead of the missing-artwork
    placeholder.

WHAT'S NEW IN 0.1.9
  - Fixed the ETA staying on "Calculating ETA" for slow actions. The rate
    sample is now only discarded after a 10-minute pause or offline gap
    instead of after 2 seconds, so cooking and high-level actions that take
    several seconds produce a real rate and ETA.
  - Tasks waiting longer than 10 minutes before being marked "paused" so slow
    actions are not mislabelled.

WHAT'S NEW IN 0.1.8
  - Fixed the ETA breaking when progress events arrive quickly. The rate is
    now sampled over a 0.5s window instead of resetting its timer on every
    rapid event, which could leave it stuck on "Calculating ETA".
  - Progress events during offline progress / Time Skip no longer distort the
    live rate, and returning from a pause restarts the sample window cleanly.
  - Extra tracked tasks are read into a temporary list first; a transient read
    error keeps the last good readout instead of making cells disappear.

WHAT'S NEW IN 0.1.6
  - Fixed the readout overlapping the Combat footer when another skill runs at the
    same time through a parallel-action mod. The footer's item-depletion timer and
    extra trackers share the space the readout used; it now slides past any footer
    text it would cover, uses a free gap, or sits just above the footer if none fits.

WHAT'S NEW IN 0.1.5
  - The footer readout refreshes twice a second instead of four times.

Adds a compact mastery readout inside the game's action footer, next to the item-depletion timer. When the action you are doing is
part of a Mastery Guild task - for example "Cook 400 Beef" or "Create 400 Rune Defenders" -
the row shows:

  - the Mastery icon and the task ("Cook 123 / 400 Beef");
  - the item/action icon;
  - a progress bar;
  - the estimated time left, based on the progress rate you are actually getting. Until
    the first progress sample arrives it shows "Calculating ETA".

Click a cell to open that skill's Mastery Guild on the matching category. The readout sits
in the footer next to the item-depletion timer and disappears when the
current action has no matching incomplete mastery task. If more than one active skill has a
matching mastery task at once, one compact cell is shown per skill along the footer, and up
to two different masteries for the same skill. Tiers of the same mastery share one cell, so
one achievement never fills two. It follows the footer when the window is resized.

The cell uses the footer's own font, size and cream colour, and follows the game's window
dim so it fades with the rest of the bar when a menu page is open.

INSTALL
  Extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\MasteryEta\MasteryEta.dll
  (Steam > Melvor Idle 2 > Manage > Browse local files)
  The zip already contains the mods\MasteryEta\ folder, so extract it into the game folder,
  not into the mods folder.

NOTES
  - Reads the game's own Mastery Guild tasks; nothing is written to the save.
  - Works for Cooking ("Cook ..." tasks), artisan skills such as Smithing, Crafting and
    Fletching ("Create ..." tasks), gathering skills whose tasks name the tree, rock, fish
    or other action (Woodcutting, Mining, Fishing and similar), and Firemaking burn and
    output tasks (Burn, Gain Charcoal, Gain Ash, Gain Soot and Gain Cinder). Other task
    types are left alone.
  - Supports multiple simultaneous actions: if another mod unlocks parallel actions, each
    active skill gets its own cell (up to four at once).
  - The ETA uses measured progress, so it corrects itself for speed bonuses, multi-item
    actions and passive production.
  - Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.
