MELVOR AUTO 0.3.76
for Melvor Idle 2 (tested on 0.11.9-alpha), needs Melvor Mod Loader 0.2.0+

WHAT'S NEW IN 0.3.76
  - Auto Seller now reconciles the bank every online tick as well as listening for
    new-item events. Stacks loaded from a save, items granted by Time Skip or
    offline progress, and drops that arrived while auto-sell was paused are now
    sold too (or reduced to one when "Keep 1 when auto-selling" is enabled).
    Previously those stacks could sit in the bank even though their auto-sell
    checkbox was ticked, for example Junk on an OSAAT character.

WHAT'S NEW IN 0.3.75
  - Auto Seller now sells the whole existing bank stack when an item is marked
    for auto-sell (while "Keep 1 when auto-selling" still leaves exactly one).
    Previously a new drop only sold itself, so older stock (for example 100
    Cheeseburgers already in the bank) was left behind while every new one was
    sold.

WHAT'S NEW IN 0.3.74
  - Fixed Auto Combat unequipping your weapon when it picked a two-handed weapon
    (such as a mallet for Crush) while a defender/shield was selected. Auto Combat
    no longer equips an offhand while a two-handed weapon occupies that slot, so
    the weapon and defender no longer swap back and forth every 2 seconds.

WHAT'S NEW IN 0.3.73
  - Auto Seller lists are now per character. Each character has its own auto-sell
    and keep-one lists, so an OSAAT save no longer shares the main save's list.
    The old shared list is migrated once into the first standard character that
    opens; OSAAT characters start with their own empty list.
  - The settings page shows the auto-sell list for the last active character.

WHAT'S NEW IN 0.3.72
  - The Defender dropdown now lists only Best in slot plus the special defenders
    (Mantis, Shocking Nova and Drowned). Regular tier defenders (Copper, Iron,
    Steel, Mithril, Adamant, Rune, Dawnsteel, Dragon) are handled automatically
    by Best in slot. Any old saved regular-defender choice falls back to Best in
    slot, and the special choices still override it.

WHAT'S NEW IN 0.3.71
  - Added Auto Aurora (off by default): automatically activates Aurora rare events
    when they appear instead of waiting for Activate Now. Covers the skill and
    Combat Auroras (including Combat Aurora) and the global Astrology Aurora;
    Blue Moon and Blood Moon are left for the player.
  - Checked the game data and confirmed all 11 defenders are in the Defender
    dropdown: Copper, Iron, Steel, Mithril, Mantis, Adamant, Rune, Dawnsteel,
    Dragon, Shocking Nova and Drowned.

WHAT'S NEW IN 0.3.70
  - Auto Mill no longer auto-deposits Flax into the grain mill. Recipes such as
    Fine Grain still have their other ingredients stocked (Wheat, Corn), but Flax
    is left in the bank for you to use or deposit yourself.
  - Auto Combat now equips Defenders. Defenders were skipped before because they
    have no protection/power ratings and special ones (Mantis, Drowned, Shocking
    Nova) were not in the armour tier list.
  - New Defender setting under Auto Combat: choose "Best in slot" or a specific
    defender such as Mantis Defender. Best in slot compares defenders by the
    Defence level they require, matching the armour tier progression.
  - Copper is now recognised as the first armour/weapon tier for auto upgrades.

WHAT'S NEW IN 0.3.69
  - For OSAAT ("One Skill at a Time") characters, Melvor Auto's background
    automation is disabled: Farming automation (including free automation and
    compost), Ranching repair/petting, and the grain mill auto-stocking/starting
    no longer run. Bank sorting, auto-sell, auto-open, auto-bury and Auto Combat
    gear/stance choices remain available.

WHAT'S NEW IN 0.3.68
  - Auto Combat now prefers the stance's matching weapon family at the same tier
    and evasion: Slash picks the scimitar and its offhand over a 2H sword (never
    the 2H sword), Block picks 2H swords, Crush picks mallets and Stab picks
    swords.
  - At the same tier, offhand upgrades now prefer a Defender over a Shield, so a
    Slash loadout re-equips the Rune/Dragon Defender once the scimitar is back.

