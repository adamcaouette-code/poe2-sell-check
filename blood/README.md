# PoE2 Sell Check for Windows

Use a Windows x64 checkout with PowerShell, Git, Blood 0.0.27 and LLVM
(`clang.exe` on PATH). The script also looks in
`%LOCALAPPDATA%\Programs\Blood\bin` and `%ProgramFiles%\LLVM\bin`.
Blood may need network access the first time it fetches the locked
`regex` and `zip` packages. Keep the repository's data, fonts, baked art
and test fixtures alongside this folder.

## Check pricing

From the repository root, run one build or regression check at a time.

```powershell
.\blood\build.ps1 -TestOnly
```

This runs `blood check`, `blood test` and a separate fixture runner in a
temporary copy of the package. The runner calls the golden function in
`main.blood` directly. It reads `tests/items` and `tests/prices` and compares
every UTF-8 row with `tests/golden.tsv` in order, including the trade links
after URL decoding. The script reports the row and item for a mismatch.
A missing or extra row also fails the build. No game session or API key
is needed.

## Build the Windows executable

```powershell
.\blood\build.ps1
```

The full build runs the same checks, compiles `sellcheck.main` in release
mode and builds `sellcheck.pack.main` as a local tool. The packer adds the
data, fonts, artwork, manifest and version information to a copy of the
release binary and sets the Windows GUI subsystem. The script checks the
version resource before naming the result **PoE2SellCheck.exe**.

The last line prints the full output path. Each run uses a new
`%TEMP%\PoE2SellCheck-build-<id>` folder, so a failed build leaves earlier
outputs intact. Keep only `PoE2SellCheck.exe` if you need the finished app.
The rest of that folder contains temporary build files.

**The script never starts the app.** Opening the app can replace the
installed copy and signal a running instance to quit. Use `-TestOnly` for
regression checks.
