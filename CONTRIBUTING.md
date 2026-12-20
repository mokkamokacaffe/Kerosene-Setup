# Contributing to Kerosene Setup

This repository is home to the community Windows wizard, MSI and interactive preview. For changes to the in-game menu, see [ACDevkit/Kerosene](https://github.com/ACDevkit/Kerosene).

## Report a problem

Check [existing issues](https://github.com/mokkamokacaffe/Kerosene-Setup/issues) first. For a new report, choose the [bug or feature form](https://github.com/mokkamokacaffe/Kerosene-Setup/issues/new/choose). If a bug could put someone's files or privacy at risk, use [private reporting](SECURITY.md).

Tell us which version of **Setup** you used. The wizard and the bundled mod have separate version numbers. For upgrades, give both the old and new Setup versions. Include the step that failed and what happened after you retried, if you did.

**View installation log** shows the current Windows session. Share only the relevant event lines after removing personal details. Keep backup inventories, game files and raw logs private.

## Work on a change

1. Fork this repository and branch from `main`. Keep each change focused on one user experience or bug.
2. Start with the [Windows build instructions](setup/README.md). The [checks workflow](.github/workflows/checks.yml) shows the exact build and test steps used in CI.
3. Add a regression case with a disposable folder or a simulated scenario. For wizard changes, check both the desktop and browser flows, including **Back** and **Cancel**.
4. Open a pull request explaining the original behavior, the change, the checks you ran and anything that still needs a hands-on test.

| Area | Where to work |
| --- | --- |
| Desktop wizard, discovery, Workshop and file operations | [setup/windows](setup/windows) |
| Windows Installer packaging and embedded wizard | [setup/msi](setup/msi) |
| Interactive demo and browser checks | [setup/preview](setup/preview) |
| Windows fixtures and regression checks | [setup/tests](setup/tests) |

Edit the preview sources and regenerate the demo when its behavior changes. Keep the browser demo self-contained and use fictional paths. For Windows changes, preserve the separate confirmations for installing the wizard and changing game files. A packaged UI test does not exercise a real Windows installation, so describe those results separately.

Keep build outputs, local package downloads, credentials and user data out of commits. Preserve existing attributions and document new dependencies in [THIRD-PARTY.md](THIRD-PARTY.md).
