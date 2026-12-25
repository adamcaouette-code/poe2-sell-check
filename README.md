# PoE2 Sell Check

A small Windows app for **Path of Exile 2**. Hover an item, press one button, and a card tells you what to do with it: sell it, salvage it, disenchant it, vendor it, or check the listings first.

![Example cards: Sell, Salvage and Worth](docs/cards.png)

I kept selling good items too cheap because the in-game price check was hard to trust. I wanted something that takes one click and gives one clear answer.

Keep the mouse over the card to see why:

![The card with its details open](docs/details.png)

*Screenshots use test prices.*

## Using it

1. [Download PoE2SellCheck.zip](https://github.com/adamcaouette-code/poe2-sell-check/raw/main/download/PoE2SellCheck.zip) (version 2.0.0), unzip it and run it. Windows may warn you, because the app isn't signed.
2. In the game, hover an item and press your check button (the mouse's back button, unless you change it).
3. Press it a second time to open matching listings on the trade site.

Rares need a free [StashSage](https://rheinze08.github.io/StashSage/#api-access) key, added in Settings. Without one, the app still scores the mods, but it can't show a price for rares.

## What it does

- Prices uniques, currency and other market items with poe.ninja, and rares with StashSage.
- Judges mods, DPS and defences against what's possible **at that item level**.
- Compares selling with the salvage or disenchant value, and skips sales below a minimum you choose.
- Converts currency to divine, chaos and exalted.
- Says "Check" when the estimates disagree, rather than guessing. It never suggests scrapping an item if either estimate is high.

## What it doesn't do

- It doesn't read the game's memory or change its files. Each press sends one Ctrl+C, the game's own "copy item", and reads the clipboard. Your clipboard is put back afterwards.
- It doesn't list, buy or sell anything.
- It doesn't call the trade site's private API. It only opens trade links in your browser.
- An item's text goes to StashSage only if you add a key. The key is stored encrypted on your PC.

## How the code fits together

| File | Job |
|---|---|
| `Core.cs` | Reads the item text (`Item`), holds market prices (`PriceBook`), scores items and picks the action (`Brain`) |
| `Sage.cs` | Asks StashSage about rares and decides what to do when its two estimates disagree |
| `App.cs` | Button, clipboard, card, Settings, tray icon and updating |
| `History.cs` | The Recent checks window |
| `Art.cs`, `Type.cs` | Drawing, bronze frame and fonts |
| `stats.txt`, `coins.txt`, `bases.txt`, `weapons.txt`, `gear.txt` | Game data built by the scripts in `tools/` |
| `tests/` | Sample items, a stand-in game window and a stand-in StashSage server |

One press goes: `Ctrl+C` → `Item.Parse` → `Brain.Check` → `Sage.Apply` (rares only) → `Brain.Decide` → card.

Good places to start a review: `Brain.Rare` and `Brain.Fit` (scoring), `Sage.Apply` (disagreeing estimates) and `Brain.Decide` (the final action).

## Building

It's C# WinForms with no packages. On Linux with Mono:

```
./build.sh
```

This makes `PoE2SellCheck.exe`, which targets .NET Framework 4.7.2. The scripts in `tools/` are only for rebuilding the game data. They expect local copies of the Exiled Exchange 2 and Path of Building data, and their paths need editing.

## Credits

- Prices: [poe.ninja](https://poe.ninja) and [StashSage](https://rheinze08.github.io/StashSage/)
- Trade stat list: [Exiled Exchange 2](https://github.com/Kvan7/Exiled-Exchange-2) (MIT)
- Mod and base data: [Path of Building PoE2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2) (MIT)
- Fonts: Barlow and Alegreya SC (SIL Open Font License)

The code is under the [MIT License](LICENSE). Licenses for the bundled data and fonts are in `licenses/`. Built with Claude.

This is a fan project. It isn't affiliated with or endorsed by Grinding Gear Games.
