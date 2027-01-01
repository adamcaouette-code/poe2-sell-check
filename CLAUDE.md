# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

PoE2 Sell Check: a Windows-only tray app for Path of Exile 2. A mouse-button press sends Ctrl+C to the game, reads the item text from the clipboard, and shows a card saying Sell / Craft / Salvage / Disenchant / Vendor / Check. It is written in [Blood](https://github.com/anomalyco/blood) 0.0.27 (one package, `blood/`, namespace `sellcheck`) and calls Win32 directly through `extern service` blocks. The original C# app lives on the `legacy-csharp` branch; doc comments such as "Net.cs" or "`Program.LoadIds` in the C#" point at the file each Blood file was ported from.

## Commands

Everything builds and tests on **64-bit Windows only** (PowerShell, Blood 0.0.27, LLVM `clang.exe` on PATH). Blood also publishes a Linux build (`blood-0.0.27-linux-x86_64.tar.gz` on its releases page). With it, `blood check` type-checks the whole package on Linux, and `blood test` runs every test that doesn't touch Windows (`blood test -k "part of a name"` for one); tests that need GDI+ or other Win32 calls fail to link there and only run in CI (`.github/workflows/build.yml`, on every PR and push to `main`). The golden comparison and the exe build are Windows-only, so say which of these a change was verified with.

```powershell
.\blood\build.ps1 -TestOnly   # blood check + blood test + golden comparison
.\blood\build.ps1             # the same, then the release exe (prints its path)
```

- Run one build or test invocation at a time, from the repository root.
- The script copies `blood/*.blood` into a fresh `%TEMP%\PoE2SellCheck-build-<id>` folder and works there with `--frozen`, so it never touches the checkout.
- **Never start the built `PoE2SellCheck.exe`** to test something. Opening it installs itself over the user's copy in `%LOCALAPPDATA%\PoE2SellCheck` and tells a running instance to quit. `tools/ci/install-test.ps1` exercises the real installer and refuses to run outside a GitHub-hosted runner.
- While editing inside `blood/`: `blood check` and `blood test` (see `blood/AGENTS.md`). `blood guide`, `blood guide std` and `blood guide list` are the language and stdlib reference. Use them instead of guessing Blood syntax.
- `blood pkg fetch` gets the two locked dependencies (`regex`, `zip`); CI fails if `package.lock` changes.

### Tests

- Unit tests are `test "…" { … }` blocks at the bottom of the file they cover; names are full sentences stating the behaviour.
- Golden test: `golden()` in `main.blood` parses every file in `tests/items/`, prices it with the fixed lists in `tests/prices/` (league "Test League") and prints one row per item. `build.ps1` compares those rows, in sorted file-name order, with `tests/golden.tsv` (URL-decoded, exact match, row count must match). Rares are run twice with two fake StashSage estimates, joined by ` || `.
- Any change to scoring, wording, card lines or trade-search queries changes golden rows. Adding a file to `tests/items/` needs a matching row. Update `tests/golden.tsv` in the same commit, and only after confirming each changed row is intended. The golden file catches accidental changes; it does not show a price is right.
- `tests/items/*` and `tests/golden.tsv` are `-text` in `.gitattributes`: keep their bytes and line endings as they are.
- `tests/mock.py` is a hand-run stand-in for StashSage, not part of any automated test.

## Architecture

All 50 app files share the namespace `sellcheck`, so there are no imports; a file is just a grouping. `pack.blood` (`sellcheck.pack`) is a separate build-time tool. The README's "How the code fits together" table maps every file to its job; the points below are what that table doesn't say.

**One press:** `App.press` (`app.blood`) → `Item.parse` (`item.blood`) → `check` (`brain.blood`, which dispatches to `priced.blood`, `rares.blood` or `others.blood`) → `apply` (`sage.blood`, rares only, merges the StashSage estimate) → `decide` (`decide.blood`, the single final action) → `CardWindow.show`. `flow.blood` holds this logic free of window code (`judge_item`), and the golden runner calls the same `check` / `apply` / `decide`. The result travels as one mutable `Answer` (`types.blood`).

**Process model (`main.blood`):** run from anywhere, the exe installs itself into `%LOCALAPPDATA%\PoE2SellCheck`, takes a named mutex so one copy runs, then supervises a child of itself started with `--run`, restarting it on a crash (exit 101 or a Windows fault code) up to three times in ten minutes. `--golden <project folder>` is the fixture output mode; `build.ps1` reaches it through a generated bridge file rather than through `main`.

**Effects:** functions declare `needs { … }` (services) and `fails { … }`. Each Win32 area is an `extern service` (`WinNative`, `WinUi`, `Gdi`, `WinClip`, `WinHttp`, `Dpapi`, …) provided once in `main`. Every foreign symbol must also be listed in `ffi.symbols` in `blood/package.blood`, and its library in `windows.libs`.

**Regex registry (`rx.blood`, `tables.blood`):** patterns are compiled once at startup and looked up by their own text. Every pattern a file uses must be returned by that file's `*_patterns()`, and that function must be added to `all_patterns()` in `tables.blood`. An unlisted pattern traps at run time, not at compile time.

**Animation:** the only two moving things are the card's loading wheel (`draw_wheel` and `CardLook.turn` in `card.blood`, which redraws just the wheels onto the already-painted sheet) and the "Level Up" flourish (`levelup.blood`, a software renderer whose frame is a pure function of elapsed time, shown in its own click-through window). Both are driven by `WM_TIMER` read in the app's loop, allocate nothing per frame, and stop their work when nothing is showing. Keep it that way. The flourish's pure part compiles and runs on Linux, so its frames can be rendered and inspected without Windows.

**Game data:** `data/*.txt` are tab-separated tables generated by `tools/mk*.py` from local copies of Exiled Exchange 2 and Path of Building (`EE2_DIR`, `POB_DIR`; run inside `data/`). Don't hand-edit them beyond what a script would produce. In the shipped app they, the fonts and `art/baked/*.png` are resources embedded in the exe by `pack.blood` and read with `packed_text`; tests read `data/` from disk via `Tables.read`. `build.ps1` also rejects a `data/waystone.txt` row whose wordings include the opposite of its label (increased/reduced, more/less).

**Network and browser are fenced:** `net.blood` is the only file that makes requests and can name only three hosts (poe.ninja, StashSage, pathofexile.com), each with size and time limits; `links.blood` is the only place that opens the browser, limited to the trade site and the StashSage help page. Keep new I/O inside those two files. The trade site is only searched when the user clicks for listings, because of its rate limit.

**Release:** `VERSION` is the `pub const` in `blood/net.blood` (the `version` in `package.blood` is not the app version). `tools/ci/package.ps1` reads it with a regex, requires a tag `vX.Y.Z` to match it, and fails the build if the exe contains the test markers `SELLCHECK_TEST_API`, `127.0.0.1` or `--audit`. A tag builds a draft release with a checksum and provenance attestation; publishing is manual.

## Conventions

- Text the user sees (card, windows, message boxes) and the README are plain, short, non-technical English: "Couldn't read this file. Unzip it first, then open it again." Doc comments and commit messages follow the same voice and say what the user gets.
- When behaviour changes what is sent, stored or shown, update the matching README section (What it does, Privacy tables, What's stored) in the same change. The README is the user manual and its privacy table is treated as a promise; `SECURITY.md` lists what counts as a security bug (clipboard handling, the StashSage key, any new address or file being opened).
- Files the app writes for a user (`settings.txt`, `history.tsv`, `gear.txt`, `builds.txt`, `*.log`, `prices/`) are git-ignored on purpose; fixtures must use made-up items and "Test League" prices.
- GitHub Actions are pinned to full commit SHAs with the version in a comment.
