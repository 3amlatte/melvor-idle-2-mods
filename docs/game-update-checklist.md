# Melvor Idle 2 game-update checklist

Run this whenever the game updates. Last checked game version is stored in
`dist/local/last-game-version.txt`; only notify the user when the version changed.

## 1. Detect the update

```powershell
(Get-Item 'G:\SteamLibrary\steamapps\common\Melvor Idle 2\Melvor2.exe').VersionInfo.FileVersion
(Get-Item 'G:\SteamLibrary\steamapps\common\Melvor Idle 2\Melvor2.exe').LastWriteTime
```

Compare with `dist/local/last-game-version.txt`.

Patch notes (Steam news API, no key needed):

```powershell
$r = Invoke-RestMethod 'https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=3218350&count=10&maxlength=0'
$r.appnews.newsitems | Where-Object { $_.title -match 'Game Update' } | Select-Object -First 1
```

## 2. Loader / engine compatibility

- Official loader **0.3.2** (game 0.11.9 / Godot 4.8) is installed; it includes
  `Godot.NativeInterop.Marshaling.Initialize()` in `Loader/Bootstrap.cs`.
- A built copy of 0.3.2 is kept at `dist/local/MelvorModLoader-0.3.2-win-x64.zip`
  (the Nexus API cannot issue download links without Premium, so it is built from
  upstream commit e82d994).
- After a game update check https://github.com/falorfrozen-cmd/MelvorModLoader
  commits/issues and the Nexus page (mod 2) for a newer loader; install the new
  official package/folder into `data_MelvorModLoader_windows_x86_64`.

## 3. Custom pet art — is it in the game yet?

Check whether the official pet textures now exist by searching the game exe
(PCK file table) for each pet's `.png.import` entry:

```powershell
$t = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes('G:\SteamLibrary\steamapps\common\Melvor Idle 2\Melvor2.exe'))
foreach ($n in 'Shooty','Jinx','Pip','Aaron','Sparrow','Arya','Toby') {
  "$n : " + $t.Contains("Assets/Pets/$n.png.import")
}
```

Or check `MelvorModLoader.log` for "Astrology pet graphic found (Shooty)."
(Better Astrology) — it only prints that when `res://Assets/Pets/Shooty.png`
exists.

Custom base-game pet art we ship:

| Pet | File | In More Pets | In Better Astrology |
| --- | --- | --- | --- |
| Shooty (Astrology) | `skillpets/astrologypet.png`, `astrologypet-storybook.png` | only when Better Astrology is off | own `pet.png` default and storybook override |
| Jinx (Magic) | `skillpets/magicpet.png` | yes | — |
| Pip (Prayer) | `skillpets/prayerpet.png` | yes | — |
| Aaron (Defence) | `skillpets/defencepet.png` | yes | — |
| Sparrow (Ranged) | `skillpets/rangedpet.png` | yes | — |
| Arya (Slayer) | `skillpets/slayerpet.png` | yes | — |
| Toby (Hitpoints) | `skillpets/hitpointspet.png` | yes | — |

More Pets' own dungeon-boss pets (`MorePets/icons/*.png`: BloodSummoner, Eraxi,
Ghelbak, KingBlackDragon, Kraken, Kythiss, Magmor, Mesmeris, Morgis, Qazarak,
ScarGolem, Zuraxa) are mod-added pets, so their icons remain needed.

When official art exists:
- More Pets automatically stops applying the custom skill-pet icons (it only
  overrides missing/placeholder icons).
- Better Astrology uses the game's own Shooty art by default. Its "Custom pet"
  checkbox reveals Flat and Storybook owl options and only overrides the official
  icon when ticked.
- More Pets uses the game's own skill-pet icons by default. Its "Custom skilling
  pets" setting (off by default) overrides them with the included Flat/Storybook
  art; Better Astrology still owns Shooty when installed.

## 4. Patch-note feature audit

Read the changelog and check each note against the mod features below. Report
anything the game now does natively, or any game fix that changes our
behaviour/limits:

- Melvor Auto: bone burial, opener, free Farming automation + compost,
  requirement logging for automation, grain mill stocking, Ranching repair and
  petting, melee-only Auto Combat stance/weapon/armour upgrades, Auto Sell
  (multi-select, Keep 1), All Items tab, Bank Auto Sorter (private local build,
  50-tab limit and unique-tab-name rules apply since 0.11.9).
- Never Idle: idle fallback, pre-offline start, Time Skip integration, F5 window
  when Mod Viewer is absent.
- Time Skip: skip up to 7 days, offline progress handling, F4 window when Mod
  Viewer is absent.
- Better Astrology: shared knowledge/unlock points, knowledge/XP/sighting
  multipliers, gold drops, ETA lines, upgrade markers, constellation colours,
  per-constellation reset button, custom Shooty pet art/bonus.
- More Pets: dungeon-boss pets with buffs, custom skill-pet art fallback.
- Farming Multipliers (private): 5x mill speed (configurable) + crop output
  multiplier; Speedy Mill folded in.
- No Negative Gear: clamps negative combat stats, removes negative equipment
  bonuses, keeps enemy-applied/lower-is-better values.
- Mod Viewer: mod list, settings pages, themes, enable/disable, restart.
- Seed Return (Lite/Standard/Max), Passive Cooking/Smelting, Mastery ETA,
  Bigger Pastures, Big Text, Feather Value, Unlimited Offline, Melvor Town
  (private), Backup Saver.

Game-side changes that already replaced or overlapped something:
- 0.11.9: "Added all remaining Pet artwork" (Shooty, Jinx, Pip, Aaron, Sparrow,
  Arya, Toby).
- 0.11.9: "Fixed various issues with Farming attempting to automatically plant
  Crops when automation requirements were not met."
- 0.11.9: "Astrology node status icons now display orange instead of green
  when you have enough knowledge to unlock, but some unlock requirements are
  not met."
- 0.11.9: "Added a 'Sell All But 1' option to the Bank's multi-select mode."
- 0.11.9: Max 50 bank tabs, unique tab names, Godot 4.8 (font rendering change).

## 5. After checking

Update `dist/local/last-game-version.txt` with the new version and date, then
send the user a short report: version, patch highlights, pet-art status, and
any mod features that are now redundant or need changing.
