# Kerosene Setup for Windows

[Open the interactive preview](https://mokkamokacaffe.github.io/Kerosene-Setup/) · [Workshop preview](https://mokkamokacaffe.github.io/Kerosene-Setup/workshop.html) · [Releases](https://github.com/mokkamokacaffe/Kerosene-Setup/releases) · [Get help](https://github.com/mokkamokacaffe/Kerosene-Setup/issues)

This Community Edition installs [Kerosene v0.14.0-alpha](https://github.com/ACDevkit/Kerosene/releases/tag/v0.14.0-alpha) and ViceHook for offline story mode. It includes both official Windows packages, so a fresh install works offline. The Windows executable is unsigned. It runs as the current user and needs Windows x64 with .NET Framework 4.8.

To try the flow first, open either preview above or download the HTML file to try it offline. **Scenarios** lets you try a fresh install, addons, maintenance, a running game, a loader conflict or an interrupted install. The HTML uses fictional folders and a snapshot of the public catalogue. It does not download or install packages. Reset clears the simulation.

![The interactive Kerosene Setup preview with its three installation modes](preview.png)

## Install

1. Close your game and emulator. Keep a separate backup if you have a custom menu build. This installer contains the upstream release, so replacing a custom `Kerosene.asi` can remove its extra features.
2. Open `Kerosene-Setup.msi`, choose **Install Kerosene** and read the licences.
3. Choose one or more emulator locations. Check the destination paths, especially if you have multiple copies. If a location is missing, choose **Browse** or paste a path to the emulator and press Enter. **Search again** rechecks folders you added and keeps valid selections. The retail content folder alone cannot identify the mod loader.
4. Optionally select Workshop items and review **Updates**. Open **Review** to inspect the file list. Confirm any replacements, then choose **Install**.
5. Launch the game as usual. The completion page lists the default menu key for each location. For LARP and VODKA it is **F4** or **RB + D-pad Left** on an Xbox controller.

Setup checks common emulator folders, saved Kerosene locations and supported launcher settings. It recognises LARP and its common variants, VODKA, VODKA-RDNA, Nerr, MiniXS, SHADDER, bandaid, Darner and the shared VIctory family. Detection depends on the folder layout. For Nerr, disable its own local DLL/ASI loader if it would load the same plugins twice. Darner needs mods enabled, so Setup includes the change to `darner-settings.txt` in the review. The [upstream install guides](https://github.com/ACDevkit/Kerosene/tree/v0.14.0-alpha/release) describe special cases.

## Workshop

Choose **Workshop** on the welcome page to add content to an existing installation. This preserves Kerosene, ViceHook, loaders and update preferences. For a new installation, use the same page after choosing your folders.

**Online** is selected initially. Choose **Connect to Workshop** to read the [public catalogue](https://kerosene.gg/workshop/). Search, sort, or switch between **All**, **Addons** and **Themes**. **Staff pick** filters featured listings. **Verified by the team** filters the site's “Checked & scanned” badge for the listed version. Using both shows their intersection. Badges do not authorize downloads. A listing may be source-only, awaiting verification, or offer an earlier signed version. Open its details to see which version is available.

Choose **Use on launch** to activate one look from a theme pack. Preview colours are illustrative. The selection tray keeps picks across tabs. Remove online selections before Review if you want a fully offline install. For a different core selected via **Check for updates**, return to Manage and select the bundled release for offline use.

**Review** rechecks the signed catalogue and downloads only selected packages into memory. Setup verifies each file's size and SHA-256 against the signed version before planning changes. It records installed online packages in the in-game [Workshop](https://github.com/ACDevkit/Kerosene/blob/v0.14.0-alpha/docs/WORKSHOP.md) inventory. Launching a theme, trusting native addons and enabling automatic updates are separate choices.

### Offline files

Switch to **Offline** and choose **Addons** or **Themes**. Use a standalone theme `.ini` or a folder with `theme.ini` and its assets. Local packages stay outside the managed catalogue.

Extract each trusted download into its own folder. Drop the folders onto the page, browse to them, or use this layout and click **Find nearby**. Folder and plugin names below are examples.

```text
Kerosene-Setup.msi
Themes/
  MyPalette.ini
  MyTheme/
    theme.ini
Addons/
  First/
    First.asi
    First/
      settings.ini
  Second/
    mods/
      Second.asi
      Kerosene/
        addons/
          second/
            values.ini
```

Only approve plugins you trust. They can run native code with your Windows permissions when the game loads. Setup checks file structure and shows the plugin hashes. It cannot establish whether a plugin is trustworthy. It never launches a plugin or an addon installer.

- One x64 ASI per folder, with optional companion DLLs and supported data. For a standalone ASI, use **Add files**. Choose the folder if it also needs data.
- Up to 16 local addons, 64 files and 64 MiB per package, 256 MiB combined. Duplicate destinations, reserved names, links, unsupported layouts and installer scripts are rejected.
- Existing addon data stays in place. Setup asks before replacing an existing plugin. These are manual installs and do not create [Workshop](https://github.com/ACDevkit/Kerosene/blob/v0.14.0-alpha/docs/WORKSHOP.md) ownership records.

## Updates and maintenance

| Choice | What happens |
| --- | --- |
| Automatically check for Kerosene updates | Sets `update_check` in `mods\Kerosene\settings.ini`. Kerosene checks for a release at game startup and notifies you. You choose when to install it. |
| Allow Workshop to connect in game | Controls in-game Workshop consent independently of browsing during Setup. |
| Check Workshop at startup | Checks for content updates when allowed. |
| Update themes automatically | Sets `workshop_auto_themes` for managed themes when startup checks are enabled. |
| Update addons automatically | Sets `workshop_auto_addons`. Off on a fresh install. Workshop needs its own consent and startup checks enabled. Only eligible Workshop addons can update this way. |
| Manage installations → Check for updates | Contacts the public ACDevkit/Kerosene GitHub release endpoint. If a newer supported release exists, Setup compares the release checksum list with the GitHub asset digests. Choose Update to review the newer package. |
| Update | Offers recognised copies older than the selected release. Setup checks the ZIP against its SHA-256 before applying it. |
| Repair | Restores missing or changed package files when the installed version matches the selected release. If the main ASI is missing, use Install. |
| Uninstall | Keeps personal settings, addons and changed data. Removes matching managed files and preserves shared dependencies. Without a receipt it can remove only an exact match of the selected stock ASI. |

A mixed checkbox keeps each copy’s current preference. **Back** keeps edited choices for the same locations. If you change the selected folders or their settings change outside Setup, review the options again. Workshop-only mode leaves all update preferences untouched. Disabled controls preserve existing values. Setup does not add a scheduled task, install a service or sign you up for Workshop.

Setup saves its receipts, original loaders and backup indexes under `%LOCALAPPDATA%\Kerosene\Setup`. A full install also updates the upstream `installs.txt` list one level up. Each backup's `files.txt` maps numbered backups to original paths and before/after hashes. Keep this private as paths may include a Windows username. Cancellation and caught write errors trigger rollback. A power loss or process termination may require manual recovery from the index. Do not remove the backups before verifying the install.

## Build and check

Use Windows x64 with .NET Framework 4.8, PowerShell 7, Node.js 24, npm, Microsoft Edge and the GitHub CLI. From the repository root run the following.

```powershell
npm ci --ignore-scripts
gh release download v0.14.0-alpha --repo ACDevkit/Kerosene --pattern 'Kerosene-0.14.0-alpha-larp.zip' --pattern 'Kerosene-0.14.0-alpha-victory-darner.zip' --dir dist/packages
.\setup\Build.ps1 -FetchTools -Test -CatalogFixtures .\setup\tests\fixtures\workshop
```

The build verifies both pinned archives, packages the standalone HTML, renders the sunset locally, then uses the Framework C# compiler to embed the original ZIPs and artwork in the Windows executable. The first build fetches the pinned [Bouncy Castle](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) .NET verifier. Later builds can omit `-FetchTools`. The EXE, HTML, verifier, licence and checksums go to `dist`. For portable use keep `BouncyCastle.Cryptography.dll` and its licence beside the EXE. The MSI bundles the verifier and licence. The compiled test binary and test screenshots are local only. For preview development run `node setup/preview/package.cjs` and `node setup/preview/check.cjs`.

The desktop checks use disposable fixtures and synthetic plugins. They cover the native wizard, install layouts, preservation, consent, conflict handling, rollback, version checks and uninstall. They never start an emulator. The checked-in fixture contains the exact signed index and selected public listing fields from 2026-12-20 (`site.html`, `status.json`, `index.json`, `index.json.sig`) for reproducible catalogue and WPF selection checks. The separate opt-in command `dist\SetupTests.exe --workshop-live` downloads the signed Stash Bag and Leonida Nights packages and checks the install in a disposable folder. It never executes a plugin. To separately exercise live, read-only detection or the public release lookup, use `dist\SetupTests.exe --detect` or `dist\SetupTests.exe --release-check`.

Kerosene artwork and code © ACDevkit and contributors. See the [MIT licence](../LICENSE), [third-party notices](../release/THIRD-PARTY.txt) and the original licences bundled with each release package.

### Refresh the GitHub Pages demo

After the preview tests pass, copy the generated previews into the Pages directory. CI compares both files byte for byte. Commit the sources and refreshed HTML together.

~~~powershell
Copy-Item -LiteralPath dist/Kerosene-Setup.html -Destination docs/index.html
Copy-Item -LiteralPath dist/Kerosene-Workshop.html -Destination docs/workshop.html
~~~

## Windows Installer 0.1.5

Open the MSI interactively to use the same desktop wizard as the portable EXE. Both offer **Install Kerosene**, **Workshop** and **Manage installations**. The last page lets you check for updates, update, repair, add plugins, add an emulator or uninstall selected copies.

- For a new installation, the MSI asks before adding the wizard to Start. You then review the game changes separately. Only the Windows app is registered by the MSI. You can also choose **Windows app… → Install Setup only** or run the EXE directly for portable use.
- **Find nearby** looks in Addons and Themes folders next to the MSI you opened. Start menu launches and cached maintenance sessions look beside the installed EXE. **Add folder…** and **Add files…** work in either version.
- To remove game copies, choose **Manage installations → Uninstall Kerosene**, select the copies and confirm the reviewed changes. Settings, addons, modified files and shared loaders are preserved. If the Windows app was already installed, **Remove Setup too…** lets you confirm its removal separately.
- On a repeat MSI launch use **Windows app…** for app-only repair or removal. Basic, quiet and native fallback Windows operations manage only the wizard. Use the Start menu wizard to manage game installations if Windows shows only its own maintenance screen.
- This community package is unsigned. Its manufacturer field identifies the community maintainer. It does not confer a verified Windows signature.

### Check a Windows operation

Setup 0.1.5 checks the Windows registration before letting you review game files. If you see **Windows app verified**, the Windows step succeeded. Review and confirm the proposed game changes separately. For an app-only check, use **Windows app… → Install Setup only** when upgrading, or **Repair Setup only** on a matching installed version.

Choose **View installation log** in the title bar, then **Copy log** to copy a snapshot of the current session. If you already closed the window, the logs are under `%LOCALAPPDATA%\Kerosene\Setup\Logs`. Each session gets a separate UTF-8 text file with UTC timestamps, the build number, Windows results, individual checks, game transaction stages and error codes. Logging stops at 64 KiB per file. Setup does not upload logs. Review logs before sharing. The separate backup inventory contains local paths and should stay private.

The installer distinguishes success, cancellation, restart and failure. An MSI action result of 1 allows verification. The Windows version marker and both package hashes still have to match before a fresh installation can continue to game review. On a delay, Setup checks again up to five times over four seconds. If verification fails, it reports the cause and leaves pending game changes unapplied. Removing Setup checks that the marker and both files are gone.

### Build the 0.1.5 MSI

Use the desktop build instructions above with PowerShell 7 and 7-Zip. Build the EXE and its checksum manifest from the same checkout as the MSI.

```powershell
.\setup\Build.ps1 -FetchTools -Test -CatalogFixtures .\setup\tests\fixtures\workshop
.\setup\Build-Msi.ps1 -FetchTools
```

The [local adapter](msi/index.cjs) uses [AliceOh/CreateWindowsInstaller](https://github.com/AliceOh/CreateWindowsInstaller/blob/4b2465d50f69dc6376ac9c9081750957b1ecbbec/index.js) under its [MIT licence](msi/AliceOh-LICENSE.txt). It uses portable go-msi 1.0.2 and WiX 3.14.1 with a per-user x64 template. The first run caches both pinned downloads in `dist/msi-tools`. Later runs work offline without `-FetchTools`. Add `-KeepStage` to inspect generated files. WiX's ICE91 warning reflects the deliberate single-user location.

The package uses [Windows Installer embedded UI](https://learn.microsoft.com/en-us/windows/win32/msi/using-an-embedded-ui). It carries the desktop assembly twice so the same pages are available before registration and from Start. The build compares both copies against the desktop SHA-256, checks the database and artwork, and tests the packaged controls offscreen. A real Windows installation and removal still need a manual check.

The outputs are `dist/Kerosene-Setup.msi` and `dist/Kerosene-Setup.msi.sha256`. For a new release, update the wizard version in `windows/Window.cs` and `Build-Msi.ps1` and assign a new ProductCode in `msi/product.wxs` and `msi/Verify.ps1`. Preserve the UpgradeCode and component ID in `msi/wix.json` for the same installation layout.