WHAT'S NEW IN 0.3.67
  - Auto Combat now breaks same-tier weapon ties by the chosen stance's Attack Bonus
    and then the shorter attack interval, so for Slash it always picks a same-tier
    scimitar over a sword. It also switches away from the current weapon when the
    alternative has better accuracy or a faster interval.

WHAT'S NEW IN 0.3.66
  - The settings page logs each save (or the write error) so toggling a setting can be
    checked in MelvorModLoader.log.
  - Mod Viewer's own copy of the Melvor Auto page also saves toggles/exclusions live
    now, so Melee and every other toggle applies even if the shared page is not used.

WHAT'S NEW IN 0.3.65
  - Melvor Auto settings now save as soon as a checkbox, exclusion card or the
    default compost picker is changed, so the Save button at the bottom of the long
    page is no longer needed. Turning Melee (or any other toggle) on in Mod Viewer
    or the F3 window now applies within a second.

WHAT'S NEW IN 0.3.64
  - Auto Farmer now applies compost directly on any owned plot that can still be
    composted but has none, instead of waiting for the game's Auto Compost at
    planting time. A newly bought plot (such as a second orchard slot) gets compost
    as soon as the next check runs, even if it was already planted.

WHAT'S NEW IN 0.3.63
  - F3 now opens the full Melvor Auto settings page when Mod Viewer is not installed:
    Auto Burial, Auto Opener, Auto Farmer (with default compost), Auto Ranching,
    Auto Combat, Auto Seller and the auto-sell list, plus the Do not bury and
    Do not open icon-card lists.
  - Mod Viewer's Melvor Auto page and the F3 window render the same page, so the
    two cannot drift apart.

WHAT'S NEW IN 0.3.62
  - Farming automation now rechecks every plot every 10 seconds instead of only
    when the character loads. Plots that had no compost selected at load get one as
    soon as compost is in the bank, so individual plots (such as some watermelon
    cells) no longer stay unfertilised for the whole session.
  - The recheck is cheap: it skips a plot whose automation flags and compost are
    already correct, and stops looking for compost as soon as the configured one
    is found.

WHAT'S NEW IN 0.3.61
  - Auto Combat is melee only for now. Ranged and Magic were disabled until their
    gear and spell handling is reworked, so the two toggles are gone.
  - Melee starts off by default.
  - Gear upgrades only run while a melee stance is selected, and armour upgrades
    only consider melee gear, so a magic robe can no longer be equipped next to a
    melee weapon.

WHAT'S NEW IN 0.3.60
  - The bank Auto Sorter is not part of this release. The bank keeps the game's own
    sort buttons plus the read-only All Items tab; no Auto Sorter button or window.

WHAT'S NEW IN 0.3.59
  - Auto Sorter has one Sort button instead of Apply setup plus Sort. Quick setup
    previews the plan, and Sort creates the tabs and moves the stacks in one step.

WHAT'S NEW IN 0.3.58
  - The Quick setup button now reads "Select".

WHAT'S NEW IN 0.3.57
  - Quick setup is shorter (620x560) and its window is capped to that size after the
    first layout, so it no longer opens tall on the first click.

WHAT'S NEW IN 0.3.56
  - Quick setup no longer opens oversized on the first click. The category list is
    clamped to a fixed scrolling area, so the popup stays at its normal size.

WHAT'S NEW IN 0.3.55
  - The Auto-sell this item and Keep 1 when auto-selling options are now hidden when
    no bank item is selected, instead of sitting under "No Item selected."

WHAT'S NEW IN 0.3.54
  - Auto Mill now deposits only the ingredients for the selected mill recipe.
    It no longer sweeps every possible mill storage item, which could pull
    unrelated resources such as Flax out of the bank.

WHAT'S NEW IN 0.3.53
  - The Auto Sorter window now starts at a normal size and fits itself after the first
    layout, instead of opening at its old oversized minimum on the first click.

WHAT'S NEW IN 0.3.52
  - The Auto-sell this item checkbox now applies to every selected bank item, not just
    the first one. Keep 1 when auto-selling also applies to the whole selection.

WHAT'S NEW IN 0.3.51
  - Auto Open Items no longer opens chests during offline progress or a Time Skip. It opens
    them once the game is back online, so long skips are not slowed down by thousands of
    chest openings.

