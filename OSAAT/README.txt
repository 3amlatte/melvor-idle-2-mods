ONE SKILL AT A TIME (OSAAT)
for Melvor Idle 2 (tested on 0.11.9-alpha), needs Melvor Mod Loader 0.2.0+

In game the mod and its game mode are called "OSAAT". On Nexus / GitHub the full
name is "One Skill at a Time (OSAAT)".

WHAT'S NEW IN 0.1.33
  - The shop now stocks materials for Shop upgrades only. Materials used only
    by Bank Item Upgrades or Ranching enclosure upgrades are no longer stocked.
    This removes Silver Ore, Silver Bar, Nightreed, Nightreed Braid, Black Fang,
    Harpy Feather, Glass Jar, Emerald, Ruby, Sapphire, Mind Rune and the
    Item-Upgrade-only arrows and bolts.
  - Removed duplicate shop entries across subcategories. Each item now appears
    in one subcategory only (logs under Woodcutting, Uncut Topaz under Mining,
    Pack of Vials under Crafting, and hides/feathers/Raw Beef under Ranching).

WHAT'S NEW IN 0.1.32
  - Removed all uncut gems except Uncut Topaz from the shop. Uncut Diamond and
    Uncut Jadestone were already removed; Uncut Emerald, Uncut Ruby and Uncut
    Sapphire are now also excluded.

WHAT'S NEW IN 0.1.31
  - Removed every remaining shop material whose easiest way to obtain requires
    skill level 70 or higher. This includes high-level logs, ores, bars, fish,
    cooked food, crops, hides, feathers, ammunition, leathers and runes.

WHAT'S NEW IN 0.1.30
  - Removed tree logs from the Farming shop subcategory; those logs now
    appear only under Woodcutting. The Farming category stocks crops and herbs
    only.

WHAT'S NEW IN 0.1.29
  - Trimmed the Shop's material stock to materials that are actually needed for
    in-game upgrades, directly or through their recipe chains: Shop tool,
    station and other upgrade purchases, Item Upgrades and Ranching enclosure
    upgrades. Unrelated logs, ores, fish, foods, crops, animal products,
    ammunition, crafting materials and runes are no longer stocked, leaving a
    much smaller upgrade-material shop.

WHAT'S NEW IN 0.1.28
  - The level 99 celebration now says "You reached 99 in <skill>." and no
    longer adds "without touching another skill", since completed 99 skills
    can keep being trained.

WHAT'S NEW IN 0.1.27
  - OSAAT Shop material prices are now 12% lower than in 0.1.26 (the previous
    price multiplied by 0.88, rounded up to the next gold).

WHAT'S NEW IN 0.1.26
  - OSAAT Shop material prices are now 25% higher than before (the previous
    marked-up price multiplied by 1.25, rounded up to the next gold).

WHAT'S NEW IN 0.1.25
  - Skills that have reached level 99 now keep gaining XP. Previously OSAAT
    disabled XP gain for completed skills, so continuing to fish at 99 (for
    example, to supply Cooking while Cooking is your active skill) gave no
    Fishing XP. Completed skills remain unlocked and usable, and now also keep
    their XP gain enabled online, offline and during Time Skip. Locked,
    unfinished skills still cannot gain XP, and the level 99 celebration/chooser
    still appears when the active skill first reaches 99.

WHAT'S NEW IN 0.1.24
  - Loading an OSAAT character that is already training a skill now opens that
    skill's page instead of the game's default Woodcutting page, so a locked
    skill's trees/actions are not left on screen.

WHAT'S NEW IN 0.1.23
  - Completed level-99 skills now stay usable for gathering and production
    without gaining XP, so you can still fish at 99 after choosing your next
    skill (for example to supply Cooking). Unfinished skills stay locked and
    only the current skill trains.
  - Skill categories and upgrades in the Shop are now locked/disabled until that
    skill is unlocked in OSAAT (the active skill or a completed 99 skill). The
    category button is disabled and locked purchases cannot be bought until the
    skill becomes available.
  - All OSAAT material purchases in the Shop's Items & Materials category now cost
    30% more gold.
  - Opening the Items & Materials tab no longer freezes the game: the material
    purchase cards are now created gradually a few per frame instead of all at
    once, while keeping the same shop cards and buy behaviour.

