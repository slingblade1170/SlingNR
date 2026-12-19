<p align="center">
  <img src="Reaper.png" width="116" alt="SlingNR Reaper mascot">
</p>
<h1 align="center">SlingNR · Reaper Edition</h1>
<p align="center"><strong>Set up DLSS 5 neural rendering mods, check live frames and get your original game back.</strong></p>
<p align="center">Windows x64 &nbsp;·&nbsp; Portable &nbsp;·&nbsp; v2.1.0 public beta &nbsp;·&nbsp; By Slingblade1170</p>
<p align="center">
  <a href="https://github.com/slingblade1170/SlingNR/releases/download/v2.1.0/SlingNR-2.1.0-Universal-Library-Windows.zip"><strong>Download for Windows</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/slingblade1170/SlingNR/releases/tag/v2.1.0">Release notes and checksum</a> &nbsp;·&nbsp;
  <a href="#if-something-goes-wrong">Recovery</a> &nbsp;·&nbsp;
  <a href="https://github.com/slingblade1170/SlingNR/issues/new/choose">Report a problem</a>
</p>

![Easy mode with Resident Evil 2 selected and the Balanced preset ready to install](Balanced.png)

SlingNR finds your games, picks a setup for each one and shows exactly what it will change. Leave it open while you play to see whether the neural renderer is actually processing frames.

> [!WARNING]
> Use only with offline games that allow mods. Avoid anti-cheat, protected games and competitive multiplayer. SlingNR blocks some known risks, but detection is incomplete. This is an independent beta with limited hardware testing. Keep your own backups.

## Universal Library beta for Windows

See the [changelog](CHANGELOG.md) for upgrade instructions, test coverage and known issues. Red Dead Redemption 2 may be detected as DX9. Check the renderer before installing. Neural processing in that game remains unverified.

Use the store filter to narrow your library, then search by game or executable. For custom locations, choose **Store folders** and **Choose folder**. **Forget** removes a scan location and leaves all game files and backups in place.

| Store | Where to look | How to start |
| --- | --- | --- |
| Epic | Launcher installation records or folders containing `.egstore` | SlingNR sends the game ID to Epic when available. If prompted, start in Epic. |
| GOG | Local registry, Galaxy and offline folders with `goggame-*.info` | Galaxy or a per-game **Use offline** option for simple direct launches. Use the original shortcut for special launch arguments. |
| Steam | Discovered Steam libraries | Steam |
| Xbox PC | XboxGames, a game folder or Content | Xbox app. Oblivion Remastered has its own profile. Other games need unambiguous metadata and an identifiable architecture. |
| Ubisoft and EA | Registry records or one installed game folder | Start in Ubisoft Connect or the EA app after applying. |

SlingNR can patch the rendering executable's folder while letting the store start its normal launcher. Check the selected EXE before applying. Finding a game does not establish compatibility. See the [test summary](portable/Tests.txt) for the limits of the beta checks.

## Start here

