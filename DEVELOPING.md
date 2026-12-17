# Building SlingNR

Use Windows x64 with a .NET 10 SDK or a compatible later SDK and internet access for Windows runtime packs. From a clean checkout, run the following in PowerShell.

```powershell
.\Build.ps1
.\portable\Start.cmd
```

The script publishes the WPF launcher and the independent console recovery tool as self-contained, single-file executables. Both use shared backup and verification code. No game data or mod packages are required for compilation. Build in a clean folder, away from any launcher's live backups.

## Test a disposable build

1. Copy the portable files into a new, writable test folder. Never copy your live SlingData into a public build.
2. In PowerShell, run `Start-Process .\SlingNR.exe -ArgumentList '--self-test' -Wait -PassThru` from that folder. Exit code zero indicates completion without a failed assertion. Inspect Test-results.txt privately.
3. Run `& '.\Emergency Restore.exe' --check` to enumerate the journals available to that copy without restoring files.
4. For a live test, use an offline game that allows mods. Record the game build, route, API, GPU and driver. Check that the running process produces fresh, successful feature 18 evaluations and increasing frame counts. Close the game before testing restore.

The self-test refreshes component metadata and needs access to pinned downloads or previously cached packages. It scans installed games and their logs read-only. It writes to generated test fixtures and to the test copy's own data folder. Assertions depending on local logs can vary by machine. A Debug build supports `--preview` to render the local game library and exercise dialogs. Its images and the test output can reveal local information.

## Updating the compatibility list

[compatibility.json](compatibility.json) is a JSON array of profiles. Use the existing entries as examples. Match the Steam ID, GPU, driver, renderer and RenoDX build to the actual test. Set FPS to zero if no representative frame rate was measured. Verify the route and pass count in the runtime evidence. Do not supply download URLs, private paths or executable code.

**Tools → Community & updates → Check GitHub** checks the selected repository's public releases and the main branch catalog. It considers the latest 30 release records, skips drafts and labels prereleases. Use numeric tags such as `v2.0.1`. A community profile must pass local validation before review. Component versions must be known to the local catalog. This lookup never installs a launcher update.

## Release checklist

- Review the exact Git tree. Exclude caches, games, backups, machine settings, private logs, raw test output and debug screenshots.
- Test the published executables, including a clean install, cancellation, interrupted write and restore on fixtures.
- Package only the two executables, Start.cmd, README.txt, Tests.txt, LICENSE and the three runtime notices. Compute SHA-256 on the final ZIP.
- Publish a tag matching the source and use the prerelease flag for beta builds. Verify the release asset digest and test the public profile feed.
