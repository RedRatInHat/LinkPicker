# <img src="assets/icon-150.png" alt="" width="40" height="40" align="middle"> LinkPicker

**Every link**<br>
**Its own browser**

Open links from Windows apps in the browser and profile you want. Choose each time or remember a site, section or page.

[Русский](README.ru.md) · [Red Rat in Hat](https://redratinhat.com/ru/products/) · [Privacy](PRIVACY.md) · [Apache 2.0](LICENSE)

![LinkPicker showing Personal and Work profiles alongside two other browsers](docs/en-US.png)

## Get started

1. Download the Windows x64 archive from [GitHub Releases](https://github.com/RedRatInHat/LinkPicker/releases) or build it below. Extract the entire archive. The GitHub build is unsigned.
2. Run **Register.ps1** from the extracted directory in PowerShell. This installs the chooser for your Windows user only. Close any open chooser windows before updating.
3. Run **LinkPicker.exe** without arguments and select **Open Windows Settings**. Set HTTP and HTTPS to LinkPicker. You can also find it under **Settings → Apps → Default apps**.
4. Click a link in an email or chat app that uses Windows defaults. Pick a row or press **1–9**. Use **↑ / ↓**, **Home**, **End** and **Enter** for longer lists. **Esc** cancels.

For a quick preview, run the executable with a URL as its only argument. Registration is optional for this test.

## Choosing a browser and setting rules

- The full address is visible immediately. Click the copy icon or press **Ctrl+C** to copy it. Number keys are shown beside the profiles. Hover over the other controls for their shortcuts.
- **Alt + click** requests a private window in a supported browser. If the private command is unknown, the link stays in the picker.
- Open **Remember choice for…**, select a level, then pick a browser or profile. This saves the opening mode too. Choose **Just once** to clear the selection. Nothing is remembered by default.
- In **Settings → Rules**, add, edit or delete a rule, then click **Save**. Hold **Shift** when opening a link from an app to choose manually once.
- Under **Settings → Browsers and profiles**, use arrows to change the order and number keys. Turn a row off to hide it. Type a display name or clear the field to restore the original. Changes apply only to LinkPicker.
- Choose **Start → LinkPicker** and click the gear or press **Ctrl+,**. The RRH logo opens the publisher website using a matching rule or the first visible profile. Your original link stays in the picker.

| Level | Example | Destination |
| --- | --- | --- |
| Site | example.org | Personal profile |
| Section | example.org/work | Work profile for this section and all its children |
| Section | example.org/work/design | Design team's browser |
| Page only | example.org/work/design/demo | Private window for this page |

An exact page wins, followed by the most specific section and then the site. **/work** excludes **/workshop**. Paths are case-sensitive. A trailing slash matters for exact pages. HTTP and HTTPS share rules for the same host on their default ports. Subdomains and nonstandard ports are separate. Query strings and fragments are ignored for matching and passed on intact. A hidden or missing destination brings back the picker.

## How it works

- Windows supplies registered web handlers. Add a portable browser via the window icon with a plus sign if it accepts a URL on the command line.
- Multiple detected profiles get separate rows. The app reads Chromium profile indexes, Firefox profile groups and Opera GX side profiles when available. It shows the browser once if its profiles are unavailable or only one is found. Custom data directories and some packaged browsers may not expose their profiles.
- LinkPicker passes the original URL to the browser you select. It exits after each choice. No account, telemetry, browser extension or background service.
- Links handled internally by a browser, embedded web view or app can skip the Windows default handler.

To remove the unpackaged version, choose another default for HTTP and HTTPS, then run **Unregister.ps1**. Manually added browser paths and settings are preserved. For an MSIX installation, use Windows Apps settings instead.

## Build and test

Windows 10 version 2004 or later, x64, with .NET Framework 4.8 and Windows PowerShell 5.1 or PowerShell 7. The desktop build uses the framework compiler already included with Windows.

```powershell
.\Build.ps1
.\tests\Run.ps1
.\dist\portable\LinkPicker.exe 'https://example.org/'
```

The desktop build goes to **dist/portable**. Tests use synthetic profiles, a small SQLite fixture and a local test receiver. [Packaging notes](packaging/README.md) cover the Windows SDK and MSIX build.

## Project

Developed and published by [Red Rat in Hat](https://redratinhat.com/ru/products/). [Report a bug](https://github.com/RedRatInHat/LinkPicker/issues) with your Windows release, browser version and a reproducible example. Replace personal profile names and private URLs before sharing.

Source code is licensed under the [Apache License 2.0](LICENSE). See [NOTICE](NOTICE) for attribution. The RRH logo identifies the official publisher. Please use your own branding for an independent distribution. Browser names and icons shown in screenshots belong to their respective owners.