WHAT'S NEW IN 0.3.50
  - Farming compost now defaults to Fertiliser instead of picking the best type.
  - A new Default compost setting in Mod Viewer lets you choose another compost.

WHAT'S NEW IN 0.3.49
  - Fixed tier detection for names that contain another tier, such as Dawnsteel
    (which also contains "steel"). Auto Combat now upgrades to the correct weapon.
  - Farming automation now chooses an available compost item for every plot, so
    herb and tree plots get compost too.

WHAT'S NEW IN 0.3.48
  - Weapon upgrades now take priority over a small evasion difference, so a
    newly usable higher-tier weapon is equipped. The best stance for that weapon
    is still chosen afterwards.

WHAT'S NEW IN 0.3.47
  - Added a Slayer bank tab for slayer coins, task items and other slayer items.
  - Lemon Chest goes to Collectables.

WHAT'S NEW IN 0.3.46
  - Auto Sorter rows always show their Sort this tab button instead of only on
    hover.
  - Quick setup opens after the tab list has laid out, so it should no longer
    open at screen height on the first click.
  - Added a Ranching bank tab. Milk, eggs, wool, manure, fertiliser, beeswax and
    honey go there.
  - Watermelon goes to Cooking; logs and Ambervine go to Woodcutting.

WHAT'S NEW IN 0.3.45
  - Auto Combat now reads evasion directly from the enemy's character stats, so
    the per-stance values from the combat screen are used reliably. It should
    pick Crush when Crush has the lowest evasion.

WHAT'S NEW IN 0.3.44
  - Auto Combat now uses the enemy's real evasion rating for each attack stance,
    so it picks the stance that is actually easiest to hit (for example Crush
    when the enemy has the lowest Crush evasion).

WHAT'S NEW IN 0.3.43
  - Auto Combat now finds the Combat entity even if its id differs from the
    expected one, so it actually binds to combat and can switch gear/stances.
  - Added one diagnostic log line per enemy showing the current and best
    weapon/stance while this is being verified.

WHAT'S NEW IN 0.3.42
  - Quick setup opens centered again; it no longer jumps to the top-left of
    the screen.

WHAT'S NEW IN 0.3.41
  - Auto Combat now keeps the equipped weapon in the candidate list even when
    no other weapon is in the bank, so it can change stance on its own. It also
    switches to a better bank weapon such as a crush mallet when one is found.

WHAT'S NEW IN 0.3.40
  - Auto Combat now compares melee stances against the enemy's slash/crush/stab
    protection even when a different combat style is the enemy's overall
    weakness, so it can switch melee stance again.

WHAT'S NEW IN 0.3.39
  - Quick setup now sizes itself to the game window on the first open, instead
    of sometimes appearing as tall as the screen.

WHAT'S NEW IN 0.3.38
  - available.json now includes item names and icons so Mod Viewer can list the
    auto-sell items.

WHAT'S NEW IN 0.3.37
  - Quick setup now starts with every category enabled.
  - Wood is now Woodcutting, Craft is Craft / Beastcraft, and Beastcrafting
    items go into that tab.
  - Potions is now Herb.

WHAT'S NEW IN 0.3.36
  - Auto Combat no longer has a separate on/off setting. It runs whenever Melee,
    Ranged or Magic is enabled, and stops when all three are off.

WHAT'S NEW IN 0.3.35
  - Auto Combat always uses the Melee/Ranged/Magic toggles; the separate
    combat-style setting is gone.

WHAT'S NEW IN 0.3.34
  - "Keep 1 when auto-selling" is now a checkbox under "Auto-sell this item" in
    the bank item panel. It applies per item and sells existing stacks down to 1.
  - The global Auto Seller keep-1 toggle is gone; existing enabled settings are
    migrated to the per-item list.

WHAT'S NEW IN 0.3.33
  - Cooking recipe bases and ingredients (sweet dough, flour, batter, pastry
    and similar) now go to the Cooking tab.

WHAT'S NEW IN 0.3.32
  - Auto Seller has an "Auto-sell but keep 1" option. It sells matching stacks
    and future drops, always leaving one in the bank.

WHAT'S NEW IN 0.3.31
  - Added a Cooking tab for cooked food and meals. Raw fish and meat stay in
    Fish & Food.
  - Sulfur now goes to Ores & Bars.

