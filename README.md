# PoE2 Sell Check

A small Windows app for **Path of Exile 2**. Hover an item, press one button, and a card tells you what to do with it: sell it, craft on it, salvage it, disenchant it, vendor it, or check the listings first.

![Example cards: Sell, Salvage and Worth](docs/cards.png)

I kept selling good items too cheap because the in-game price check was hard to trust. I wanted something that takes one click and gives one clear answer.

Keep the mouse over the card to see why:

![The card with its details open](docs/details.png)

*Screenshots use test prices.*

## Using it

1. Download `PoE2SellCheck.zip` from the [latest release](https://github.com/adamcaouette-code/poe2-sell-check/releases/latest), unzip it and run `Install.cmd` (or `PoE2SellCheck.exe` itself). Windows may warn you, because the app isn't signed. [How to check your download](#checking-your-download).
2. In the game, hover an item and press your check button (you choose it the first time the app starts).
3. Press it a second time to open matching listings on the trade site. To see them in the card instead, rest the mouse on the card and click the **Similar Items Listed** section. A check on its own asks the trade site nothing, so checking many items doesn't run into its limit.

The app needs the Microsoft Visual C++ 2015-2022 x64 runtime. Most PCs have it. If yours doesn't, `Install.cmd` asks first, then downloads it from Microsoft, checks Microsoft signed it and installs it (Windows asks for permission). Or install it yourself from [Microsoft](https://aka.ms/vs/17/release/vc_redist.x64.exe).

Rares need a free [StashSage](https://rheinze08.github.io/StashSage/#api-access) key, added in Settings on the App tab. Without one, the app still scores the mods, but it can't show a price for rares.

## What it does

- Prices uniques, currency and other market items with poe.ninja, and rares with StashSage.
- Judges mods, DPS and defences against what's possible **at that item level**.
- Shows a weapon's **Physical, Elemental and Total DPS** (and Chaos, if it has any) under its name, from the damage as the item shows it now. The advice and listing searches count physical damage at 20% quality, so their total can be higher.
- Says **Craft** instead of scrapping when there's room for more on a strong item. A hammer on the card, with the advice beside it, marks any item worth crafting on.
- Compares selling with the salvage or disenchant value, and skips sales below a minimum you choose.
- Converts currency to divine, chaos and exalted.
- Says "Check" rather than guessing when the estimates are far apart, only one of them reaches your minimum price, the price is an average, a mod is hidden, or there's no price.
- With a build and saved gear, adds a line such as "For you: an average life roll would beat your ring" when one open prefix or suffix could make an item better than yours. See [Crafting for yourself](#crafting-for-yourself).
- Warns "Don't run this" on a waystone with a mod from your Avoid list, and names a mod you prefer. See [Waystones](#waystones).
- Spots gear that's strong for its level. StashSage doesn't look at level, so those say "Check", and the listings only show gear for about the same level or lower.
- Gives the reason in a few words, like "T1 life, but no movement speed". Some rares are never given a price, even when sellers ask a lot for similar ones: a weapon under the DPS end-game buyers look for, armour with very low defences, boots without good movement speed, a wand or staff with none of the caster stats, and items with only low rolls. The card says why and what to break them down for, or says Check if one mod might still sell it.
- Prices for rares are estimates from what sellers ask, not from what sold. StashSage is weak at some types, like shields, traps and most tablets, and those are marked as a rough guess.

## Comparing gear

Hold Ctrl and press your button on an item.

- The first piece for each slot is saved as the one you're wearing. After that, items are compared with it, and the card says **Swap** or **Keep**, the change in weapon DPS, and what you'd gain and lose. A two-handed weapon takes your off hand off, and a shield, focus or quiver takes a two-handed weapon off (a bow keeps its quiver); the card says so. Click "I'm wearing this now" after swapping, or keep Ctrl and your button held for 2 seconds on the new item: it is saved over the piece it was compared with (for rings and one-hand weapons, the one the card picked), and the card offers **Undo**.
- In Settings, under **Build**, you can import a guide's `.build` file, or a zip of them. The app takes the **stats** it asks for in each slot, not its exact items. A stat that more slots ask for counts for more. An x removes a stat from what the app looks for, and **Put all back** restores them. You can also lean the advice towards damage or towards staying alive.
- With your resistance totals typed in, a swap is judged by where it leaves you. See [Your resistances](#your-resistances). Without them, a clear upgrade still says Keep if it would lose 20 or more points of one resistance, because the app can't see your totals.
- DPS is the weapon's own, without runes and at 20% quality, not your character's. Damage types your build's weapons don't use barely count. Passives, gems and the special effects of uniques aren't scored.
- "My gear" in the menu by the clock lists what's saved.
- **More than one character?** Each keeps its own gear, resistances, build and removed stats, what matters most to you, class, level, Leveling up and waystone mods. Pick the one you're playing from "Character" at the top of Settings or in the menu by the clock. **Rename**, **New** and **Delete character** are beside it; Delete also deletes that character's saved gear file. The app can't tell which one you're on, so the comparing card names it.

**Flasks, charms and jewels** are compared too, but the app doesn't guess how much one stat is worth against another. It says **Swap** or **Keep** only when one is at least as good in every way; otherwise it says **Check** and lists what you'd gain and lose. It also says Check for a different unique, or a "reduced" or "taken" mod it can't call good or bad.

- Life flasks are compared with your life flask, mana flasks with your mana flask.
- A charm is compared with your charm of the same kind (a Silver Charm with a Silver Charm). A new kind is saved in an empty place. The app can't see how many charm slots your belt gives.
- Jewels go in many sockets, so save the weakest one you use. New jewels are compared with that one.

### Your resistances

In Settings, under **Resistances**, type your fire, cold, lightning and chaos totals from the character sheet, **before the cap**, and your caps (75 unless something raises or lowers them). Type all four totals, or leave all four empty.

- The app keeps the part that doesn't come from your saved gear (total minus gear, runes included), so after a swap the new total is that part plus your new gear. Save the gear you're wearing first or afterwards: saving a piece into an empty slot doesn't change your totals, replacing one does, and Undo puts them back.
- Compare then says nothing about resistance you can spare, and says what you'd end up with when a swap drops one under its cap, such as "Fire res drops to 61%". It says Keep when the drop is 10 or more (20 for chaos). Resistance over the cap doesn't count as a gain.
- The same place lists what each act takes off fire, cold and lightning resistance.
- Settings shows when you typed them. Type them again if your passives change, since the app can't see those.

### Leveling up

In Settings, on the **Player** tab, tick **Leveling up** and choose your class and level. While it's on, items are judged for your level, class, build and the gear you've saved. What counts as good starts low and climbs in steps (milestones) until it's what your build's guide asks for. A piece you could wear now or soon isn't advised to be salvaged. With it off, everything works as before. The steps are in [`blood/leveling.blood`](blood/leveling.blood).

When you level up in the game, press Ctrl + scroll up; Ctrl + scroll down takes a level back. You can change both on the **Keys** tab. They work only while the game is in front and Leveling up is ticked, and other scrolling isn't touched.

### Find an upgrade

Pick **Find an upgrade** in the menu by the clock. It needs a build and saved gear. It lists your saved slots, the weakest fit for your build first, with a short reason. Click a slot to see up to three stats it will search for, each a little above what you wear now; untick any to loosen the search. While Leveling up is on, it asks for less and only for gear you can wear at your level. **Open search** opens one trade search in your browser, with your budget if you typed one. If your build uses a unique in that slot, there's a button to search for it by name. Flasks, charms and jewels aren't listed.

### Crafting for yourself

When an item you check has an open prefix or suffix, the app tries each kind of mod that can roll on that base at that item level, at a middling tier and the middle of its range, and scores the result the same way Compare does. If one would beat what you wear, the opened card says so. It isn't a promise, and it gives no odds. It says nothing for corrupted items, full ones, ones that already beat yours, or items copied without the advanced descriptions that show which places are taken.

### Waystones

In Settings, under **Waystones**, there are one list of mods, each ticked **Prefer** or **Avoid** (for the mods that kill your build). Nothing is ticked to begin with, and a mod can be only one of the two. A waystone with an avoided mod says **Don't run this** and names it, whatever its numbers are. A preferred mod on a waystone is named on the card. An unidentified waystone says its mods can't be checked yet. No warning only means none of the mods you avoid was found: a mod newer than the app's list can't be added.

## Looking up a price

For things you don't have, such as a recipe's rewards or something in the in-game market: press your button with no item under the mouse, and press it again while the card says no item was found. Or pick **Price lookup** in the menu by the clock. Type part of a name, or a kind such as runes, gems, shields, bows or rings; separate several with commas to compare them. It lists currency, runes, uncut and lineage support gems, essences, uniques, tablets and the rest of what poe.ninja prices, but not rares. The **Skill gems** tab takes a skill's name and level, and lists the cheapest gems for sale on the trade site with their sockets, quality and corruption. The site is asked only when you press Search.

## Settings

The character row is at the top. **Cancel** and **Save** are at the bottom right, and the line beside them says when something isn't saved. Closing with unsaved changes asks first. The rest is in six tabs, the character's own first and the shared ones after:

- **Player:** class, level, Leveling up and saved gear.
- **Build:** your build, the stats it looks for and what matters most to you.
- **Resistances:** your totals and caps, and what each act takes off.
- **Waystones:** the mods you prefer and avoid.
- **Keys:** the keys the app listens to.
- **App:** your league, the lowest price worth selling, seller accounts to leave out of listings, your StashSage key, card text size, Start with Windows and Animations.

- **When your league ends**, poe.ninja still answers with its last prices. Once the league is gone from poe.ninja's list, every card says it has ended. Pick the new one in Settings; the app doesn't switch by itself.
- **Start with Windows** (off unless you tick it) puts a shortcut in your own Startup folder, and unticking removes it. No administrator rights are needed. Turning it off in Task Manager's Startup tab also works, though the box stays ticked.
- **Card text size**: Normal, Large or Larger. The whole card grows, and never taller than your screen.

## Keyboard

Tab moves around the Settings, Recent checks, Price lookup and Find an upgrade windows and Esc closes them. In the lists in Settings, Space ticks the picked waystone mod or removes the picked stat. In Recent checks, Enter opens the listings and Delete removes the check.

## What it doesn't do

- It doesn't read the game's memory or change its files. Each press sends one Ctrl+C, the game's own "copy item", and reads the clipboard. Your clipboard is put back afterwards (see [Privacy](#privacy)).
- It doesn't list, buy or sell anything.
- It doesn't call the trade site's private API. It only opens trade links in your browser.
- It has no ads, analytics or tracking, and no account. It never downloads or runs code, and it doesn't need administrator rights. (`Install.cmd` is separate from the app: it downloads Microsoft's runtime only if your PC lacks it, and only after you say yes.)
- If it crashes, it starts itself again and says so.

## Recommended price

When you check a rare that could sell, the card shows up to four of the cheapest comparable listings, dearest first, with a weapon's DPS or an armour piece's largest defence. The recommended price is the third cheapest seller's among items at least as good, so one or two mistakes or bait prices don't set it. A weapon is matched on its DPS and +skill levels; other gear on its strongest stats.

These are asking prices: the trade site doesn't say what sold. The site also limits how often anyone may search, so after many searches in a few minutes the listings pause for a while. That is why they load only when you click for them.

## Privacy

**What leaves your PC**

| Where | What is sent | When |
|---|---|---|
| `poe.ninja` | The league name and which price list is wanted, or a request for the list of leagues | Price lists about once an hour while you play, and when Settings or Price lookup opens. The list of leagues (nothing about you is sent) at startup, about once a day while the app runs, and when Settings opens |
| `stashsage-serve.fly.dev` (StashSage) | Your StashSage key, your league, and the text of the rare item you checked | Only if you added a key: once at startup and after saving Settings, to test it (no item), then for each rare you check |
| `www.pathofexile.com` | When you click to load listings: a search for items like it (its DPS or its strongest stats), then the cheapest ten found. Also a trade search opened in your own browser. An upgrade search has numbers worked out from your saved gear and typed resistances, or the name of a unique your build uses | The search for listings only when you click to load them, without signing in; the browser only when you press a second time, click a listing or click a search button |
| `rheinze08.github.io` | Nothing but the page visit, in your own browser | Only when you click "How to get a free key" |

Like any website, these can also see your IP address and the app's name and version. Your seller's note is removed before an item is sent. Nothing else from your clipboard is ever sent. StashSage and poe.ninja are run by other people, with their own policies.

**Your clipboard.** The game can only hand over an item through the clipboard. The app keeps what was there in memory for a moment, then puts it back.

- It isn't looked at until you press your check button in the game, and it's never saved to disk.
- If a password manager marked it as private, those marks are put back too, so Windows still keeps it out of clipboard history and cloud sync. If the marks can't be restored, the content isn't either.
- If you copy something new in the meantime, that wins.
- Text, formatting, pictures and copied files are kept, up to 100 MB for a picture and 128 MB in total. Bigger or unusual content is lost when the game copies the item.
- Item text goes through your clipboard, so it can show up in Windows clipboard history if you have that on.

**What's stored**, all in `%LOCALAPPDATA%\PoE2SellCheck`:

- `settings.txt`: your button, level keys, league, minimum price, card text size, whether animations are on, chosen build, removed stats and what matters most to you, your class, level and whether Leveling up is on, your upgrade budget, the seller accounts to leave out of listings, your preferred and avoided waystone mods, and your StashSage key encrypted by Windows for your account
- `history.tsv`: items you checked (name, price, trade link), up to 500 and two weeks
- `gear.txt`: the text of the gear, flasks, charms and jewel you saved for comparing, and if you typed them, the part of your resistances that doesn't come from that gear, your caps and the date. The file itself is never sent anywhere; Find an upgrade puts numbers worked out from it into the trade link it opens in your browser
- `characters.txt` and `gear-1.txt`, `gear-2.txt` and so on: your characters' names and choices (build, removed stats, what matters most, waystone lists, class, level and Leveling up), and the saved gear of each one after the first
- `builds.txt`: the stats from builds you imported
- `stashsage.log`: the last 200 requests (item type, estimate, time taken), without your key or the item's text
- `rule-breaks.log`: only if a card ever breaks one of the app's own safety rules: that item's text, what the card said and the prices, so you can send it in a bug report. About the last 2,000 lines. It's never sent anywhere by itself
- `prices`: saved price lists

Recent checks > Clear all empties the history and deletes both logs. To remove the app, choose **PoE2 Sell Check** under Installed apps in Windows Settings and press Uninstall (the app lists itself there each time it starts), or run `Uninstall.cmd` from the download. It closes the app and removes that folder, the desktop shortcut and the Startup shortcut. It asks whether to keep your settings, characters, builds and saved gear for a reinstall, and says how big they are; history, logs and saved prices always go. By hand: untick Start with Windows, exit the app and delete that folder and the desktop shortcut.

## How the code fits together

The app is written in [Blood](https://github.com/anomalyco/blood). Everything it's made of is in `blood/`, one job per file.

| Files | Job |
|---|---|
| `main.blood`, `app.blood`, `flow.blood` | Startup, and the main flow: button pressed, item read, card shown, clipboard given back |
| `keys.blood`, `classes.blood`, `leveling.blood`, `levelup.blood` | Leveling up: the level keys, the classes, the steps and what they expect, and changing level in the game |
| `item.blood`, `types.blood`, `tables.blood` | Turns the game's text into an item, using the game data |
| `prices.blood`, `refresh.blood`, `money.blood` | Market prices from poe.ninja, and prices you can actually type into a shop |
| `brain.blood` | Works out what an item is and hands it to the right judge: `priced.blood`, `rares.blood` or `others.blood` |
| `rules.blood` | What buyers want on each kind of gear, adjusted to the item level |
| `sage.blood`, `ask.blood`, `secret.blood` | Asks StashSage about rares, settles it when its two estimates disagree, and keeps your key encrypted |
| `decide.blood` | Turns all of that into one action: Sell, Salvage, Disenchant, Vendor or Check |
| `traits.blood`, `builds.blood`, `gear.blood`, `compare.blood` | Comparing: reads mods as stats, imports builds, keeps your gear, and says Swap or Keep |
| `query.blood` | Builds the "See matching listings" searches |
| `resist.blood`, `upgrade.blood`, `craft.blood`, `danger.blood` | Your resistance totals, "Find an upgrade", the "For you" craft line, and waystone warnings |
| `card.blood`, `window.blood` | The card: what's written on it, and how it behaves |
| `motion.blood` | How things move: the curves and timings, with nothing that draws |
| `settings.blood`, `recent.blood`, `ui.blood`, `gdi.blood`, `tray.blood` | The other windows, the bronze look and the icon by the clock |
| `settings_keys.blood`, `settings_player.blood`, `settings_build.blood`, `settings_app.blood`, `settings_resist.blood`, `settings_way.blood` | The six tabs of Settings |
| `profiles.blood`, `namewin.blood` | Your characters, and the window that takes a character's name |
| `clip.blood` | Holds the clipboard during a check and puts it back |
| `net.blood`, `links.blood` | The only places that use the network or open the browser, with the allowed addresses and limits |
| `files.blood`, `history.blood`, `config.blood`, `startup.blood` | Saved files, recent checks, settings, and safe updates |
| `native.blood`, `mouse.blood` | Calls into Windows, the mouse button and the level wheel |

Outside `blood/`: `data/` is game data built by the scripts in `tools/`, `art/` and `fonts/` go inside the program, and `tests/` has sample items, saved prices and the expected answers.

One press goes: `App.press` → `Item.parse` → `check` → `apply` (rares only) → `decide` → `CardWindow.show`.

Good places to start a review: `rares.blood` and `rules.blood` (scoring), `apply` in `sage.blood` (disagreeing estimates) and `decide.blood` (the final action).

## Building

On 64-bit Windows with [Blood](https://github.com/anomalyco/blood/releases) 0.0.27 and LLVM:

```
.\blood\build.ps1
```

This runs the tests, then builds `PoE2SellCheck.exe` and prints where it put it. `.\blood\build.ps1 -TestOnly` only runs the tests. See [blood/README.md](blood/README.md). `tests/golden.tsv` holds saved answers for the sample items. It catches accidental changes, but doesn't show that a price is right. The scripts in `tools/` are only for rebuilding the game data. They need copies of Exiled Exchange 2 and Path of Building, with their folders in `EE2_DIR` and `POB_DIR`. Run them inside `data/`, because they write their files where you are.

The original C# version is kept on the [`legacy-csharp`](https://github.com/adamcaouette-code/poe2-sell-check/tree/legacy-csharp) branch.

## Checking your download

Releases are built by [GitHub Actions](.github/workflows/build.yml) from the code in this repository, tested on Windows, and published with a SHA-256 checksum. In PowerShell:

```
Get-FileHash PoE2SellCheck.zip -Algorithm SHA256
```

It should match the line in `SHA256SUMS.txt`. With the [GitHub CLI](https://cli.github.com) you can also check where it was built:

```
gh attestation verify PoE2SellCheck.zip --repo adamcaouette-code/poe2-sell-check
```

To report a security problem, see [SECURITY.md](SECURITY.md).

## Credits

- Prices: [poe.ninja](https://poe.ninja) and [StashSage](https://rheinze08.github.io/StashSage/)
- Trade stat list: [Exiled Exchange 2](https://github.com/Kvan7/Exiled-Exchange-2) (MIT)
- Mod and base data: [Path of Building PoE2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2) (MIT)
- Fonts: Barlow and Alegreya SC (SIL Open Font License)
- Language and compiler: [Blood](https://github.com/anomalyco/blood) (MIT)

The code is under the [MIT License](LICENSE). Licenses for the bundled data and fonts are in `licenses/`. Built with Claude.

This is a fan project. It isn't affiliated with or endorsed by Grinding Gear Games.
