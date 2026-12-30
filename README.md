# PoE2 Sell Check

> **Legacy C# version.** This branch keeps the original C# app. The current app is written in Blood and lives on [`main`](https://github.com/adamcaouette-code/poe2-sell-check).

A small Windows app for **Path of Exile 2**. Hover an item, press one button, and a card tells you what to do with it: sell it, salvage it, disenchant it, vendor it, or check the listings first.

![Example cards: Sell, Salvage and Worth](docs/cards.png)

I kept selling good items too cheap because the in-game price check was hard to trust. I wanted something that takes one click and gives one clear answer.

Keep the mouse over the card to see why:

![The card with its details open](docs/details.png)

*Screenshots use test prices.*

## Using it

1. Download `PoE2SellCheck.zip` from the [latest release](https://github.com/adamcaouette-code/poe2-sell-check/releases/latest), unzip it and run it. Windows may warn you, because the app isn't signed. [How to check your download](#checking-your-download).
2. In the game, hover an item and press your check button (the mouse's back button, unless you change it).
3. Press it a second time to open matching listings on the trade site.

Rares need a free [StashSage](https://rheinze08.github.io/StashSage/#api-access) key, added in Settings. Without one, the app still scores the mods, but it can't show a price for rares.

## What it does

- Prices uniques, currency and other market items with poe.ninja, and rares with StashSage.
- Judges mods, DPS and defences against what's possible **at that item level**.
- Compares selling with the salvage or disenchant value, and skips sales below a minimum you choose.
- Converts currency to divine, chaos and exalted.
- Says "Check" rather than guessing when the estimates are far apart, only one of them reaches your minimum price, the price is an average, a mod is hidden, or there's no price.
- Spots gear that's strong for its level. StashSage doesn't look at level, so those say "Check", and the listings only show gear for about the same level or lower.
- Gives the reason in a few words, like "T1 life, but no movement speed". Items with only low rolls aren't suggested for sale, even when sellers ask a lot for similar ones.
- Prices for rares are estimates from what sellers ask, not from what sold. StashSage is weak at some types, like shields, traps and most tablets, and those are marked as a rough guess.

## Comparing gear

Hold Ctrl and press your button on an item.

- The first piece for each slot is saved as the one you're wearing. After that, items are compared with it, and the card says **Swap** or **Keep**, the change in weapon DPS, and what you'd gain and lose. Click "I'm wearing this now" after swapping.
- In Settings you can import a guide's `.build` file, or a zip of them. The app takes the **stats** it asks for in each slot, not its exact items. A stat that more slots ask for counts for more. You can also lean the advice towards damage or towards staying alive.
- A clear upgrade still says Keep if it would lose 20 or more points of one resistance, because the app can't see your totals.
- DPS is the weapon's own, without runes and at 20% quality, not your character's. Damage types your build's weapons don't use barely count. Passives, gems and the special effects of uniques aren't scored.
- "My gear" in the menu by the clock lists what's saved.

**Flasks, charms and jewels** are compared too, but the app doesn't guess how much one stat is worth against another. It says **Swap** or **Keep** only when one is at least as good in every way; otherwise it says **Check** and lists what you'd gain and lose. It also says Check for a different unique, or a "reduced" or "taken" mod it can't call good or bad.

- Life flasks are compared with your life flask, mana flasks with your mana flask.
- A charm is compared with your charm of the same kind (a Silver Charm with a Silver Charm). A new kind is saved in an empty place. The app can't see how many charm slots your belt gives.
- Jewels go in many sockets, so save the weakest one you use. New jewels are compared with that one.

## Settings

- **Start with Windows** (off unless you tick it) puts a shortcut in your own Startup folder, and unticking removes it. No administrator rights are needed. Turning it off in Task Manager's Startup tab also works, though the box stays ticked.
- **Card text size**: Normal, Large or Larger. The whole card grows, and never taller than your screen.

## Keyboard

Tab moves around the Settings and Recent checks windows and Esc closes them. In Recent checks, Enter opens the listings and Delete removes the check.

## What it doesn't do

- It doesn't read the game's memory or change its files. Each press sends one Ctrl+C, the game's own "copy item", and reads the clipboard. Your clipboard is put back afterwards (see [Privacy](#privacy)).
- It doesn't list, buy or sell anything.
- It doesn't call the trade site's private API. It only opens trade links in your browser.
- It has no ads, analytics or tracking, and no account. It never downloads or runs code, and it doesn't need administrator rights.

## Privacy

**What leaves your PC**

| Where | What is sent | When |
|---|---|---|
| `poe.ninja` | The league name and which price list is wanted | About once an hour while you play, and when Settings opens |
| `stashsage-serve.fly.dev` (StashSage) | Your StashSage key, your league, and the text of the rare item you checked | Only if you added a key: once at startup and after saving Settings, to test it (no item), then for each rare you check |
| `www.pathofexile.com` | A trade search for the item, opened in your own browser | Only when you press a second time or click a listing |
| `rheinze08.github.io` | Nothing but the page visit, in your own browser | Only when you click "How to get a free key" |

Like any website, these can also see your IP address and the app's name and version. Your seller's note is removed before an item is sent. Nothing else from your clipboard is ever sent. StashSage and poe.ninja are run by other people, with their own policies.

**Your clipboard.** The game can only hand over an item through the clipboard. The app keeps what was there in memory for a moment, then puts it back.

- It isn't looked at until you press your check button in the game (or pick "Check the item I copied"), and it's never saved to disk.
- If a password manager marked it as private, those marks are put back too, so Windows still keeps it out of clipboard history and cloud sync. If the marks can't be restored, the content isn't either.
- If you copy something new in the meantime, that wins.
- Text, formatting, pictures and copied files are kept, up to 100 MB for a picture and 128 MB in total. Bigger or unusual content is lost when the game copies the item.
- Item text goes through your clipboard, so it can show up in Windows clipboard history if you have that on.

**What's stored**, all in `%LOCALAPPDATA%\PoE2SellCheck`:

- `settings.txt`: your button, league, minimum price, card text size, and your StashSage key encrypted by Windows for your account
- `history.tsv`: items you checked (name, price, trade link), up to 500 and two weeks
- `gear.txt`: the text of the gear, flasks, charms and jewel you saved for comparing. It's never sent anywhere
- `builds.txt`: the stats from builds you imported
- `stashsage.log`: the last 200 requests (item type, estimate, time taken), without your key or the item's text
- `prices`: saved price lists

Recent checks > Clear all empties the history and deletes the log. To remove everything, untick Start with Windows, exit the app and delete that folder and the desktop shortcut.

## How the code fits together

Everything the program is made of is in `src/`, one job per file.

| Files | Job |
|---|---|
| `Program.cs`, `App.cs` | Startup, and the main flow: button pressed, item read, card shown, clipboard given back |
| `Item.cs` | Turns the game's text into an item |
| `PriceBook.cs`, `Money.cs` | Market prices from poe.ninja, and prices you can actually type into a shop |
| `Brain.cs` | Works out what an item is and hands it to the right judge: `PricedItems.cs`, `RareItems.cs` or `OtherItems.cs` |
| `Rules.cs` | What buyers want on each kind of gear, adjusted to the item level |
| `Sage.cs` | Asks StashSage about rares, and settles it when its two estimates disagree |
| `Decide.cs` | Turns all of that into one action: Sell, Salvage, Disenchant, Vendor or Check |
| `Traits.cs`, `Builds.cs`, `Gear.cs`, `Compare.cs` | Comparing: reads mods as stats, imports builds, keeps your gear, and says Swap or Keep |
| `TradeLinks.cs` | Builds the "See matching listings" searches |
| `Card.cs`, `CardLayout.cs` | The card: how it behaves, and what's written on it |
| `SettingsWindow.cs`, `RecentWindow.cs`, `Controls.cs`, `Art.cs`, `Fonts.cs` | The other windows and the bronze look |
| `Clip.cs` | Holds the clipboard during a check and puts it back |
| `Net.cs`, `Links.cs` | The only places that use the network or open the browser, with the allowed addresses and limits |
| `Files.cs`, `History.cs`, `Config.cs`, `Install.cs` | Saved files, recent checks, settings, and safe updates |
| `Native.cs`, `MouseWatch.cs` | Calls into Windows, and the mouse button |

Outside `src/`: `data/` is game data built by the scripts in `tools/`, `art/` and `fonts/` go inside the program, and `tests/` has the tests, sample items and a stand-in game window.

One press goes: `App.Press` → `Item.Parse` → `Brain.Check` → `Sage.Apply` (rares only) → `Brain.Decide` → `Card.ShowResult`.

Good places to start a review: `RareItems.cs` and `Rules.cs` (scoring), `Sage.Apply` (disagreeing estimates) and `Decide.cs` (the final action). `.clang-format` has the code style: run `clang-format -i src/*.cs` after a change.

## Building

It's C# WinForms with no packages. On Linux with Mono:

```
./build.sh
```

This makes `PoE2SellCheck.exe`, which targets .NET Framework 4.7.2. `./build.sh tests` makes `tests/Regression.exe`; run it on Windows from the project folder. `tests/golden.tsv` holds saved answers for the sample items. It catches accidental changes, but doesn't show that a price is right. The scripts in `tools/` are only for rebuilding the game data. They need copies of Exiled Exchange 2 and Path of Building, with their folders in `EE2_DIR` and `POB_DIR`. Run them inside `data/`, because they write their files where you are.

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

The code is under the [MIT License](LICENSE). Licenses for the bundled data and fonts are in `licenses/`. Built with Claude.

This is a fan project. It isn't affiliated with or endorsed by Grinding Gear Games.