You need **64-bit Windows**, a compatible NVIDIA GPU and driver, a game you own, internet for the first package downloads and write access to the game folder. The Windows download includes the .NET runtime. The app is unsigned. Check the download source and [SHA-256](https://github.com/slingblade1170/SlingNR/releases/download/v2.1.0/SHA256SUMS.txt) before running it.

1. Download **SlingNR-2.1.0-Universal-Library-Windows.zip** from [Releases](https://github.com/slingblade1170/SlingNR/releases/tag/v2.1.0). The *Source code* downloads are for developers.
2. Extract the whole ZIP into a writable folder outside your game. Open **Start.cmd**. Keep this folder and its **SlingData** subfolder together.
3. Select the game and check its executable. Use **Add game** if it is missing. Close the game before making changes.
4. Choose **Auto Detect** for a starting point or **Balanced** for two passes. Click **Install & Play** and review the proposed changes. If already installed, the button reads **Apply & Play**.
5. Keep the game focused while shaders compile. If SlingNR chose **Native DLSS**, turn DLSS on in the game. Leave SlingNR open on that game and play for several minutes.
6. Look for **Verified working**. Open **View evidence** to inspect the readings.

**Upgrading from an earlier copy?** Close the game and launcher. Extract into a new folder, then copy your own previous **SlingData** beside the new executable before starting it. Keep the old copy as a backup and manage each game from one folder. A fresh copy has no record of changes made by another copy.

## What counts as working?

| Status | Meaning |
| --- | --- |
| Installed | SlingNR found mod files. Live processing is still unconfirmed. |
| Initializing or waiting | Keep playing in the foreground. Shader compilation or the next sample can take a while. |
| Verified working | A fresh log matches the running game, reports successful NGX feature 18 evaluation and shows the processed frame count rising. |
| Last session | Historical readings from a previous run. Launch again to check live behavior. |

The counters tell you whether the renderer is active. To judge image quality, take two screenshots of the same scene at the same size with processing off and on. Open **Tools → Compare images** and drag the divider.

## Game results

The initial play tests used **one RTX 5080, driver 621.47, at 3840 × 2160**. These are starting points for the Steam versions. Other GPUs, drivers, game builds and mods need independent testing.

| Game | Working route | Start with |
| --- | --- | --- |
| Resident Evil 2 Remake · 883710 | DirectX 12 · Feeder | Balanced, ReShade 6.8.0, Effect Runtime Sync off. Keep the game focused during the first launch. |
| Sons of the Forest · 1326470 | DirectX 11 · Native DLSS | Balanced, DLSS enabled in the game, RenoDX built-in bridge. Avoid stacking another bridge. |

See the [compatibility profiles](compatibility.json) for hardware and settings. A frame rate in a profile describes a particular test. Zero means no benchmark is supplied. [Share a game result](https://github.com/slingblade1170/SlingNR/issues/new/choose) to help expand coverage.

## Choose a preset

A pass runs the neural renderer once. Additional passes cost GPU time. Resolution here means the size of the neural input, which scales with the display.

| Easy mode | Passes | Approximate neural input at 4K |
| --- | ---: | --- |
| Auto Detect | 1 or 2 initially | GPU-based starting point |
| Performance | 1 | 1920 × 1080 |
| Balanced | 2 | 2560 × 1440 |
| Quality | 3 | 2560 × 1440 |
| Cinematic | 4 | 2880 × 1620 |

If the game feels slow, reduce passes first. **Advanced** lets you combine one to four passes with half, two-thirds, three-quarters or full resolution where supported.

## What's inside

- **Game library** scans Steam, Epic, GOG, Xbox PC, Ubisoft and EA installations. Store filters, saved scan locations and manual EXE selection help you find the right game. Local Steam artwork appears when available.
- **Setup checks** inspect the renderer, executable architecture, native DLSS evidence, ReShade add-on support, motion vectors and conflicting loaders. A loose DLL alone cannot prove a native integration.
- **Component management** refreshes the release catalog, shows sources and lets you choose versions. Keep installed preserves compatible components. Stable follows releases with game-specific exceptions. Pinned set uses the built-in list. Preview permits experimental choices. Local snapshot loads your manual pin.
- **Rendering routes** include Feeder and Native DLSS. The launcher preserves game-supplied native SR and ray reconstruction files. Feeder prefers built-in motion provider 5 when available. Provider 3 needs the Lumenite kernel enabled before Feed. DX9 and some 32-bit games may need translation or a separate host. Vulkan requires a separately registered ReShade add-on layer. These paths have limited live coverage.
- **Performance tools** show logged frame rate, evaluations, processing time where available, input and display resolution, and whole-GPU memory use. The optional overlay works with foreground windowed or borderless games. Readings update at the log's cadence.
- **Auto Tune** compares settings against a frame-rate target using at least two qualifying intervals per setting. Use the same scene for each test. Adaptive mode can suggest a change for the next launch. You review it before applying.
- **Local history** keeps per-game preferences, compatibility results and recovery records. Export and import profiles without game files. Review imported preferences before applying a plan.
- **Community & updates** checks this repository's published releases, including betas, and matching profiles on demand. You can choose another trusted repository. Launcher updates are manual.

<details>
<summary><strong>See the Tools screen</strong></summary>

![Tools for recovery, performance and sharing](Tools.png)

</details>

## If something goes wrong

| Problem | What to do |
| --- | --- |
| Black screen on first launch | Keep the game focused while the shader log advances. For RE2 use Stable with ReShade 6.8.0. If startup stalls or exits, close the game and choose **Fix My Game**. |
| No verified frames | Open **View evidence**. Check the renderer, in-game DLSS setting for Native, or the Feed technique and provider for Feeder. A visible overlay alone proves very little. |
| Another graphics mod is present | Read the conflict details. Use its own manager to disable unwanted REFramework VR, OptiScaler or duplicate loaders before retrying. Avoid deleting DLLs by name. |
| Need the previous setup | Close the game. Use **Undo one change** for one installation, **Vanilla mode** for a temporary return, or **Restore Original Game** for all changes tracked by this copy. |
| Restore says dxgi.dll changed | Use the original SlingData. **Archive & restore** may appear for a recognized ReShade 6.8.0/6.9.0 swap. Approve only if you want the replacement archived. Unknown replacements stay protected. |
| Launcher will not open | Close the game and launcher. Run **Emergency Restore.exe** beside your original SlingData. Pick the game and type **RESTORE** or **UNDO** as prompted. This works offline. |

SlingNR checks backup hashes, journals changes and attempts rollback after an interrupted install. **Pin current setup** saves a manual snapshot. **Last known good** requires a tracked installation, verified live processing and a matching state at exit. Restore covers tracked changes. Mods and files that predate SlingNR can remain.

**Before removing SlingNR**, restore each managed game from the correct launcher folder. Keep SlingData until you have verified the results. See the [portable guide](portable/README.txt) for recovery details.

## Downloads and privacy

The app refreshes component metadata and downloads needed packages separately. The beta's pinned list includes ReShade 6.9.0 and 6.8.0, RenoDX 10.8.0, Feeder 2.0.0, NR and SR 310.9.16 and dgVoodoo 2.87.6. Compatibility exceptions can take priority over a newer version.

- [ReShade](https://reshade.me/) and [shader headers](https://github.com/crosire/reshade-shaders)
- [DLSS5-Feeder](https://github.com/jlrouzies-fr/DLSS5-Feeder/releases)
- [RankFTW/rhi-repo](https://github.com/RankFTW/rhi-repo/releases), a third-party archive for RenoDX and NVIDIA component packages
- [dgVoodoo2](https://github.com/dege-diosg/dgVoodoo2/releases)

The launcher checks package hashes or supported publisher signatures and checks NVIDIA signatures for managed libraries. These checks cannot guarantee compatibility. No game, save, driver or downloaded mod package ships in the ZIP.

**Create support ZIP** generates a local summary with the game ID, GPU, driver, component versions, settings, diagnostic codes and counters. Review it before sharing. Nothing is posted for you. Never publish SlingData, recovery files, plain-text diagnostics or raw logs. GitHub issues are public.

## Source and credits

[Build and test](DEVELOPING.md) · [Test summary](portable/Tests.txt) · [Report a bug or share a game result](https://github.com/slingblade1170/SlingNR/issues/new/choose)

Created by **Slingblade1170**. SlingNR's original code is available under the [MIT License](LICENSE). The Windows build includes [.NET](portable/DOTNET-LICENSE.txt), [Windows Desktop](portable/DESKTOP-LICENSE.txt) and [third-party notices](portable/THIRD-PARTY-NOTICES.txt). External components retain their own terms. SlingNR is an independent community project with no affiliation with NVIDIA, the game publishers or the component authors.