WHAT'S NEW IN 0.1.21
  - Removed the "All skills are locked for now..." subtitle from the first-skill
    chooser.

WHAT'S NEW IN 0.1.20
  - Removed the explanatory note under the Level 99 celebration summary
    ("The skill you just finished stays complete...").

WHAT'S NEW IN 0.1.19
  - Fixed Time Skip / offline progress stalling when the active OSAAT skill reaches
    99 mid-skip. The skill now simply stops gaining XP while the rest of the skip
    finishes normally, then the celebration opens.
  - Fixed the stray "</center>" text on the Level 99 celebration card.

WHAT'S NEW IN 0.1.18
  - Removed the coloured glow/bubble around the active and completed sidebar
    skills. Unlocked skills now simply stay in full colour while locked skills
    remain greyed out and disabled.

WHAT'S NEW IN 0.1.17
  - Fixed the OSAAT gamemode selection card icon collapsing to zero size; it
    now shows the new OSAAT icon at the card's original 64x64 icon size.

WHAT'S NEW IN 0.1.16
  - The OSAAT gamemode card on the Create Character screen now shows the new
    OSAAT save icon instead of the default crossed swords.
  - Skip Tutorial / Onboarding is now always applied to OSAAT characters by
    default; the option stays hidden on the OSAAT card and needs no selection.

WHAT'S NEW IN 0.1.15
  - Replaced the main menu save card icon with the flat golden-hour mountain
    road emblem in the OSAAT banner palette (umber, amber and gold).

WHAT'S NEW IN 0.1.14
  - The main menu save card icon for OSAAT saves now uses the golden mountain
    road emblem instead of the hourglass logo.

WHAT'S NEW IN 0.1.13
  - OSAAT save cards on the main menu now say "OSAAT Mode" and show the OSAAT
    emblem instead of the default "Standard Mode" label and crossed swords icon.

WHAT'S NEW IN 0.1.12
  - Locked sidebar skill icons now stay visible and are greyed out/dimmed while
    disabled, instead of being hidden by the old screen-blur overlay.

WHAT'S NEW IN 0.1.11
  - Removed the level line from the skill cards on the skill chooser screen.

WHAT'S NEW IN 0.1.10
  - Removed the hover tooltips from the skill cards on the "Choose your first
    skill" / "Choose your next skill" screen.

WHAT'S NEW IN 0.1.9
  - The welcome screen now shows the OSAAT "One Skill at a Time" mountain
    banner at the top of the popup (art\banner.png).

WHAT'S NEW IN 0.1.8
  - Removed the welcome screen's top-left "OSAAT / One Skill at a Time"
    header, the top-right skills-at-99 counter, and the quote line.
  - Time Skip and Unlimited Offline compatibility: OSAAT now reasserts its XP
    and action locks before every manual offline skip and after offline
    progress, and if the chosen skill reaches 99 during a skip/offline period
    the skip stops training it instead of continuing past 99. The celebration
    screen opens as soon as the game resumes.

WHAT'S NEW IN 0.1.7
  - Welcome/chooser/celebration screens restyled to use Melvor's own popup panel,
    gamemode card and green/cancel action-button assets with a warm brown,
    parchment and gold palette.
  - Removed the old custom logo/icon and its stray "OSAAT)" text from the
    welcome screen; the header now uses a clean OSAAT text title.
  - Added a "Back to Main Menu" button on the welcome screen that cancels the
    brand-new character without saving it, removes its OSAAT state file and
    returns to the main menu.

WHAT'S NEW IN 0.1.6
  - Farming and Ranching continue as normal: OSAAT no longer pauses their passive
    timers. They stay passive skills and can keep progressing alongside the chosen
    skill, including the Grain Mill.

WHAT'S NEW IN 0.1.4
  - All gamemode cards are now the same width. The OSAAT rules label wraps to
    the card's 400px width instead of making the OSAAT card 100px wider.
  - Standard Mode's and OSAAT's green Select buttons now match exactly in width,
    height and vertical position. The Skip Tutorial row stays in OSAAT's layout
    as an invisible placeholder, so its Select button lines up with Standard's.

