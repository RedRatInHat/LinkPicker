<h1>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/linkpicker-wordmark.png">
    <img src="docs/linkpicker-wordmark-on-dark.png" alt="LinkPicker" width="260">
  </picture>
</h1>

**Every link**<br>
**Its own browser**

Open links from Windows apps in the browser and profile you want. Choose each time or remember a site, section or page.

[Русский](README.ru.md) · [Red Rat in Hat](https://redratinhat.com/ru/products/) · [Privacy](PRIVACY.md) · [Apache 2.0](LICENSE)

![LinkPicker showing Personal and Work profiles alongside two other browsers](docs/en-US.png)

## Get started

**[Download for Windows x64](https://github.com/RedRatInHat/LinkPicker/releases/latest)** · [Portable setup](#portable) · [Agent connections](#agent-connections) · [13 languages](#languages)

1. Download the **windows-x64** ZIP from [GitHub Releases](https://github.com/RedRatInHat/LinkPicker/releases) or build it below. Extract the entire archive. The GitHub build is unsigned.
2. Run **Register.ps1** from the extracted directory in PowerShell. This installs the chooser for your Windows user only. Close any open chooser windows before updating.
3. On the LinkPicker page in Windows Settings, click **Set default** for **HTTP**, **HTTPS**, **.html** and **.htm**. Windows requires your confirmation. The installer opens this page on a fresh install or the first upgrade from a links-only build if needed.
4. Click a link in an email or chat app that uses Windows defaults. Pick a row or press **1–9**. Use **↑ / ↓**, **Home**, **End** and **Enter** for longer lists. **Esc** cancels.

For unattended registration, run `Register.ps1 -NoSettings`. To finish later or choose individual types, use **Settings → General → Open Windows Settings**. Each local HTML file opens the picker. Web rules are skipped and **Ctrl+C** copies the file path.

Opening **LinkPicker** from Start for the first time registers [supported agents](#agent-connections). Choose **Undo** to disconnect them.

For a quick preview, run the executable with a URL or an existing local HTML file's absolute path as its only argument. Registration is optional for this test.

## Choosing a browser and setting rules

- The full address is visible immediately. Click the copy icon or press **Ctrl+C** to copy it. Number keys are shown beside the profiles. Hover over the other controls for their shortcuts.
- **Alt + click** requests a private window in a supported browser. If the private command is unknown, the link stays in the picker.
- Open **Remember choice for…**, select a level, then pick a browser or profile. This saves the opening mode too. Choose **Just once** to clear the selection. Nothing is remembered by default.
- When the source is known the first group changes rules for that app only. **All apps** edits the shared rule. An existing app-specific exception at the same path still wins.
- In **Settings → Rules**, add, edit or delete a rule, then click **Save**. Hold **Shift** when opening a link from an app to choose manually once.
- Click the magnifying glass, start typing or use **Ctrl+F**. Search matches browser names, profile names and aliases. **Enter** opens the first match. **Esc** clears and closes search. Digits are text while typing.
- In **Settings → Profiles**, filter the list and drag rows by the dots or use the arrows. Only matching profiles move when filtered. Turn a row off to hide it. Clear its display name to restore the original.
- **Start → LinkPicker** opens settings directly. In the picker, use the gear or **Ctrl+,**. Hover over a control for help.
- Click the RRH logo to open the publisher website using a matching rule or the first visible profile. Your original link stays in the picker.

| Level | Example | Destination |
| --- | --- | --- |
| Site | example.org | Personal profile |
| Section | example.org/work | Work profile for this section and all its children |
| Section | example.org/work/design | Design team's browser |
| Page only | example.org/work/design/demo | Private window for this page |

An exact page wins, followed by the most specific section and then the site. **/work** excludes **/workshop**. Paths are case-sensitive. A trailing slash matters for exact pages. HTTP and HTTPS share rules for the same host on their default ports. Subdomains and nonstandard ports are separate. Query strings and fragments are ignored for matching and passed on intact. A hidden or missing destination brings back the picker.

## Exceptions and source apps

In **Settings → Rules**, click **+** and switch on **Always ask** for a section to override a site-wide rule. Choose a **Source app** such as Telegram, Discord, Slack, Outlook or Teams, or type the process name. Enter a path or turn on **All links from this app**. When the path and rule type are identical, an app-specific rule wins. An app-wide rule applies after rules for specific addresses.

LinkPicker uses the source supplied by the calling app first. Otherwise, it checks the parent process and its ancestors, then the foreground window at launch. Windows can launch links through a shared process, and focus can change. If the source is unknown, **the regular picker opens and all rules are skipped**, including site-wide rules. Leave the source blank in the rule tester to preview this case.

An integration can pass a process name explicitly, for example `LinkPicker.exe --source Telegram.exe "https://example.org/work"`. The name is a routing hint and does not verify the caller's identity.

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

## Agent connections

The first standalone launch of this build registers a local MCP server in detected Codex, VS Code, Claude Code, Cursor and OpenCode user settings. **Undo** reverses just that launch. Opening a URL or starting the MCP server skips registration. Run `LinkPicker.exe --setup` for setup without automatic connections. In **Settings → Agents**, changes apply immediately. Some clients need a restart or a trust prompt.

**Registered** means the client has a launch command. **Connected** appears during an active MCP session. To check all registrations, run `LinkPicker.exe --agent-status` with output redirected to a pipe.

Connected agents can inspect and operate LinkPicker windows, read full links on request, open a profile directly, edit rules and transfer preferences. The server runs over standard input and output for the client session. No listening network port or background service is installed. See [the tool reference and limitations](docs/agents.md).

Use the built-in uninstall action or the registered desktop uninstaller to disconnect managed clients. Disconnect agents before moving a portable copy or removing the Store app through Windows. A stopped app cannot observe a file deletion. User-edited entries are preserved.

## Portable

Extract **portable-x64.zip** to a writable folder and run **LinkPicker.Portable.exe**. No installer or admin rights are required. Open **Settings → General → Register with Windows**, then click **Set default** on the **LinkPicker Portable** page for HTTP, HTTPS, .html and .htm. Before moving the folder, switch defaults and remove its registration.

The EXE stays where you put it. Settings live in **%LOCALAPPDATA%\LinkPicker\portable.json**. Manually added browsers use **portable-browsers.txt** in that folder. Personal preferences stay on this PC. Use the export and import controls to move settings.

## Languages

Click the flag to the left of the gear for an immediate change, or preview a language in Settings and save or cancel. First launch uses the Windows display language when supported.

English · Русский · Deutsch · Español (México) · Français · Italiano · 日本語 · 한국어 · Polski · Português (Brasil) · Türkçe · 简体中文 · 繁體中文

## Uninstall

In the installed desktop or portable app, open **Settings → General → Uninstall app** and confirm. This removes that edition's EXE, settings and registration. It preserves unrelated files, exports and other editions. If LinkPicker was your default, Windows may ask you to choose a browser the next time you open a link. The older **Unregister.ps1** flow keeps settings. For MSIX the button opens the Windows installed apps list.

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
