# Security

## Supported versions

Only the latest release gets security fixes. Version 2.0.0 and older have known clipboard privacy and network problems, so please update.

## Reporting a problem

Please don't describe a security problem in a public issue.

1. Open the [Security tab](https://github.com/adamcaouette-code/poe2-sell-check/security) and choose **Report a vulnerability**.
2. If that button isn't there, open an issue that only says you have a security report and would like a private way to send it. Leave out the details.

Helpful things to include: the version (shown in About), your Windows version, what happens, and how to make it happen. **Never include your StashSage key, passwords or your real clipboard content.** Made-up examples are perfect.

This is one person's spare-time project, so there's no promised response time and no bounty.

## What counts

- Clipboard content being stored, sent, or losing its privacy marks
- The StashSage key leaving the PC other than to StashSage, or being written down unencrypted
- Another file or address being opened, downloaded or run
- A crafted item, build file, settings file, history file or server answer that crashes the app or makes it do something else

## Known limits

- The program isn't code-signed. Check the download's SHA-256 checksum instead.
- The key is encrypted for your Windows account. Other programs running under your account could still decrypt it, which is how Windows works.
- Some password managers clear the clipboard after a while only if nothing else has touched it. After an item check, a password they put there may stay until you copy something else.
