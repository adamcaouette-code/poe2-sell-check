# PoE2 Sell Check

[![Latest release](https://img.shields.io/github/v/release/adamcaouette-code/poe2-sell-check)](https://github.com/adamcaouette-code/poe2-sell-check/releases/latest)
[![Build and test](https://github.com/adamcaouette-code/poe2-sell-check/actions/workflows/build.yml/badge.svg)](https://github.com/adamcaouette-code/poe2-sell-check/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows 10 and 11, 64-bit](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D6)

A small Windows app for **Path of Exile 2**. Hover an item, press one button, and a card tells you what to do with it: sell it, craft on it, salvage it, disenchant it, vendor it, or check the listings first.

![Example cards: Sell, Salvage and Worth](docs/cards.png)

I kept selling good items too cheap because the in-game price check was hard to trust. I wanted something that takes one click and gives one clear answer.

Keep the mouse over the card to see why:

![The card with its details open](docs/details.png)

*Screenshots use test prices and show an earlier look. Version 3.0 has new gothic art.*

It's free and open source (MIT). No account, no ads, no tracking, and no administrator rights.

## Contents

- [What you get](#what-you-get)
- [Requirements](#requirements)
- [Install](#install)
- [First run](#first-run)
- [How to use it](#how-to-use-it)
- [Features in detail](#features-in-detail)
- [Settings](#settings)
- [Updating](#updating)
- [Uninstalling](#uninstalling)
- [Where everything is kept](#where-everything-is-kept)
- [Privacy](#privacy)
- [What it doesn't do](#what-it-doesnt-do)
- [Troubleshooting](#troubleshooting)
- [Questions](#questions)
- [For developers](#for-developers)
- [Contributing](#contributing)
- [Security](#security)
- [What's planned](#whats-planned)
- [Credits](#credits)
- [License](#license)

## What you get

- **One press, one answer.** Sell, Craft, Salvage, Disenchant, Vendor or Check, with the price and a reason in a few words.
- **Prices from two sources, plus live listings.** poe.ninja for uniques, currency and other market items, StashSage for rares, and the trade site's cheapest comparable listings when you click for them.
- **Judged the way a buyer looks at it.** Mods, DPS and defences are rated against what's possible at that item level.
- **Safety rules.** The app never tells you to destroy an item while any evidence says it may sell.
- **Compare with your gear.** Hold Ctrl and press: Swap or Keep, what you'd gain and lose, and where your resistances end up.
- **Leveling up.** Items judged for your level, class and build while you level.
- **Characters.** Up to 20, each with its own gear, build, resistances and level.
- **Find an upgrade.** Your weakest slot first, with a ready-made trade search.
- **Crafting for yourself.** Says when one open prefix or suffix could beat what you wear.
- **Waystone warnings.** "Don't run this" on a mod that kills your build.
- **Price lookup.** Prices by name for things you don't have, and a skill gem search.
- **Recent checks.** The last two weeks of checks, sortable, with an "in shop" mark.
- **Installs itself.** One file, your own user folder, no registry changes. Delete one folder to remove it.

## Requirements

- 64-bit Windows 10 or 11
- Path of Exile 2 with English item text
- An internet connection, for prices
- The Microsoft Visual C++ 2015-2022 x64 runtime. Most PCs have it. If Windows says `VCRUNTIME140.dll` is missing, install it from [Microsoft](https://aka.ms/vs/17/release/vc_redist.x64.exe).
- Optional: a free [StashSage](https://rheinze08.github.io/StashSage/#api-access) key, for prices on rares. Without one the app still scores the mods, but it can't show a price for rares.

## Install

1. Download `PoE2SellCheck.zip` from the [latest release](https://github.com/adamcaouette-code/poe2-sell-check/releases/latest).
2. Unzip it. The app can't install itself from inside the zip.
3. Open `PoE2SellCheck.exe`. Windows may warn you, because the app isn't signed. See [Checking your download](#checking-your-download).

That's the whole install. There is no setup wizard. The first time you open it, the app:

- copies itself to `%LOCALAPPDATA%\PoE2SellCheck\PoE2SellCheck.exe` and checks the copy byte for byte,
- puts a **PoE2 Sell Check** shortcut on your desktop (first install only),
- starts the installed copy and opens Settings.

After that you can delete the zip and the unzipped folder. The zip also holds `LICENSE` and a `licenses` folder, which are only there to read.

It needs no administrator rights, and it writes nothing to the registry, Program Files or the Start menu. Because of that, it doesn't appear in Windows' list of installed apps. See [Uninstalling](#uninstalling).

### Checking your download

Releases are built by [GitHub Actions](.github/workflows/build.yml) from the code in this repository, tested on Windows, and published with a SHA-256 checksum. In PowerShell:

```
Get-FileHash PoE2SellCheck.zip -Algorithm SHA256
```

It should match the line in `SHA256SUMS.txt` on the release page. With the [GitHub CLI](https://cli.github.com) you can also check where it was built:

```
gh attestation verify PoE2SellCheck.zip --repo adamcaouette-code/poe2-sell-check
```

## First run

Settings opens by itself the first time. Two things are needed before the app does anything:

1. **Your check button.** On the **Keybindings** tab, click the top button, then press the key or mouse button you want. Pick one the game doesn't use, like a mouse side button.
2. **Your league.** On the **Player settings** tab, pick it from the list.

Press **Save**. A message by the clock says the app is running and which button to press. If you close Settings without choosing, the app exits. Open it again from the desktop shortcut.

To get prices for rares, paste your StashSage key on the **App settings** tab. The app tests it and tells you if it works.

## How to use it

### The keys

| To do this | Press |
|---|---|
| Check an item | Your check button, with the mouse over the item |
| Compare it with your gear | Ctrl + your check button |
| Save it as the piece you're wearing | Hold Ctrl + your check button for 2 seconds on a card that says Swap |
| Open matching listings in your browser | Your check button again on the same item, while its card is open |
| Look up a price by name | Your check button twice, with no item under the mouse |
| Level up or down (only while Leveling up is on) | Ctrl + scroll up, Ctrl + scroll down |

- The check button can be a mouse side button, the middle mouse button, or almost any key. Ctrl, Shift, Alt, the Windows key, Esc, Enter, Space, Tab, Caps Lock and C can't be used.
- The level keys can be changed under **Keybindings**. The wheel needs Ctrl, Alt or Shift held with it, because the wheel alone belongs to the game.
- Your button is only taken over while Path of Exile 2 is the window in front. Everywhere else it works normally. It's also let go while Settings is open or the app is paused.

### The card

- It opens at your mouse and never takes the keyboard away from the game.
- **Rest the mouse on it** to open the details: each mod rated on its own line, the notes, and the listings section.
- **Click "Similar Items Listed"** to load up to four comparable listings into the card.
- **Press your button again** on the same item, while its card is open, to open the matching search on the trade site.
- **Click anywhere else, or move the mouse well away,** and it closes.
- The strip at the bottom shows today's rates, such as "1 Div = 18 Chaos" and "1 Chaos = 26 Ex", and says so when they're more than a few hours old.

Ratings are written out, and marked with signs as well as colour: `+` Good, `•` Mid, `-` Bad, and a **Perfect** tag for a top-tier mod with a top roll. Each mod line also gives its tier and roll, such as "104 to armour (T2, low roll)". A summary line sits above them, such as "Armor: Good, Evasion: Good, Res: ok".

### What the card can say

| The card says | What it means |
|---|---|
| **Sell** | Worth listing. It shows the price to ask, and what to drop to if there's no sale in a day. |
| **Craft** | Strong mods and room for more. Try for more before you scrap it. A hammer marks any item worth crafting on. |
| **Salvage** | Its quality or sockets are worth more than a sale. It shows what you'd get. |
| **Disenchant** | Not worth listing. Take the shards. |
| **Vendor** | Not worth listing, and nothing to break down. |
| **Check** | The app isn't sure and says why, such as "Price sources disagree", "Estimates are far apart", "It has a hidden mod" or "Strong for level 42". Look at the listings first. |
| **Worth** | Currency and other stackables: what one is worth, what your stack is worth, and a table in divine, chaos and exalted. |
| **Identify** | Its mods are still hidden. |
| **Run it** / **Skip** | A waystone that's better run than sold, or one with a mod from your Dislike list ("Don't run this"). |
| **Pricing** | Still waiting for StashSage. The card updates by itself. |
| **Swap** / **Keep** | On a comparing card: whether it beats what you wear. |
| **Equip** / **Later** | While Leveling up is on: wear it now, or at the level it needs. |

### The menu by the clock

The app lives by the clock as a raven icon. If you can't see it, click the small arrow that shows hidden icons.

- **Double-click** it for Recent checks.
- **Right-click** it for the menu: Recent checks, Settings, Price lookup, Find an upgrade, Character (switch who you're playing), My gear (click a piece to remove it), Pause, About and Exit.

**Pause** stops the app listening to your button until you untick it.

## Features in detail

### Pricing

- **Uniques, currency and market items** are priced from poe.ninja: currency, fragments, runes, uncut and lineage support gems, essences, soul cores, idols, tablets, league items and every kind of unique.
- **Rares** are priced by StashSage, which gives two estimates. When they agree you get one price. When they're far apart, or only one reaches your minimum, the card says Check and shows both.
- **Live listings.** Click the listings section and the card shows up to four of the cheapest comparable listings, dearest first, with a weapon's DPS or an armour piece's largest defence. The recommended price is the third cheapest seller's among items at least as good, so one or two mistakes or bait prices don't set it. A weapon is matched on its DPS and +skill levels, other gear on its strongest stats.
- **Your minimum.** Sales below the lowest price worth selling (1 to 100 exalted, 10 unless you change it) are skipped in favour of the salvage or disenchant value.
- **Currency.** A stack shows what one is worth, what all of it is worth, how many it takes to buy one of each main currency, and whether the price is up, down or steady this week.
- **Already priced?** If the item has your price note on it, the card says whether it fits the estimate, and warns when it looks too low.

These are asking prices: the trade site doesn't say what sold. StashSage is weak at some types, like shields, traps and most tablets, and those are marked as a rough guess. The trade site also limits how often anyone may search, so after many searches in a few minutes the listings pause for a while. That is why they load only when you click for them, and why the same search is answered from memory for five minutes.

### How items are judged

- Mods, DPS and defences are judged against what's possible **at that item level**.
- A weapon shows its **Physical, Elemental and Total DPS** (and Chaos, if it has any) under its name, from the damage as the item shows it now. The advice and listing searches count physical damage at 20% quality, so their total can be higher.
- The reason is given in a few words, like "T1 life, but no movement speed".
- Some rares are never given a price, even when sellers ask a lot for similar ones: a weapon under the DPS end-game buyers look for, armour with very low defences, boots without good movement speed, a wand or staff with none of the caster stats, and items with only low rolls. The card says why and what to break them down for, or says Check if one mod might still sell it.
- Gear that's strong for its level is spotted. StashSage doesn't look at level, so those say Check, and the listings only show gear for about the same level or lower.
- Waystones, charms, flasks, relics, tablets, jewels, trial keys and unidentified items each have their own scoring.

### Safety rules

Salvaging, disenchanting and vendoring can't be undone, so every card passes one last check before it's shown. The app never advises any of the three when:

- a price source says the item may sell for more than your minimum,
- you could wear it (while Leveling up is on),
- a price is still on its way,
- it has good stats and there's no price to go by,
- low defences are its only fault.

A card that would break a rule says Check instead, and the item is written to `rule-breaks.log` on your PC so you can send it in a bug report. The rules are tested against hundreds of made-up items every time the app is built.

### Comparing gear

Hold Ctrl and press your button on an item.

- The first piece for each slot is saved as the one you're wearing. After that, items are compared with it, and the card says **Swap** or **Keep**, the change in weapon DPS, and what you'd gain and lose. A two-handed weapon takes your off hand off, and a shield, focus or quiver takes a two-handed weapon off (a bow keeps its quiver). The card says so. Click "I'm wearing this now" after swapping, or keep Ctrl and your button held for 2 seconds on the new item: it is saved over the piece it was compared with (for rings and one-hand weapons, the one the card picked), and the card offers **Undo**.
- In Settings, under **Build**, you can import a guide's `.build` file, or a zip of them. The file picker opens in the game's own build planner folder when it has builds in it. The app takes the **stats** the guide asks for in each slot, not its exact items. A stat that more slots ask for counts for more. An x removes a stat from what the app looks for, and **Put all back** restores them. You can also lean the advice towards damage or towards staying alive.
- With your resistance totals typed in, a swap is judged by where it leaves you. See [Your resistances](#your-resistances). Without them, a clear upgrade still says Keep if it would lose 20 or more points of one resistance, because the app can't see your totals.
- DPS is the weapon's own, without runes and at 20% quality, not your character's. Damage types your build's weapons don't use barely count. Passives, gems and the special effects of uniques aren't scored.
- **My gear** in the menu by the clock lists what's saved: weapon, off hand, helmet, body armour, gloves, boots, amulet, belt, two rings, life flask, mana flask, up to six charms and a jewel.

**Flasks, charms and jewels** are compared too, but the app doesn't guess how much one stat is worth against another. It says **Swap** or **Keep** only when one is at least as good in every way. Otherwise it says **Check** and lists what you'd gain and lose. It also says Check for a different unique, or a "reduced" or "taken" mod it can't call good or bad.

- Life flasks are compared with your life flask, mana flasks with your mana flask.
- A charm is compared with your charm of the same kind (a Silver Charm with a Silver Charm). A new kind is saved in an empty place. The app can't see how many charm slots your belt gives.
- Jewels go in many sockets, so save the weakest one you use. New jewels are compared with that one.

#### Your resistances

In Settings, under **Resistances**, type your fire, cold, lightning and chaos totals from the character sheet, **before the cap**, and your caps (75 unless something raises or lowers them). Type all four totals, or leave all four empty.

- The app keeps the part that doesn't come from your saved gear (total minus gear, runes included), so after a swap the new total is that part plus your new gear. Save the gear you're wearing first or afterwards: saving a piece into an empty slot doesn't change your totals, replacing one does, and Undo puts them back.
- Compare then says nothing about resistance you can spare, and says what you'd end up with when a swap drops one under its cap, such as "Fire res drops to 61%". It says Keep when the drop is 10 or more (20 for chaos). Resistance over the cap doesn't count as a gain.
- The same tab lists what each act takes off fire, cold and lightning resistance.
- Settings shows when you typed them. Type them again if your passives change, since the app can't see those.

### Leveling up

In Settings, under **Player settings**, tick **Leveling up** and choose your class and level. While it's on, items are judged for your level, class, build and the gear you've saved. What counts as good starts low and climbs in steps (milestones) until it's what your build's guide asks for. A piece you could wear now or soon isn't advised to be salvaged. With it off, everything works as before. The steps are in [`blood/leveling.blood`](blood/leveling.blood).

When you level up in the game, press Ctrl + scroll up. Ctrl + scroll down takes a level back. A small card confirms your new level, and at a milestone it names the slots to look at next. The level keys work only while the game is in front and Leveling up is ticked, and other scrolling isn't touched.

The ten classes are Druid, Duelist, Huntress, Mercenary, Monk, Ranger, Shadow, Sorceress, Warrior and Witch. Your class only leans the advice. It never forbids anything.

Leveling up is new in 3.0, and its numbers are estimates. If a verdict looks wrong for your level, please open an issue.

### Characters

Each character keeps its own gear, resistances, build and removed stats, what matters most to you, class, level, Leveling up and waystone mods. Pick the one you're playing from **Character** at the top of Settings or in the menu by the clock. **New character**, **Rename** and **Delete** are beside it. Delete also deletes that character's saved gear file. There's room for 20.

The app can't tell which character you're on, so a comparing card names whose gear it used.

### Find an upgrade

Pick **Find an upgrade** in the menu by the clock. It needs a build and saved gear. It lists your saved slots, the weakest fit for your build first, with a short reason. Click a slot to see up to three stats it will search for, each a little above what you wear now. Untick any to loosen the search. While Leveling up is on, it asks for less and only for gear you can wear at your level. **Open search** opens one trade search in your browser, with your budget if you typed one. If your build uses a unique in that slot, there's a button to search for it by name. Flasks, charms and jewels aren't listed.

### Crafting for yourself

When an item you check has an open prefix or suffix, the app tries each kind of mod that can roll on that base at that item level, at a middling tier and the middle of its range, and scores the result the same way Compare does. If one would beat what you wear, the opened card says so, such as "For you: an average life roll would beat your ring". It isn't a promise, and it gives no odds. It says nothing for corrupted items, full ones, ones that already beat yours, or items copied without the advanced descriptions that show which places are taken.

### Waystones

In Settings, under **Waystones**, there are two lists: **Prefer** and **Dislike**, for the mods that kill your build. Both are empty to begin with, and a mod can be in only one. A waystone with a disliked mod says **Don't run this** and names it, whatever its numbers are. A preferred mod on a waystone is named on the card. An unidentified waystone says its mods can't be checked yet. No warning only means none of the mods in your Dislike list was found: a mod newer than the app's list can't be added.

### Price lookup

For things you don't have, such as a recipe's rewards or something in the in-game market: press your button with no item under the mouse, and press it again while the card says no item was found. Or pick **Price lookup** in the menu by the clock.

- **Items tab.** Type part of a name, or a kind such as runes, gems, shields, bows or rings. Separate several with commas to compare them. It lists everything poe.ninja prices, but not rares.
- **Skill gems tab.** Type a skill's name and level. It lists the cheapest gems for sale on the trade site with their sockets, quality and corruption. The site is asked only when you press Search.

### Recent checks

Everything you checked in the last two weeks, up to 500 items, kept in one file on your PC. Double-click the icon by the clock, or pick **Recent checks** in its menu.

- Columns: Item, Price, What to do, How sure, Checked and In shop. Click a column title to sort.
- **See listings** opens that item's trade search. **Mark as in shop** keeps track of what you've listed (you click it yourself, because the app can't see your shop). **Remove** takes a check out, and **Clear all** empties the list and deletes both logs.
- Checking the same item again updates its row instead of adding another.

## Settings

The character row is at the top, **Save** is at the bottom right, and the rest is in six tabs:

| Tab | What's on it |
|---|---|
| **Keybindings** | The check button, the level keys, and a reminder of every key the app listens to. |
| **Player settings** | Your league, class, level, Leveling up and saved gear. |
| **Build** | Your build, the stats it looks for, what matters most to you, and seller accounts to leave out of listings (your own, for one). |
| **App settings** | Your StashSage key, the lowest price worth selling, card text size, Start with Windows and Animations (nothing is animated yet). |
| **Resistances** | Your totals and caps, and what each act takes off. |
| **Waystones** | Your Prefer and Dislike lists. |

- **When your league ends,** poe.ninja still answers with its last prices. Once the league is gone from poe.ninja's list, every card says it has ended. Pick the new one in Settings. The app doesn't switch by itself.
- **Start with Windows** (off unless you tick it) puts a shortcut in your own Startup folder, and unticking removes it. Turning it off in Task Manager's Startup tab also works, though the box stays ticked.
- **Card text size:** Normal, Large or Larger. The whole card grows, and never taller than your screen.

**Keyboard.** Tab moves around the Settings, Recent checks, Price lookup and Find an upgrade windows and Esc closes them. In the lists in Settings, Space ticks the picked waystone mod or removes the picked stat. In Recent checks, Enter opens the listings and Delete removes the check.

## Updating

The app never checks for updates and never downloads anything by itself. To update:

1. Download the new `PoE2SellCheck.zip` from the [latest release](https://github.com/adamcaouette-code/poe2-sell-check/releases/latest) and unzip it.
2. Open `PoE2SellCheck.exe`.

It asks the running copy to close, replaces the installed file and starts the new version. Your settings, key, saved gear and history are kept.

- If the new version doesn't start, the old one is put back.
- Opening an older version than the one installed opens the installed one instead, and says so.
- To hear about new versions, use **Watch > Custom > Releases** at the top of this page.

## Uninstalling

There's no uninstaller because there's very little to remove.

1. In Settings, under **App settings**, untick **Start with Windows** and press Save.
2. Right-click the icon by the clock and choose **Exit**.
3. Delete the folder `%LOCALAPPDATA%\PoE2SellCheck`. Paste that into the File Explorer address bar to find it. It holds the program and everything it saved.
4. Delete the **PoE2 Sell Check** shortcut from your desktop.

Or, after step 2, in PowerShell:

```powershell
Remove-Item "$env:LOCALAPPDATA\PoE2SellCheck" -Recurse -Force
Remove-Item (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'PoE2 Sell Check.lnk') -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'PoE2 Sell Check.url') -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'PoE2 Sell Check.lnk') -ErrorAction SilentlyContinue
```

That removes everything the app put on your PC. Nothing is left in the registry, Program Files or the Start menu, because nothing was ever put there. Build files you imported are copies, so the originals in your game folder are untouched. If Windows clipboard history is on, item text you checked may still be in it until you clear it.

To keep your settings for later, copy the folder somewhere first. To remove only your data and keep the app, exit it and delete everything in the folder except `PoE2SellCheck.exe`.

## Where everything is kept

Everything is in one folder, `%LOCALAPPDATA%\PoE2SellCheck` (usually `C:\Users\<you>\AppData\Local\PoE2SellCheck`):

| File or folder | What it holds |
|---|---|
| `PoE2SellCheck.exe` | The installed program. The data, fonts and art it needs are inside it. |
| `settings.txt` | Your button, level keys, league, minimum price, card text size, whether animations are on, chosen build, removed stats and what matters most to you, your class, level and whether Leveling up is on, your upgrade budget, the seller accounts to leave out of listings, your Prefer and Dislike waystone mods, and your StashSage key encrypted by Windows for your account. |
| `characters.txt` | Your characters' names and choices (build, removed stats, what matters most, waystone lists, class, level and Leveling up). |
| `gear.txt` | The text of the gear, flasks, charms and jewel you saved for comparing, and if you typed them, the part of your resistances that doesn't come from that gear, your caps and the date. |
| `gear-1.txt`, `gear-2.txt`, ... | The saved gear of each character after the first. |
| `builds.txt` | The stats from builds you imported. |
| `history.tsv` | Items you checked (name, price, trade link), up to 500 and two weeks. |
| `stashsage.log` | The last 200 requests (item type, estimate, time taken), without your key or the item's text. |
| `rule-breaks.log` | Only if a card ever breaks one of the app's own [safety rules](#safety-rules): that item's text, what the card said and the prices. About the last 2,000 lines. It's never sent anywhere by itself. |
| `prices\` | Saved price lists from poe.ninja, one file per league and list, such as `Conquerors_of_Wraeclast.Currency.json`. |
| `PoE2SellCheck.exe.old`, `PoE2SellCheck.*.new` | Only during an update. Tidied away the next time the app starts. |

Outside that folder:

| Where | What | When |
|---|---|---|
| Your desktop | `PoE2 Sell Check.lnk`, a shortcut to the installed program (or `PoE2 Sell Check.url`, if Windows wouldn't make the shortcut) | Made once, on first install |
| Your Startup folder (`%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup`) | `PoE2 Sell Check.lnk` | Only while Start with Windows is ticked |
| `Documents\My Games\Path of Exile 2\BuildPlanner` | Nothing is written. The file picker opens here when you import a build. | Only when you click to import |

The gear file itself is never sent anywhere. Find an upgrade puts numbers worked out from it into the trade link it opens in your browser.

## Privacy

**What leaves your PC**

| Where | What is sent | When |
|---|---|---|
| `poe.ninja` | The league name and which price list is wanted, or a request for the list of leagues | Price lists about once an hour while you play, and when Settings or Price lookup opens. The list of leagues (nothing about you is sent) at startup, about once a day while the app runs, and when Settings opens |
| `stashsage-serve.fly.dev` (StashSage) | Your StashSage key, your league, and the text of the rare item you checked | Only if you added a key: once at startup and after saving Settings, to test it (no item), then for each rare you check |
| `www.pathofexile.com` | When you click to load listings: a search for items like it (its DPS or its strongest stats), then the cheapest ten found. Also a trade search opened in your own browser. An upgrade search has numbers worked out from your saved gear and typed resistances, or the name of a unique your build uses | The search for listings only when you click to load them, without signing in. The browser only when you press a second time, click a listing or click a search button |
| `rheinze08.github.io` | Nothing but the page visit, in your own browser | Only when you click "How to get a free key" |

Those are the only addresses the app can reach. Like any website, they can also see your IP address and the app's name and version. Your seller's note is removed before an item is sent. Nothing else from your clipboard is ever sent. StashSage and poe.ninja are run by other people, with their own policies.

**Your clipboard.** The game can only hand over an item through the clipboard. The app keeps what was there in memory for a moment, then puts it back.

- It isn't looked at until you press your check button in the game, and it's never saved to disk.
- If a password manager marked it as private, those marks are put back too, so Windows still keeps it out of clipboard history and cloud sync. If the marks can't be restored, the content isn't either.
- If you copy something new in the meantime, that wins.
- Text, formatting, pictures and copied files are kept, up to 100 MB for a picture and 128 MB in total. Bigger or unusual content is lost when the game copies the item.
- Item text goes through your clipboard, so it can show up in Windows clipboard history if you have that on.

**Your StashSage key** is encrypted by Windows for your account before it's saved. It only ever goes to StashSage.

**What's stored** is listed under [Where everything is kept](#where-everything-is-kept). Recent checks > Clear all empties the history and deletes both logs.

## What it doesn't do

- It doesn't read the game's memory or change its files. Each press sends one Ctrl+C, the game's own "copy item", and reads the clipboard. That is the only input it ever sends.
- It doesn't list, buy, sell or message anyone, and it never signs in to the trade site.
- It doesn't ask the trade site for anything until you click to load listings or press Search. A check on its own asks the trade site nothing, so checking a whole stash tab doesn't run into its limit.
- It has no ads, analytics or tracking, and no account.
- It never downloads or runs code, and it doesn't need administrator rights.
- If it crashes, it starts itself again and says so. After three crashes in ten minutes it stops and asks you to report it.

## Troubleshooting

| What you see | What to try |
|---|---|
| Nothing happens when you press your button | The game has to be the window in front. Check the app isn't paused (menu by the clock) and that Settings is closed. If you start the game as administrator, Windows keeps ordinary programs from sending it keys, so start it normally. |
| "That key is taken" | Another program uses that key. Close it, or pick another key in Settings. |
| The card says **NO ITEM FOUND** | The mouse has to be over the item when you press. Pressing again on that card opens Price lookup. |
| A rare shows no price | Add a StashSage key under App settings. A "StashSage problem" message means the key or their service isn't working right now. The mods are still scored. |
| "Prices are still downloading" | The first price lists for a league take a few seconds. Try again. |
| "Your league has ended" | Pick the new league under Player settings. |
| "Trade site pause: try again in N min" | The trade site limits searches. Listings come back by themselves after the wait. |
| Windows blocks the download or the first start | The app isn't signed. Check the file as described under [Checking your download](#checking-your-download), then allow it. If your antivirus removed it, restore it there. |
| `VCRUNTIME140.dll` is missing | Install the runtime linked under [Requirements](#requirements). |
| "PoE2 Sell Check is already running" | It's by the clock, possibly behind the arrow that shows hidden icons. |
| "Couldn't install version ..." | The old version is still in use. Exit it from the menu by the clock, then open the new file again. |
| The app says it restarted itself, or closed after three tries | Please [open an issue](https://github.com/adamcaouette-code/poe2-sell-check/issues) with the code and version from the message. |
| A verdict looks wrong | Open an issue with the item's text (hover it in the game and press Ctrl+C, then paste), what the card said and your version, which is shown in About. |

## Questions

**Does it work with Path of Exile 1?** No. It only listens while a window named "Path of Exile 2" is in front.

**Does it work on Mac, Linux, Steam Deck or consoles?** No. It's a Windows program.

**Does it need the game in English?** Yes. It reads the item text the game copies, and only knows the English wording.

**Is it allowed?** The app copies an item with the game's own Ctrl+C and reads the text, once per press. It doesn't read memory, automate play, or act on your behalf. Loading listings asks the trade site's search directly, only when you click. This is a fan project, and Grinding Gear Games decides what is allowed, so read their terms and decide for yourself.

**Why does it say Check so often?** Because breaking an item can't be undone. When the sources disagree or a price is only a guess, the app would rather send you to the listings than guess for you.

**Are the prices what things sell for?** No. They're asking prices and estimates. Nobody publishes what actually sold.

**Does it cost anything?** No. The app is free, and so is a StashSage key.

## For developers

The app is written in [Blood](https://github.com/anomalyco/blood) with plain Win32 and GDI+, and has no runtime dependencies beyond Windows and the Visual C++ runtime. The original C# version is kept on the [`legacy-csharp`](https://github.com/adamcaouette-code/poe2-sell-check/tree/legacy-csharp) branch.

### Repository layout

| Path | What's there |
|---|---|
| `blood/` | Every source file of the app, one job per file, with `build.ps1`, the package files and the Windows manifest. See [blood/README.md](blood/README.md). |
| `data/` | Game data the app carries inside it: trade stats, weapon and armour bases, mod tiers, which mods roll where, and waystone mods. Built by the scripts in `tools/`. |
| `art/` | `relic.py` and `bake.py` make the bronze pieces, `gothic/` has the masters and scripts for the gothic art, `baked/` has the finished pictures at four display scales, and `icons/` has the raven icon. Everything in `baked/` goes inside the program. |
| `fonts/` | Barlow and Alegreya SC, which also go inside the program. |
| `tests/` | `items/` has 98 sample items, `prices/` has saved price lists, and `golden.tsv` has the expected answer for each item. `mock.py` is a stand-in StashSage server left from hand-testing the C# version. |
| `tools/` | Python scripts that rebuild `data/`, and `tools/ci/` with the PowerShell the build server runs. |
| `docs/` | The screenshots, and [market-findings.md](docs/market-findings.md), notes from checking the app against real listings. |
| `licenses/` | Licences for the bundled data and fonts. |
| `download/` | An older packaged build (2.0.6). Use the [releases page](https://github.com/adamcaouette-code/poe2-sell-check/releases) for the current one. |
| `.github/workflows/build.yml` | Builds, tests and packages every pull request and every push to `main`. |

### How the code fits together

| Files | Job |
|---|---|
| `main.blood`, `startup.blood` | Installs itself, makes sure only one copy runs, and runs the app as a child that's restarted if it crashes |
| `app.blood`, `flow.blood` | The main flow: button pressed, item read, card shown, clipboard given back |
| `keys.blood`, `mouse.blood`, `native.blood` | The check button, the level keys and wheel, and the calls into Windows |
| `item.blood`, `types.blood`, `tables.blood`, `text.blood`, `rx.blood` | Turns the game's text into an item, using the game data |
| `prices.blood`, `refresh.blood`, `money.blood` | Market prices from poe.ninja, and prices you can actually type into a shop |
| `brain.blood` | Works out what an item is and hands it to the right judge: `priced.blood`, `rares.blood` or `others.blood` |
| `rules.blood`, `facts.blood` | What buyers want on each kind of gear, adjusted to the item level, and what the card says about each mod |
| `sage.blood`, `ask.blood`, `secret.blood` | Asks StashSage about rares, settles it when its two estimates disagree, and keeps your key encrypted |
| `market.blood`, `query.blood` | The trade site's listings, the recommended price, and the searches behind them |
| `decide.blood`, `gate.blood`, `safety.blood` | Turns all of that into one action, and the safety rules every card has to pass |
| `traits.blood`, `builds.blood`, `gear.blood`, `compare.blood` | Comparing: reads mods as stats, imports builds, keeps your gear, and says Swap or Keep |
| `resist.blood`, `upgrade.blood`, `craft.blood`, `danger.blood` | Your resistance totals, Find an upgrade, the "For you" craft line, and waystone warnings |
| `classes.blood`, `leveling.blood`, `levelup.blood` | Leveling up: the classes, the steps and what they expect, and changing level in the game |
| `profiles.blood`, `namewin.blood` | Your characters, and the window that takes a character's name |
| `card.blood`, `window.blood` | The card: what's written on it, and how it behaves |
| `settings.blood`, `settings_keys.blood`, `settings_player.blood`, `settings_build.blood`, `settings_app.blood`, `settings_resist.blood`, `settings_way.blood` | Settings and its six tabs |
| `recent.blood`, `lookup.blood`, `ui.blood`, `gdi.blood`, `tray.blood` | The other windows, the drawing, and the icon by the clock |
| `clip.blood` | Holds the clipboard during a check and puts it back |
| `net.blood`, `links.blood` | The only places that use the network or open the browser, with the allowed addresses and limits |
| `files.blood`, `history.blood`, `config.blood` | Saved files, recent checks and settings |
| `pack.blood` | Not part of the app. Puts the data, fonts, art, manifest and version into the finished exe |

One press goes: `App.press` → `Item.parse` → `check` → `apply` (rares only) → `decide` → `CardWindow.show`.

Good places to start a review: `rares.blood` and `rules.blood` (scoring), `apply` in `sage.blood` (disagreeing estimates), `decide.blood` (the final action) and `gate.blood` (the safety rules).

### Building

You need 64-bit Windows with PowerShell, Git, [Blood](https://github.com/anomalyco/blood/releases) 0.0.27 and LLVM (`clang.exe` on your PATH). The script also looks in `%LOCALAPPDATA%\Programs\Blood\bin` and `%ProgramFiles%\LLVM\bin`. Blood may need the network the first time, to fetch its locked `regex` and `zip` packages.

```powershell
git clone https://github.com/adamcaouette-code/poe2-sell-check.git
cd poe2-sell-check
.\blood\build.ps1 -TestOnly                  # checks and tests only
.\blood\build.ps1                            # the same, then builds PoE2SellCheck.exe
.\blood\build.ps1 -OutputDirectory .\out     # and copies the exe there
```

Each run works in a new `%TEMP%\PoE2SellCheck-build-<id>` folder and prints where it put `PoE2SellCheck.exe`.

**The script never starts the app, and neither should you by accident.** Opening a built exe installs it over your own copy and asks a running one to quit.

The scripts in `tools/` are only for rebuilding the game data. They need copies of Exiled Exchange 2 and Path of Building, with their folders in `EE2_DIR` and `POB_DIR`. Run them inside `data/`, because they write their files where you are.

### Tests

`.\blood\build.ps1 -TestOnly` runs three things, and needs no game and no key:

1. `blood check`, the compiler's own check of every file.
2. `blood test`, the tests written beside the code in each file (over 200 of them), including the safety rules.
3. The golden check: every item in `tests/items` is judged with the saved prices in `tests/prices`, and each answer has to match its row in `tests/golden.tsv`. It catches accidental changes, but doesn't show that a price is right.

On GitHub, every pull request and push to `main` also installs the built app on a clean Windows machine and checks a fresh install, an upgrade from the C# version, recovery from a crash, a normal quit and a rollback.

### Releases

The version is `VERSION` in `blood/net.blood`. Pushing a tag `vX.Y.Z` that matches it builds and tests the app, packages `PoE2SellCheck.zip` with `SHA256SUMS.txt`, records where it was built, and makes a **draft** release. Nothing is public until the draft is published by hand.

## Contributing

Bug reports, ideas and pull requests are welcome. This is one person's spare-time project, so replies can take a while.

**Reporting a wrong verdict or a bug.** [Open an issue](https://github.com/adamcaouette-code/poe2-sell-check/issues) with:

- the version, shown in About,
- the item's text (hover it in the game, press Ctrl+C and paste it),
- what the card said and what you expected,
- `rule-breaks.log` from the app's folder, if the problem was a card changing to Check.

Never post your StashSage key or your `settings.txt`.

**Sending a change.**

- Run `.\blood\build.ps1 -TestOnly` first. Everything has to pass.
- If `tests/golden.tsv` changes, say why in the pull request. A change that isn't about pricing shouldn't move it.
- Add a sample item to `tests/items` for a pricing bug you fix, so it stays fixed.
- Keep to the project's limits: one Ctrl+C per press is the only input sent to the game, every request goes through `net.blood` to the addresses already listed there, links open only through `links.blood`, and there are no new dependencies and no tracking.
- A new Windows function has to be added to `ffi.symbols` in `blood/package.blood`. A new file carried inside the exe has to be added to `PACKED` in `blood/gdi.blood`.
- Say what you tested in the game, and add a screenshot for anything that changes how the app looks.

## Security

To report a security problem, see [SECURITY.md](SECURITY.md). Please don't describe it in a public issue. Only the latest release gets security fixes.

## What's planned

None of this is promised, and the order may change.

- Animations for the card and windows. The setting is already there, but nothing moves yet.
- A reworked Settings window.
- A speed pass on the time between your press and the card.

## Credits

- Prices: [poe.ninja](https://poe.ninja) and [StashSage](https://rheinze08.github.io/StashSage/)
- Trade stat list: [Exiled Exchange 2](https://github.com/Kvan7/Exiled-Exchange-2) (MIT)
- Mod and base data: [Path of Building PoE2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2) (MIT)
- Fonts: Barlow and Alegreya SC (SIL Open Font License)
- Language and compiler: [Blood](https://github.com/anomalyco/blood) (MIT)

Built with Claude.

## License

The code is under the [MIT License](LICENSE). Licenses for the bundled data and fonts are in `licenses/`.

This is a fan project. It isn't affiliated with or endorsed by Grinding Gear Games.
