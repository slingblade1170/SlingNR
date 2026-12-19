# Changelog

## SlingNR 2.1.0 beta · Universal Library

Download **SlingNR-2.1.0-Universal-Library-Windows.zip**, extract it outside your game folder and run **Start.cmd**. The Windows x64 package includes the .NET runtime and Emergency Restore.

**Upgrading from 2.0.1 or the Xbox test build?** Close the game and SlingNR. Copy your own **SlingData** folder beside the new executable before first launch to keep your settings and restore history. Keep the old copy as a backup.

### What's new

- Filter by store, search by executable and add custom locations through **Store folders**.
- Epic Games now uses launcher records and can start games through Epic while targeting a separate rendering executable.
- GOG supports Galaxy and direct offline launches. Games with special arguments may need their original shortcut.
- Xbox PC adds folder-based detection, an Oblivion Remastered profile and checks for other games with clear PC metadata. Leave Windows permissions unchanged.
- Ubisoft Connect and EA installations can appear in the library. Start those games in their own clients after applying changes.
- Improved detection of incomplete downloads, DLC, duplicate entries and nested anti-cheat files.

### Testing and known issues

All 120 automated checks passed on the Windows build. Emergency Restore passed its startup check. Epic and GOG install and restore checks used simulated folders. Live gameplay on those stores remains unverified.

**Red Dead Redemption 2** can be misidentified as DX9. Check the game API before applying anything. A tester using DX12 and Native DLSS exited before SlingNR could verify neural processing. Compatibility remains unconfirmed.

Use only in offline games that allow mods. Avoid anti-cheat and competitive games. Check **View evidence** during gameplay for rising evaluation counts. For problems, include the game name, store and **Create support ZIP** output in your report. Keep SlingData private.

## 2.0.1

[Restore improvements and previous downloads](https://github.com/slingblade1170/SlingNR/releases/tag/v2.0.1)
