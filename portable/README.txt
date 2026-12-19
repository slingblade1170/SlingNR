SLINGNR 2.1.0 BETA   /   REAPER EDITION
Slingblade1170   /   Windows x64   /   19 December 2026

UNIVERSAL GAME LIBRARY

Use this beta with offline games that permit mods. Avoid protected games,
competitive multiplayer and anti-cheat. SlingNR cannot detect every risk.
Store detection tells you where a game is installed. Only a live session
can show whether neural rendering works with your game, GPU and driver.

QUICK START

1. Close the game and any other copy of SlingNR. Extract the entire ZIP into
   a new writable folder outside the game. Upgrading? Copy your own previous
   SlingData folder beside SlingNR.exe before the first run. Keep the old copy
   as a backup. This is how SlingNR finds your restore points and settings.
2. Open Start.cmd. Choose a store under Game Library or leave All stores
   selected. Click Rescan after installing or moving a game.
3. Select the game and check its EXE. For missing games, see below. Choose
   Balanced for two passes or Quality for three where supported. Both target
   roughly 2560 x 1440 neural input on a 3840 x 2160 display.
4. Choose Install & Play or the store-specific Install button. Read the plan
   before approving it. Start the game in its client if SlingNR prompts you.
   When using Native DLSS, enable DLSS in the game. Keep the game in focus
   while shaders compile.
5. Leave SlingNR open on that game and play for a few minutes. Check View
   evidence for successful evaluation and rising processed frame counts.
   Installed only means files were found. Check for Verified working in the
   current session. Last session describes an earlier run.

FIND A MISSING GAME

Choose Store folders, pick your store, then Choose folder. These locations
are saved on this PC. Forget removes a location from the extra scan list.
It leaves games and backups alone. Clear the search if the list looks empty.

Epic Games
  Select the Epic library or an installed game folder containing .egstore.
  The scanner also reads the launcher's installation records. SlingNR can
  target a game inside Binaries\Win64 while asking Epic to start it normally.
  If the launcher or ID is unavailable, start the game from Epic yourself.

GOG
  Select GOG Games, Galaxy's Games folder or a game folder with a
  goggame-*.info file. Galaxy is preferred when available with a game ID.
  Use offline switches that game to direct launch when supported. Use Galaxy
  switches back. With no Galaxy installation, simple offline games can start
  directly. For special launch options use the original shortcut. For old
  installations with no records, use Add game and select the actual game EXE.

Xbox PC / Game Pass
  In the Xbox app choose Manage > Files > Browse. Select the XboxGames folder,
  game folder or Content. Leave permissions unchanged. Start the game through
  Xbox after applying. Oblivion Remastered retains its x64 DirectX 12 profile.
  Other titles need a clear PC entry in MicrosoftGame.config. If SlingNR
  cannot read the architecture, run the game normally, select it in SlingNR,
  then close the game before applying. Stop if SlingNR cannot confirm it.

Ubisoft Connect and EA app
  SlingNR checks local registry entries. If missing, choose one installed
  game's folder. Apply changes and start the game from its own client.

Steam and other games
  Steam libraries are scanned automatically. Add game lets you choose an
  EXE for a standalone title. Use Change EXE if the selected file is wrong.
  Check the rendering executable before approving any file changes.

This unsigned third-party beta includes its .NET runtime. Your first component
download needs internet. No store password or account sign-in is requested
by SlingNR. See Tests.txt for what has and has not been verified.

RESTORE PATCH 2.0.1

Each portable launcher folder has its own SlingData history. A launcher opened in
Downloads can see a different history from the one that installed a game.
Always use the same launcher folder for installing and restoring a game.

If the only binary difference is a recognized 64-bit ReShade 6.8.0 / 6.9.0
swap and the matching RenoDX and NR files were added by SlingNR, Restore
Original Game can offer Archive & restore. This requires matching file hashes
and no original dxgi.dll in the backup record. Cancel if you installed the
replacement for another purpose. The separate recovery tool asks you to type
ARCHIVE after choosing RESTORE. Unknown replacements remain protected.

For fresh tracked installations, new mod logs and Feeder configuration files
are archived on restore when they were absent before setup. Older journals
do not establish ownership of these files, so those logs may remain.

UPGRADING

Close the game and the old launcher. Extract into a new folder. Copy your own
previous SlingData folder alongside the new EXE before opening. Keep the old
folder as a backup and use only one copy to manage each game. Never use another
person's SlingData. It contains local paths, backups and machine-specific files.
If you switch copies without SlingData, Restore cannot undo earlier installs.

IF SOMETHING GOES WRONG

• A black first screen may mean shaders are compiling. Keep the game in focus.
  Wait a few minutes if the log is progressing. SlingNR does not force-quit games.
