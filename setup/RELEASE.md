**Kerosene Setup 0.1.5 · Community Edition** brings the Windows wizard and Workshop manager together in their own project. Pick your emulator folders, choose a theme or addons, and review every change before installing.

[Try the wizard](https://mokkamokacaffe.github.io/Kerosene-Setup/) · [Explore Workshop](https://mokkamokacaffe.github.io/Kerosene-Setup/workshop.html) · [Installation guide](https://github.com/mokkamokacaffe/Kerosene-Setup/blob/main/setup/README.md)

### Getting started

- Open **Kerosene-Setup.msi** on Windows x64 with .NET Framework 4.8. The MSI includes both official [Kerosene v0.14.0-alpha](https://github.com/ACDevkit/Kerosene/releases/tag/v0.14.0-alpha) packages and ViceHook for offline story mode.
- Choose **Install Kerosene**, **Workshop** for an existing copy, or **Manage installations** to update, repair or remove a copy. Back up custom builds before replacing them.
- Use **Online** to browse themes and addons, filter by **Staff pick** and **Verified by the team**, and review the exact signed versions available. **Offline** accepts trusted local files and folders.
- Installing or removing the Windows wizard is separate from changing your game folders. Removing Setup from Windows leaves game copies and backups in place.

### Changes in 0.1.5

Windows now points to this [project](https://github.com/mokkamokacaffe/Kerosene-Setup) and its [issue tracker](https://github.com/mokkamokacaffe/Kerosene-Setup/issues) for support. The installer has a new product code for upgrading 0.1.4 and keeps the same upgrade family. The bundled Kerosene version stays at 0.14.0-alpha.

### Files and verification

The MSI is unsigned. Compare the output of `Get-FileHash .\Kerosene-Setup.msi -Algorithm SHA256` with **SHA256SUMS.txt**. The two HTML files are interactive offline previews with sample folders and a catalogue snapshot. They make no installation changes.

This community tool is maintained by mokkamokacaffe. Kerosene code and artwork © ACDevkit and contributors. See [third-party credits](https://github.com/mokkamokacaffe/Kerosene-Setup/blob/main/THIRD-PARTY.md) and the licences included with the software.