WHAT'S NEW IN 0.3.30
  - Removed the Slayer tab; slayer items fall back to gear or Misc.
  - Auto Sorter now sizes itself to the game window instead of sometimes
    opening larger than the screen.
  - Potions are classified before equipment, so the Potions tab fills and gets
    a potion icon.
  - Headless arrows, arrow shafts and arrowtips now go to Fletch.

WHAT'S NEW IN 0.3.29
  - Added Astrology, Beastcrafting, Slayer and Misc tabs.
  - Unrecognised items now go to Misc instead of piling up in Inbox.
  - Existing Quick setup selections automatically include the four new tabs.

WHAT'S NEW IN 0.3.28
  - Auto Combat keeps the current stance when an alternative is equally good,
    so it no longer flips between crush and slash.
  - Magic and Runes are one Magic tab; Potions has its own tab.
  - Skill Tools is now Skilling Items, and Hunting & Ranching is now Hunter.

WHAT'S NEW IN 0.3.27
  - Renamed the Advanced option "Auto-route new items" to "Auto sort new items".

WHAT'S NEW IN 0.3.26
  - The first bank tab is no longer renamed to "Inbox" when sorting.
  - The "Turn Tab 1 into Inbox" summary line is gone.

WHAT'S NEW IN 0.3.25
  - Hovering a tab in Auto Sorter reveals a Sort this tab button for that tab.
  - The bottom Sort this tab button is gone; the Auto-create tabs button is now
    called Sort.
  - Quick setup previews still show their own Apply setup button.

WHAT'S NEW IN 0.3.24
  - Ranged and Ammunition are one Ranged tab.
  - Craft and Gems are one Craft tab; Fletching has its own Fletch tab.
  - Seeds now live in the Farming tab, which replaces Farm & Herbs.
  - Wood & Seeds became Wood, and existing tabs are renamed where possible.

WHAT'S NEW IN 0.3.23
  - Added Ammunition, Gems, Runes and Bones tabs.
  - Weapon style now comes from the weapon type/stances, so bows and crossbows
    go to Ranged Gear instead of Melee Gear.
  - Existing Quick setup selections automatically include the four new tabs.

WHAT'S NEW IN 0.3.22
  - Auto Sorter has a Reset button that asks for confirmation, then deletes every
    tab except one and moves all items back into a single default-style tab.

WHAT'S NEW IN 0.3.21
  - Auto Sorter now has an X close button in the top-right corner instead of a
    Close button at the bottom.

WHAT'S NEW IN 0.3.20
  - The Wine purchase card is hidden from the Shop while Farming automation
    costs are free.

WHAT'S NEW IN 0.3.19
  - The wine-cost strip is now hidden as soon as its label appears, with broader
    text matching and hiding of the surrounding row.

WHAT'S NEW IN 0.3.18
  - Auto Seller processes existing auto-sell stacks after offline progress ends.
  - Auto Combat re-evaluates the stance and loadout immediately after offline
    progress, instead of waiting for the next normal combat check.

WHAT'S NEW IN 0.3.17
  - Auto Combat is on by default.
  - Separate weapon and armour upgrade options, plus a Combat style selector
    (Auto, Melee, Ranged or Magic).
  - Auto-selling an item now sells the existing stack too, not just future drops.

WHAT'S NEW IN 0.3.16
  - Auto Combat: picks the best stance and matching weapon for the current
    enemy's weakness, with Melee/Ranged/Magic toggles and optional gear upgrades.
  - Auto Seller: sells junk as it arrives, and selected items can be added from
    the bank item panel with "Auto-sell new drops".

WHAT'S NEW IN 0.3.15
  - Fixed the All Items bank-tab button not appearing by cloning the tab's own
    visible button surface instead of the draggable tab wrapper.

WHAT'S NEW IN 0.3.14
  - Quick setup has a clearer grouped layout, Select all / Clear actions and a
    highlighted Preview setup button.

WHAT'S NEW IN 0.3.13
  - All Items is now a tab-style button at the end of the bank tab bar, after
    Collectables, instead of a button in the sort row.

WHAT'S NEW IN 0.3.12
  - Added an All Items button next to Auto Sorter. It opens a read-only,
    searchable view of every stack across all bank tabs without moving anything.