• Close the game and click Fix My Game for a diagnosis and repair plan.
  If a launch ends early, recovery offers safer settings or a restore when available.
• Tools > Undo one change reverses one installation. Vanilla mode temporarily
  brings back the files from before SlingNR. Choose Resume SlingNR to return.
• Restore Original Game undoes all active changes recorded by this copy.
  Unrelated mods, files created by the running game and pre-existing mods may
  remain. Changes to managed INIs are archived with the backups. Unexpected
  binary replacements and broken backups stop recovery for inspection.
• Can't open SlingNR? Close the game and launcher. Open Emergency Restore.exe.
  Select the correct game number, then type RESTORE or UNDO. Keep the EXE beside
  SlingData. The recovery tool works offline and reads the same journals.
• Keep SlingData until every game is restored. Local snapshots can be large.
• Create support ZIP provides a private summary you can review and send yourself.
  Includes Steam app ID, GPU model, driver, versions, settings and counters.
  Omits usernames, raw paths, raw log lines, executables, saves and screenshots.
  The optional plain text report in Diagnostics can include local paths.

PERFORMANCE AND ADVANCED FEATURES

The five presets are starting points. Performance is one pass at half resolution.
Cinematic is four at three quarters. Auto Detect uses a conservative GPU rule.
Use Advanced for custom values, release channels and component versions.
Keep installed protects compatible components. Stable follows checked releases
with compatibility exceptions. Preview can include experimental releases.
Pinned set uses the release list shipped with this build. Local snapshot uses
the last manual pin. Click Apply & Play to review your choices.

Auto Tune measures the selected game while running. Use the same scene for each
trial. Test next applies a different setting after review, then launches the game.
Allow at least two qualifying intervals per setting. If the log doesn't expose
enough measurements, no recommendation is made. Some menu time can still affect
results. Adaptive mode suggests a profile at the end of a verified session.
Review it before the next launch. No live writes or forced game restarts.

Last known good is a local snapshot saved after observed live processing and
a matching exit state for a tracked game. It requires the launcher to stay open
on that game. A new game's first successful launch can take several minutes.
Tools > Pin current setup makes a separate manual snapshot with the game closed.

Show overlay is optional for foreground windowed or borderless games. It displays
logged values on the primary screen at the log's cadence, often around 30 seconds.
It does not inject an overlay into the game. GPU memory is for the whole GPU.
Compare images opens two same-size screenshots you take with NR off and on.
Use the same camera position. Drag the slider to compare them.

Export profile writes preferences with no paths or binaries. Import checks the
Steam ID and allowed settings, then shows a review. Community & updates includes
local reference profiles. Check GitHub defaults to slingblade1170/SlingNR.
This reads public releases (including betas) and main/compatibility.json on demand.
You can enter another trusted owner/project. There is no automatic upload.

GAME NOTES

RE2 Remake, Steam 883710, DX12
Stable uses ReShade 6.8.0 and disables Effect Runtime Sync because a 6.9.0 run
stalled at the first display resize. Keep RE2 in focus through compilation.
The old Provider 3 setup needs the Lumenite kernel before the Feed technique.
The pinned Feeder supports built-in motion, so repair selects Provider 5.
If an old REFramework VR installation remains, disable it with its own manager.
A loose nvngx_dlss.dll does not establish native DLSS support.

Sons of the Forest, Steam 1326470
Use native DLSS, DX11 and the built-in RenoDX bridge. Turn on DLSS in game.
Do not stack an older standalone bridge on top. Native SR and ray reconstruction
libraries are preserved. DX12 activity alone does not establish a DX12 game.

OTHER GAMES
Vulkan requires a separately registered official ReShade add-on layer. Older
32-bit or DX9 games may use a helper or translation layer. Actual compatibility
requires independent testing. Never guess the graphics API if detection fails.

SOURCES AND VERIFICATION

Open the update timestamp for details. The refresh button reads release catalogs.
Downloads are checked against SHA-256 metadata or bundled hashes. New ReShade
versions without bundled hashes require a valid ReShade publisher signature.
New NVIDIA libraries require Windows signature verification. Signatures and
hashes do not guarantee compatibility. No driver updates are installed.
The launcher uses the following sources.

https://github.com/jlrouzies-fr/DLSS5-Feeder/releases
https://github.com/RankFTW/rhi-repo/releases  (third-party RenoDX and NVIDIA archive)
https://reshade.me/
https://github.com/crosire/reshade-shaders
https://github.com/dege-diosg/dgVoodoo2/releases

Game artwork comes from the user's Steam cache. No game, save, driver, downloaded
mod, screenshot or personal data is included in this package.