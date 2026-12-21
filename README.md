# <img src="assets/icon-150.png" alt="" width="40" height="40" align="middle"> LinkPicker

**Every link**<br>
**Its own browser**

Open links from Windows apps in the browser and profile you want. Choose each time or remember a site, section or page.

[Русский](README.ru.md) · [Red Rat in Hat](https://redratinhat.com/ru/products/) · [Privacy](PRIVACY.md) · [Apache 2.0](LICENSE)

![LinkPicker showing Personal and Work profiles alongside two other browsers](docs/en-US.png)

## Get started

**[Download for Windows x64](https://github.com/RedRatInHat/LinkPicker/releases/latest)** · [Portable setup](#portable) · [13 languages](#languages)

1. Download the **windows-x64** ZIP from [GitHub Releases](https://github.com/RedRatInHat/LinkPicker/releases) or build it below. Extract the entire archive. The GitHub build is unsigned.
2. Run **Register.ps1** from the extracted directory in PowerShell. This installs the chooser for your Windows user only. Close any open chooser windows before updating.
3. Run **LinkPicker.exe** without arguments and select **Open Windows Settings**. Set HTTP and HTTPS to LinkPicker. You can also find it under **Settings → Apps → Default apps**.
4. Click a link in an email or chat app that uses Windows defaults. Pick a row or press **1–9**. Use **↑ / ↓**, **Home**, **End** and **Enter** for longer lists. **Esc** cancels.

For a quick preview, run the executable with a URL as its only argument. Registration is optional for this test.

## Choosing a browser and setting rules

- The full address is visible immediately. Click the copy icon or press **Ctrl+C** to copy it. Number keys are shown beside the profiles. Hover over the other controls for their shortcuts.
- **Alt + click** requests a private window in a supported browser. If the private command is unknown, the link stays in the picker.
- Open **Remember choice for…**, select a level, then pick a browser or profile. This saves the opening mode too. Choose **Just once** to clear the selection. Nothing is remembered by default.
- When the source is known the first group changes rules for that app only. **All apps** edits the shared rule. An existing app-specific exception at the same path still wins.
- In **Settings → Rules**, add, edit or delete a rule, then click **Save**. Hold **Shift** when opening a link from an app to choose manually once.
- Click the magnifying glass, start typing or use **Ctrl+F**. Search matches browser names, profile names and aliases. **Enter** opens the first match. **Esc** clears and closes search. Digits are text while typing.
- In **Settings → Profiles**, filter the list and drag rows by the dots or use the arrows. Only matching profiles move when filtered. Turn a row off to hide it. Clear its display name to restore the original.
- Choose **Start → LinkPicker** and click the gear or press **Ctrl+,**. The RRH logo opens the publisher website using a matching rule or the first visible profile. Your original link stays in the picker.

| Level | Example | Destination |
| --- | --- | --- |
| Site | example.org | Personal profile |
| Section | example.org/work | Work profile for this section and all its children |
| Section | example.org/work/design | Design team's browser |
| Page only | example.org/work/design/demo | Private window for this page |

An exact page wins, followed by the most specific section and then the site. **/work** excludes **/workshop**. Paths are case-sensitive. A trailing slash matters for exact pages. HTTP and HTTPS share rules for the same host on their default ports. Subdomains and nonstandard ports are separate. Query strings and fragments are ignored for matching and passed on intact. A hidden or missing destination brings back the picker.

## Exceptions and source apps

In **Settings → Rules**, click **+** and switch on **Always ask** for a section to override a site-wide rule. Choose a **Source app** such as Telegram, Discord, Slack, Outlook or Teams, or type the process name. Enter a path or turn on **All links from this app**. When the path and rule type are identical, an app-specific rule wins. An app-wide rule applies after rules for specific addresses.

LinkPicker estimates the source from the foreground window at startup. Background launches and focus changes can cause mistakes. If the source is unknown, only rules without an app condition apply.

Click the **magnifying glass** beside the plus sign and paste a URL. Change the source to see which rule, profile and mode would be used or why the picker would appear. The check includes unsaved changes and never opens or stores the test URL.

## Window and settings transfer

In **Settings → General**, turn on placement near the cursor to change the default centered position.

The up arrow exports the draft as JSON. The file includes rules, profile names, order, visibility, window placement and local paths. Import only trusted files. Register portable browsers separately on a new computer.

The down arrow opens a file for review. Match each imported profile to a profile on this PC. Folders such as **Default** can belong to different accounts on two computers. Skipping a profile leaves its rules in manual mode until you select a local profile in **Rules**. Only matched profiles inherit names, visibility and order. Review the changes, then **Save** or **Cancel**.

## How it works

- Windows supplies registered web handlers. Add a portable browser via the window icon with a plus sign if it accepts a URL on the command line.
- Multiple detected profiles get separate rows. The app reads Chromium profile indexes, Firefox profile groups and Opera GX side profiles when available. It shows the browser once if its profiles are unavailable or only one is found. Custom data directories and some packaged browsers may not expose their profiles.
- LinkPicker passes the original URL to the browser you select. It exits after each choice. No account, telemetry, browser extension or background service.
- Links handled internally by a browser, embedded web view or app can skip the Windows default handler.

## Portable

Extract **portable-x64.zip** to a writable folder and run **LinkPicker.Portable.exe**. No installer or admin rights are required. Open **Settings → General → Register with Windows** to list this copy as a browser. Select **LinkPicker Portable** for HTTP and HTTPS in Windows Settings. Before moving the folder, switch defaults and remove its registration.

The EXE stays where you put it. Settings live in **%LOCALAPPDATA%\LinkPicker\portable.json**. Manually added browsers use **portable-browsers.txt** in that folder. Personal preferences stay on this PC. Use the export and import controls to move settings.

## Languages

Click the flag to the left of the gear for an immediate change, or preview a language in Settings and save or cancel. First launch uses the Windows display language when supported.

English · Русский · Deutsch · Español (México) · Français · Italiano · 日本語 · 한국어 · Polski · Português (Brasil) · Türkçe · 简体中文 · 繁體中文

## Uninstall

Switch HTTP and HTTPS to another browser first. In the installed desktop or portable app, open **Settings → General → Uninstall app** and confirm. This removes that edition's EXE, settings and registration. It preserves unrelated files, exports and other editions. The older **Unregister.ps1** flow keeps settings. For MSIX the button opens the Windows installed apps list.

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