WHAT'S NEW IN 0.3.11
  - The Auto Sorter bank-tab list is taller and the sample list only appears
    when there are moves to show.
  - Removed the redundant "Turn Inbox into Inbox" summary line.

WHAT'S NEW IN 0.3.10
  - Removed the extra Auto Sorter subtitle and explanatory line.
  - Quick setup is now a single button; the tab chooser and Preview setup live
    inside its window.

WHAT'S NEW IN 0.3.9
  - The bank-tab list now fills the spare space in the Auto Sorter window.
  - Removed the Remove empty and Add tab buttons; Auto-create tabs and the
    Remove empty tabs option cover both actions.

WHAT'S NEW IN 0.3.8
  - Removed the per-tab type dropdown. Tabs are typed by their name; use Quick
    setup or Auto-create tabs to make a typed tab, then Sort this tab.
  - Auto-create tabs now uses the categories ticked in Quick setup.
  - New tabs now get an icon, and style-specific armour is sent to the matching
    Melee/Ranged/Magic Gear tab using the game's defence and power ratings.
  - Removed the Auto Sorter hover tooltips.

WHAT'S NEW IN 0.3.7
  - Auto Sorter has an Auto-create tab button: pick a type, then let it create
    the tab and move matching items in one step.

WHAT'S NEW IN 0.3.6
  - Reduced background work: UI sweeps run every few seconds, auto-route only
    examines changed items, and bank classification caches its text lookups.

WHAT'S NEW IN 0.3.5
  - Auto Sorter has a Quick setup: choose which category tabs to create, preview
    the whole setup, then apply it in one go.
  - Added tier-aware ordering inside the managed tabs and a Remove empty button.

WHAT'S NEW IN 0.3.4
  - Auto Sorter now shows your bank tabs as a list instead of a dropdown,
    with a separate "+ Add tab" button for creating new category tabs.

WHAT'S NEW IN 0.3.3
  - Auto Sorter has a new two-step menu: pick a bank tab, then pick what that
    tab should hold. Matching items move in, everything else returns to Inbox.
  - The menu can create a new category tab without leaving the window.

WHAT'S NEW IN 0.3.2
  - The Auto Sorter button now uses the bank's own button style, matching
    "This Tab Only" and "All Tabs".

WHAT'S NEW IN 0.3.1
  - Auto Mill keeps your selected recipe. If its ingredients run out, it waits
    instead of switching to another mill recipe.

WHAT'S NEW IN 0.3.0
  - Auto Sorter: one-click category tabs, preview, apply and undo, plus optional
    auto-routing for new items. Open the Bank and click Auto Sorter next to the
    All Tabs sort control. Off by default.

WHAT'S NEW IN 0.2.0
  - Auto Farmer's four per-action toggles are replaced by one "Automations" setting,
    plus a separate "No wine cost" setting. Nobody wanted one without the other.

WHAT'S NEW IN 0.1.9
  - The Farming page's "Estimated wine consumed per day" strip is hidden, because the
    mod makes all Farming automation costs free.

WHAT'S NEW IN 0.1.8
  - Without Mod Viewer, F3 opens an Auto Farmer settings window (harvest, compost, water,
    plant and grain mill toggles). With Mod Viewer installed, the same settings stay in
    Mod Viewer and F3 is not bound.

WHAT'S NEW IN 0.1.3
  - Auto Farmer options are independent; there is no master switch.

WHAT'S NEW IN 0.1.2
  - Openables that arrive during offline progress, such as geodes, are swept from the bank
    and opened shortly after offline progress ends.

WHAT'S NEW IN 0.1.1
  - The grain mill now tops up and restarts shortly after it runs dry, as well as on the
    2-hour timer.

Several conveniences in one mod. Everything uses the game's own bury, open, plant, harvest,
water, compost, mill, repair and pet actions, so XP, Prayer Points, bonuses, statistics and
offline progress stay correct.

AUTO BONE BURIAL
  Any bone received in the bank is buried immediately. Bones worth more than Big Bone are
  excluded by default, because they are used by Herblore and Beastcrafting:
    Large Bone (60), Small Dragon Bone (80), Dragon Bone (100), Large Dragon Bone (175)
  Each of those can be switched back on individually in settings.json (ExcludedBones).