WHAT'S NEW IN 0.1.3
  - Standard Mode's and OSAAT's green Select buttons now sit at the same height
    at the bottom of their cards.
  - OSAAT Rules text now reads "Pick the first skill." instead of "Pick a first
    skill."

WHAT'S NEW IN 0.1.2
  - All gamemode cards (Standard Mode, OSAAT and Coming Soon) now stretch to the
    same height on the Create Character gamemode selection screen.

WHAT'S NEW IN 0.1.1
  - In-game name is now "OSAAT" (no closing parenthesis) everywhere.
  - The gamemode card no longer repeats its rules heading and no longer shows the
    "Reach 99 in all 25 skills to reach max level" line; the welcome screen's copy
    of that line is gone too.

OSAAT is a complete game mode, selectable only when making a new character.

  - New game mode: the Create Character -> gamemode selection screen gets an
    OSAAT card beside the standard mode. Existing characters are untouched and
    standard characters never get OSAAT rules.
  - One skill at a time: a new OSAAT run opens with a welcome screen explaining
    the rules. Every skill is blurred and locked, and nothing can be trained
    while you are choosing. The skill picker then lets you unlock exactly one
    skill; that skill lights up and is the only one that can be trained.
  - Level 99: when the chosen skill reaches 99, a celebration screen tells you
    how many more 99s are left until max level, then you pick the next skill.
  - 2.5x shop sales: everything an OSAAT character sells to the shop for is
    worth 2.5x the normal price.
  - Shop-upgrade material stock: new per-skill subcategories are added under the
    game's "Items & Materials" Shop category, with item art and titles. They
    stock only materials needed directly or through their recipe chains for
    Shop upgrades (tools, stations, farming/mill/hunting upgrades and other Shop
    purchases): logs, bars, relevant ores/gems, fish/food, firemaking
    by-products, crops/herbs, animal products, ammunition, crafting materials
    and runes. Materials used only by Bank Item Upgrades or Ranching enclosure
    upgrades are excluded. These additions help with Shop upgrades when the
    skill needed to gather the material is locked.
  - Runs use the game's own XP and action components: XP gain is switched off
    for locked skills and incompatible actions are stopped, so only the chosen
    skill progresses.

NEXUS / GITHUB DESCRIPTION (draft)
  One Skill at a Time (OSAAT) turns Melvor Idle 2 into a focused run: you may
  only train one skill at a time. Choose your first skill, train it to 99, then
  choose the next, all the way to max level.

  OSAAT is a game mode selected when creating a new character. A welcome screen
  and skill picker appear at the start, all other skills stay blurred and locked,
  and the skill you choose lights up. Every time you hit 99, a celebration shows
  your progress and how many more 99s remain before max level.

  OSAAT also boosts the economy: everything sells to the shop for 2.5x the
  normal price, and the Shop stocks Shop-upgrade materials under "Items &
  Materials" (one subcategory per skill) with item icons. Only materials used
  directly or through their recipe chains for Shop upgrades are stocked. These
  additions help with Shop upgrades when the materials you need come from a
  skill you cannot train yet.

FILES
  OSAAT.dll, README.txt, 3am.mod, group.txt, art\banner.png, art\save-icon.png
  and art\logo.png.
  State: state\<save-id>.json next to the DLL (never written into the save).
  State files are created when an OSAAT character is made.

ART
  docs\add-banner-text.py builds art\banner.png from docs\banner-source.jpg.
  docs\make-save-icon.py builds art\save-icon.png from docs\save-icon-source.jpg.
  docs\make-osaat-art.py builds the legacy art\logo.png wordmark.
  docs\make-nexus-art.py builds the Nexus header, banner and thumbnail in dist\nexus.

INSTALL
  Windows: Extract the zip into the game folder (Steam > Melvor Idle 2 > Manage >
  Browse local files) so it becomes mods\OSAAT\ with the art folder beside the DLL.
  macOS: Install Mod Loader for MacOS, then extract the macOS zip into:
      ~/Library/Application Support/MelvorModLoader
  The mod lands in mods\OSAAT\.
