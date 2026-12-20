# Kerosene Setup · Community Edition

[![Windows checks](https://github.com/mokkamokacaffe/Kerosene-Setup/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/mokkamokacaffe/Kerosene-Setup/actions/workflows/checks.yml)
[![Licence](https://img.shields.io/badge/licence-MIT-ec2261)](LICENSE)

Install [Kerosene](https://kerosene.gg/) and ViceHook, pick a theme for your first launch and add the plugins you want. One Windows wizard can manage several emulator folders, including LARP and VODKA.

**[Try the wizard in your browser](https://mokkamokacaffe.github.io/Kerosene-Setup/)** · [Explore Workshop](https://mokkamokacaffe.github.io/Kerosene-Setup/workshop.html) · [Published releases](https://github.com/mokkamokacaffe/Kerosene-Setup/releases) · [Changelog](CHANGELOG.md)

[![Kerosene Setup showing the three ways to get started](docs/images/welcome.png)](https://mokkamokacaffe.github.io/Kerosene-Setup/)

The preview uses sample folders and a catalogue snapshot. Try **Scenarios** to see how Setup handles a loader conflict or an interrupted installation. **Reset** starts over. The preview never reads your game folders or installs anything.

## Pick a starting point

| On the welcome screen | Choose this when you want to… |
| --- | --- |
| **Install Kerosene** | Set up one or more emulators. The MSI includes [Kerosene v0.14.0-alpha](https://github.com/ACDevkit/Kerosene/releases/tag/v0.14.0-alpha) and ViceHook, so you can install the bundled version offline. |
| **Workshop** | Add themes or addons to an existing copy while keeping your current Kerosene build, ViceHook and update preferences. |
| **Manage installations** | Check for a newer Kerosene release, repair a matching version, add another emulator or uninstall selected copies. |

## First install

You need Windows x64, .NET Framework 4.8 and a supported emulator installation. This independent community installer is unsigned and intended for offline story mode. Back up any custom build before replacing it with the bundled release.

1. Close the game and emulator. Open `Kerosene-Setup.msi` and choose **Install Kerosene**.
2. Read the licences and select your emulator folders. If one is missing, choose **Browse…** and locate the folder containing your emulator or launcher.
3. On the Workshop page, pick any extras you want and open **Updates** to set your preferences. Choose **Review** to continue, even if you skipped the extras.
4. If prompted, confirm installation of the Windows app. Your game changes get a separate review. Check the paths and replacements, then choose **Install**.
5. Launch the game as usual. The final page shows the default menu key for each location. On LARP and VODKA, press **F4** or **RB + D-pad Left** on Xbox.

## Workshop

[![Workshop catalogue with addons and themes](docs/images/workshop.png)](https://mokkamokacaffe.github.io/Kerosene-Setup/workshop.html)

**Online** opens first. Choose **Connect to Workshop** to browse the [live catalogue](https://kerosene.gg/workshop/). Filter by **Staff pick**, **Verified by the team**, or both. To start with a new look, open a theme and select **Use on launch**.

The team badge refers to the version shown on the website. A listing can have an older signed version or no installable package. Check the exact version at **Review**. Setup checks selected downloads against the signed catalogue before planning file changes.

**Offline** accepts local addons and themes. Drop extracted folders into the wizard, or put them in `Addons` and `Themes` beside the MSI and choose **Find nearby**. Switching tabs keeps your selections. For a fully offline install, use the bundled release and remove online picks from the tray.

Only install addons you trust. They can run native code when the game loads. Kerosene update checks show a notice so you can choose when to install. Automatic Workshop updates have separate settings for themes and addons.

## Maintenance and help

- **Remove a game copy** with **Manage installations → Uninstall Kerosene**. Setup keeps personal settings, addons and shared loaders.
- **Remove just the wizard** with **Windows app… → Remove Setup only** in the installed version’s MSI. Your game copies stay in place.
- **Report a problem** using [Issues](https://github.com/mokkamokacaffe/Kerosene-Setup/issues). Include your Setup version, emulator and the step that failed. **View installation log** opens the current session. Redact personal details before sharing an excerpt and keep backup indexes private.

See the [detailed guide and build instructions](setup/README.md), [contributing guide](CONTRIBUTING.md) and [security policy](SECURITY.md).

Maintained by [mokkamokacaffe](https://github.com/mokkamokacaffe). Kerosene code and artwork © [ACDevkit and contributors](https://github.com/ACDevkit/Kerosene). See the [MIT licence](LICENSE) and [third-party notices](THIRD-PARTY.md).
