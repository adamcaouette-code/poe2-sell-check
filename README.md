# PoE2 Sell Check

A small Windows app for **Path of Exile 2**. Hover an item, press one button, and a card tells you what to do with it: sell it, craft on it, salvage it, disenchant it, vendor it, or check the listings first.

![Example cards: Sell, Salvage and Worth](docs/cards.png)

I kept selling good items too cheap because the in-game price check was hard to trust. I wanted something that takes one click and gives one clear answer.

Keep the mouse over the card to see why:

![The card with its details open](docs/details.png)

*Screenshots use test prices.*

## Using it

1. Download `PoE2SellCheck.zip` from the [latest release](https://github.com/adamcaouette-code/poe2-sell-check/releases/latest), unzip it and run it. Windows may warn you, because the app isn't signed. [How to check your download](#checking-your-download).
2. In the game, hover an item and press your check button (the mouse's back button, unless you change it).
3. Press it a second time to open matching listings on the trade site. To see them in the card instead, rest the mouse on the card and click the **Similar Items Listed** section. A check on its own asks the trade site nothing, so checking many items doesn't run into its limit.

The app needs the Microsoft Visual C++ 2015-2022 x64 runtime. Most PCs have it; if Windows says `VCRUNTIME140.dll` is missing, install it from [Microsoft](https://aka.ms/vs/17/release/vc_redist.x64.exe).

Rares need a free [StashSage](https://rheinze08.github.io/StashSage/#api-access) key, added in Settings. Without one, the app still scores the mods, but it can't show a price for rares.

## What it does

- Prices uniques, currency and other market items with poe.ninja, and rares with StashSage.
- Judges mods, DPS and defences against what's possible **at that item level**.
- Shows a weapon's **Physical, Elemental and Total DPS** (and Chaos, if it has any) under its name, from the damage as the item shows it now. The advice and listing searches count physical damage at 20% quality, so their total can be higher.
- Says **Craft** instead of scrapping when there's room for more on a strong item. A hammer on the card, with the advice beside it, marks any item worth crafting on.
- Compares selling with the salvage or disenchant value, and skips sales below a minimum you choose.
- Converts currency to divine, chaos and exalted.
- Says "Check" rather than guessing when the estimates are far apart, only one of them reaches your minimum price, the price is an average, a mod is hidden, or there's no price.
- With a build and saved gear, adds a line such as "For you: an average life roll would beat your ring" when one open prefix or suffix could make an item better than yours. See [Crafting for yourself](#crafting-for-yourself).
- Warns "Don't run this" on a waystone with a mod you ticked as too dangerous. See [Dangerous waystones](#dangerous-waystones).
- Spots gear that's strong for its level. StashSage doesn't look at level, so those say "Check", and the listings only show gear for about the same level or lower.
- Gives the reason in a few words, like "T1 life, but no movement speed". Some rares are never given a price, even when sellers ask a lot for similar ones: a weapon under the DPS end-game buyers look for, armour with very low defences, boots without good movement speed, a wand or staff with none of the caster stats, and items with only low rolls. The card says why and what to break them down for, or says Check if one mod might still sell it.
- Prices for rares are estimates from what sellers ask, not from what sold. StashSage is weak at some types, like shields, traps and most tablets, and those are marked as a rough guess.

## Comparing gear

Hold Ctrl and press your button on an item.

- The first piece for each slot is saved as the one you're wearing. After that, items are compared with it, and the card says **Swap** or **Keep**, the change in weapon DPS, and what you'd gain and lose. A two-handed weapon takes your off hand off, and a shield, focus or quiver takes a two-handed weapon off (a bow keeps its quiver); the card says so. Click "I'm wearing this now" after swapping, or keep Ctrl and your button held for 2 seconds on the new item: it is saved over the piece it was compared with (for rings and one-hand weapons, the one the card picked), and the card offers **Undo**. A short "Level Up" flourish plays at the mouse when you do. It lasts about a second and a half, clicks go through it, and it's skipped if you've turned off animation effects in Windows.
- In Settings you can import a guide's `.build` file, or a zip of them. The app takes the **stats** it asks for in each slot, not its exact items. A stat that more slots ask for counts for more. You can also lean the advice towards damage or towards staying alive.
- With your resistance totals typed in, a swap is judged by where it leaves you. See [Your resistances](#your-resistances). Without them, a clear upgrade still says Keep if it would lose 20 or more points of one resistance, because the app can't see your totals.
- DPS is the weapon's own, without runes and at 20% quality, not your character's. Damage types your build's weapons don't use barely count. Passives, gems and the special effects of uniques aren't scored.
- "My gear" in the menu by the clock lists what's saved.

**Flasks, charms and jewels** are compared too, but the app doesn't guess how much one stat is worth against another. It says **Swap** or **Keep** only when one is at least as good in every way; otherwise it says **Check** and lists what you'd gain and lose. It also says Check for a different unique, or a "reduced" or "taken" mod it can't call good or bad.

- Life flasks are compared with your life flask, mana flasks with your mana flask.
- A charm is compared with your charm of the same kind (a Silver Charm with a Silver Charm). A new kind is saved in an empty place. The app can't see how many charm slots your belt gives.
- Jewels go in many sockets, so save the weakest one you use. New jewels are compared with that one.

### Your resistances

In Settings, type your fire, cold, lightning and chaos totals from the character sheet, **before the cap**, and your caps (75 unless something raises or lowers them). Type all four totals, or leave all four empty.

- The app keeps the part that doesn't come from your saved gear (total minus gear, runes included), so after a swap the new total is that part plus your new gear. Save the gear you're wearing first or afterwards: saving a piece into an empty slot doesn't change your totals, replacing one does, and Undo puts them back.
- Compare then says nothing about resistance you can spare, and says what you'd end up with when a swap drops one under its cap, such as "Fire res drops to 61%". It says Keep when the drop is 10 or more (20 for chaos). Resistance over the cap doesn't count as a gain.
- Settings shows when you typed them. Type them again if your passives change, since the app can't see those.

### Find an upgrade

Pick **Find an upgrade** in the menu by the clock. It needs a build and saved gear. It lists your saved slots, the weakest fit for your build first, with a short reason. Click a slot to see up to three stats it will search for, each a little above what you wear now; untick any to loosen the search. **Open search** opens one trade search in your browser, with your budget if you typed one. If your build uses a unique in that slot, there's a button to search for it by name. Flasks, charms and jewels aren't listed.

### Crafting for yourself

When an item you check has an open prefix or suffix, the app tries each kind of mod that can roll on that base at that item level, at a middling tier and the middle of its range, and scores the result the same way Compare does. If one would beat what you wear, the opened card says so. It isn't a promise, and it gives no odds. It says nothing for corrupted items, full ones, ones that already beat yours, or items copied without the advanced descriptions that show which places are taken.

### Dangerous waystones

In Settings, tick the waystone mods that kill your build. Nothing is ticked to begin with. A waystone with a ticked mod says **Don't run this** and names it, whatever its numbers are. An unidentified one says its mods can't be checked yet. No warning only means none of the mods you ticked was found: a mod newer than the app's list can't be ticked.

## Looking up a price

For things you don't have, such as a recipe's rewards or something in the in-game market: press your button with no item under the mouse, and press it again while the card says no item was found. Or pick **Price lookup** in the menu by the clock. Type part of a name, or a kind such as runes, gems, shields, bows or rings; separate several with commas to compare them. It lists currency, runes, uncut and lineage support gems, essences, uniques, tablets and the rest of what poe.ninja prices, but not rares.

## Settings

- **When your league ends**, poe.ninja still answers with its last prices. Once the league is gone from poe.ninja's list, every card says it has ended. Pick the new one in Settings; the app doesn't switch by itself.
- **Start with Windows** (off unless you tick it) puts a shortcut in your own Startup folder, and unticking removes it. No administrator rights are needed. Turning it off in Task Manager's Startup tab also works, though the box stays ticked.
- **Card text size**: Normal, Large or Larger. The whole card grows, and never taller than your screen.

## Keyboard

Tab moves around the Settings, Recent checks, Price lookup and Find an upgrade windows and Esc closes them. Space ticks the waystone mod picked in Settings. In Recent checks, Enter opens the listings and Delete removes the check.

## What it doesn't do

- It doesn't read the game's memory or change its files. Each press sends one Ctrl+C, the game's own "copy item", and reads the clipboard. Your clipboard is put back afterwards (see [Privacy](#privacy)).
- It doesn't list, buy or sell anything.
- It doesn't call the trade site's private API. It only opens trade links in your browser.
- It has no ads, analytics or tracking, and no account. It never downloads or runs code, and it doesn't need administrator rights.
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

- It isn't looked at until you press your check button in the game (or pick "Check the item I copied"), and it's never saved to disk.
- If a password manager marked it as private, those marks are put back too, so Windows still keeps it out of clipboard history and cloud sync. If the marks can't be restored, the content isn't either.
- If you copy something new in the meantime, that wins.
- Text, formatting, pictures and copied files are kept, up to 100 MB for a picture and 128 MB in total. Bigger or unusual content is lost when the game copies the item.
- Item text goes through your clipboard, so it can show up in Windows clipboard history if you have that on.

**What's stored**, all in `%LOCALAPPDATA%\PoE2SellCheck`:

- `settings.txt`: your button, league, minimum price, card text size, chosen build and what matters most to you, your upgrade budget, the waystone mods you ticked, and your StashSage key encrypted by Windows for your account
- `history.tsv`: items you checked (name, price, trade link), up to 500 and two weeks
- `gear.txt`: the text of the gear, flasks, charms and jewel you saved for comparing, and if you typed them, the part of your resistances that doesn't come from that gear, your caps and the date. The file itself is never sent anywhere; Find an upgrade puts numbers worked out from it into the trade link it opens in your browser
- `builds.txt`: the stats from builds you imported
- `stashsage.log`: the last 200 requests (item type, estimate, time taken), without your key or the item's text
- `prices`: saved price lists

Recent checks > Clear all empties the history and deletes the log. To remove everything, untick Start with Windows, exit the app and delete that folder and the desktop shortcut.

## How the code fits together

The app is written in [Blood](https://github.com/anomalyco/blood). Everything it's made of is in `blood/`, one job per file.

| Files | Job |
|---|---|
| `main.blood`, `app.blood`, `flow.blood` | Startup, and the main flow: button pressed, item read, card shown, clipboard given back |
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
| `levelup.blood` | The "Level Up" flourish at the mouse when you put on an upgrade |
| `settings.blood`, `recent.blood`, `ui.blood`, `gdi.blood`, `tray.blood` | The other windows, the bronze look and the icon by the clock |
| `clip.blood` | Holds the clipboard during a check and puts it back |
| `net.blood`, `links.blood` | The only places that use the network or open the browser, with the allowed addresses and limits |
| `files.blood`, `history.blood`, `config.blood`, `startup.blood` | Saved files, recent checks, settings, and safe updates |
| `native.blood`, `mouse.blood` | Calls into Windows, and the mouse button |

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