AUTO OPENER
  Any openable item received in the bank is opened immediately. Opened loot that is itself
  openable or buryable is handled too. Items can be excluded in settings.json
  (ExcludedOpenables), so a chest type you want to keep is left alone.

AUTO FARMER
  Two toggles:

    No wine cost (default on)
      Removes the wine (and any other item/currency) normally charged for auto-plant,
      auto-harvest, auto-water and auto-compost.

    Automations (default on)
      Switches all four automations on for every purchased plot when a character opens, so the
      game's own automation does the work, including during offline progress. A plot bought
      during the session is picked up the next time you open the game.

  Some recipes and higher-tier plots have their own automation requirements. The mod checks
  them and writes a clear log line for each plot that cannot be automated yet, naming the plot
  and crop, so you know what is still gated.

  The mill is topped up from the bank with only the ingredients for the selected recipe.
  Flax is never auto-deposited (Fine Grain keeps its Wheat and Corn stocked), so it stays in
  the bank for you to use or deposit by hand. The mill is checked every 2 real hours
  (the game clock runs 1:1, so that is also 2 in-game hours) and is topped up as
  ingredients arrive. The time is saved per character, so quitting and reopening the game
  does not restart the timer. On the first run for a character it stocks immediately. If
  the mill is already running it is only topped up, never stopped or toggled off; if it
  is stopped, its selected recipe is started when ingredients are available. This part
  can be switched off with AutoMill.

AUTO RANCHING
  Two independent toggles:
    AutoRanchMaintenance (default on)
      Runs whenever the game lowers enclosure maintenance (about once an hour) and repairs
      every enclosure that needs it through the game's own Repair all. It also repairs on
      character load. If a repair cannot be afforded, the log names the enclosure and lists
      exactly what is missing, for example:
        Auto Ranching: could not repair Meadow (Basic Enclosure, 82%). Missing 3x Maple Logs
        (have 1), 1,200 GP (have 300).
      Repairs are done after offline progress finishes, not repeatedly during it.

    AutoRanchPets (default on)
      Whenever an animal wants petting, all animals that accept pets are petted through the
      game's own Pet all animals action. Petting waits until offline progress has finished.

AUTO AURORA
  Off by default. When enabled, any Aurora rare event that appears is activated
  automatically (Activate Now), including the skill and Combat Auroras and the
  global Astrology Aurora. Blue Moon and Blood Moon are not activated by this
  toggle. The toggle is at the top of the Melvor Auto settings page and saves as
  AutoAurora in settings.json.

AUTO COMBAT
  On by default. Configure it in Mod Viewer under Melvor Auto -> Auto Combat.
  Weapon upgrades and armour upgrades are separate toggles. The Combat style
  setting can be Auto (use the Melee/Ranged/Magic toggles) or force one style.
  It checks the current enemy's weakness and selects the best stance and a
  matching weapon from your bank. Stance-to-weapon mapping: Block -> 2H sword,
  Stab -> sword, Slash -> scimitar, Crush -> mallet. Melee, Ranged and Magic can
  each be disabled, and Auto Combat can upgrade weapons and armour from your bank
  when a higher tier is available. Only the sword/scimitar/mallet/2H and matching
  ranged/magic weapon families are used for stance swapping.
  The Defender setting chooses which defender to equip: "Best in slot" picks the
  best defender you own that your Defence level allows (same tier progression as
  armour), covering the regular tier defenders automatically. You can also pick
  one of the special defenders (Mantis, Shocking Nova or Drowned) to override
  Best in slot with that specific one. A same-tier defender replaces a shield,
  and a higher-tier shield is not downgraded.

AUTO SELLER
  Junk is sold automatically as it reaches the bank (Auto Sell Junk is on by
  default). Items gained during offline progress are swept after offline
  progress ends, so they are sold on the next login. To add a specific item, select it in the bank and tick
  "Auto-sell this item" in the item panel. The current stack is sold
  immediately, and any new copies are sold as they arrive. Locked stacks are
  skipped.

RESET
  The Reset button in Auto Sorter asks for confirmation, then deletes every tab
  except one and moves all items into a single tab named "Tab 1". This cannot be
  undone.

ALL ITEMS
  The All Items tab sits after Collectables in the bank tab bar. It opens a
  read-only, searchable grid of every stack in the bank, across all tabs. It only
  displays items; nothing is moved, sold or duplicated.

AUTO SORTER
  Off by default. Open the Bank and click Auto Sorter next to All Tabs.

  Quick setup builds several category tabs at once. Choose which tabs you want,
  preview the whole setup, then apply it. The selection is remembered in
  settings.json, and the Remove empty tabs option cleans up empty tabs afterwards.

  For individual tabs, hover over a tab in the Auto Sorter list and click the
  Sort this tab button that appears. It rebuilds that tab from the rest of the
  bank and returns non-matching stacks to Inbox.

  Sort creates every category ticked in Quick setup in one step,
  gives each tab an icon, and sorts matching items into them. The first tab
  acts as the Inbox but keeps its own label. Categories include Combat Gear,
  Melee/Ranged/Magic Gear, Astrology, Skilling Items,
  Ores & Bars, Woodcutting, Fish & Food, Cooking, Craft / Beastcraft, Fletch,
  Farming, Herb, Hunter, Monster Drops, Bones, Misc and Collectables.

  Preview shows how many stacks move in, how many return to Inbox and how many
  locked stacks stay. Nothing moves until Apply. Other tabs keep their contents and
  order; only the selected tab is rebuilt.

  Stacks that match the chosen type are pulled in from the rest of the bank.
  Stacks already in the selected tab that do not match move back to Inbox.
  Managed tabs are ordered by subtype and tier (ores before bars, each tier in
  order; raw fish before cooked, and so on), and the bank's own sort buttons use
  that order while Custom sorting is active.
  Locked stacks stay where they are unless "Move locked stacks" is enabled.
  The organizer only moves stacks; it never sells, deletes or changes quantities.

  Undo restores the previous layout until the game restarts. It refuses if tabs
  changed after Apply, so it cannot delete new tabs.

  Auto sort new items (default on) moves new Inbox stacks to an existing tab with the
  matching type name, then sorts that tab. It waits for offline progress to finish
  and does not fight Auto Burial or Auto Opener. Openables stay in Inbox while Auto
  Opener is on; their loot is routed after opening.

  Do not run Easy Bank Setup or Bank Organizer at the same time. Melvor Auto detects
  either folder and keeps its own organizer disabled until one is removed.

SETTINGS
  settings.json next to the DLL. The Mod Viewer edits the same file. Without Mod Viewer, press
  F3 for the Auto Farmer settings window; open the Bank and click Auto Sorter. Bone/open changes
  apply while the game runs; the farming automation flags are read when a character opens.
  Defaults:
    AutoBuryBones=true, AutoOpenItems=true,
    NoWineCost=true, Automations=true,
    AutoMill=true, AutoRanchMaintenance=true, AutoRanchPets=true,
    BankOrganizerEnabled=false, BankAutoRoute=true, BankSplitGearByStyle=true,
    BankSortOwnTabs=false, BankMoveLockedItems=false, BankKeepOpenablesInInbox=true,
    BankRemoveEmptyTabs=false,
    AutoCombatEnabled=true, AutoCombatStyle=Auto,
    AutoCombatMelee=true, AutoCombatRanged=true, AutoCombatMagic=true,
    AutoCombatWeaponUpgrade=true, AutoCombatArmourUpgrade=true,
    AutoCombatDefender=BestInSlot,
    AutoAurora=false,
    AutoSellJunk=true.
  available.json lists the bones and openable items Mod Viewer shows as icon cards.

INSTALL
  Extract this zip into the Melvor Idle 2 game folder, so the file ends up as
  mods\MelvorAuto\MelvorAuto.dll
  (Steam > Melvor Idle 2 > Manage > Browse local files)
  The zip already contains the mods\MelvorAuto\ folder, so extract it into the game folder,
  not into the mods folder.

UNINSTALL
  Delete the folder mods\MelvorAuto
  Nothing is written to the save.

This is a cheat: it automates actions that normally take time or clicks.
Unofficial, fan-made. Not affiliated with Games by Malcs or Jagex.

LICENSE
  MIT: free to use, change and share. See the repository's LICENSE file.

