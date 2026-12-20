# LinkPicker

**Choose a browser and profile for every web link on Windows.** Open work links in a work profile and personal links in a different one, even when both use the same browser.

[Русский](README.ru.md) · [Red Rat in Hat](https://redratinhat.com/ru/products/) · [Privacy](PRIVACY.md) · [Apache 2.0](LICENSE)

![LinkPicker showing Personal and Work profiles alongside two other browsers](docs/en-US.png)

## Get started

1. Download the Windows x64 archive from [GitHub Releases](https://github.com/RedRatInHat/LinkPicker/releases) or build it below. Extract the entire archive. The GitHub build is unsigned.
2. Run **Register.ps1** from the extracted directory in PowerShell. This installs the chooser for your Windows user only. Close any open chooser windows before updating.
3. Run **LinkPicker.exe** without arguments and select **Open Windows Settings**. Set HTTP and HTTPS to LinkPicker. You can also find it under **Settings → Apps → Default apps**.
4. Click a link in an email or chat app that uses Windows defaults. Pick a row or press **1–9**. Use **↑ / ↓**, **Home**, **End** and **Enter** for longer lists. **Esc** cancels.

For a quick preview, run the executable with a URL as its only argument. Registration is optional for this test.

## How it works

- Windows supplies registered web handlers. Add a portable browser via **Add browser** if it accepts a URL on the command line.
- Multiple detected profiles get separate rows. The app reads Chromium profile indexes, Firefox profile groups and Opera GX side profiles when available. It shows the browser once if its profiles are unavailable or only one is found. Custom data directories and some packaged browsers may not expose their profiles.
- LinkPicker shows the origin and passes the original URL to the browser you select. It exits after each choice. No account, telemetry, browser extension or background service.
- Links handled internally by a browser, embedded web view or app can skip the Windows default handler.

To remove the unpackaged version, choose another default for HTTP and HTTPS, then run **Unregister.ps1**. Manually added browser paths are preserved. For an MSIX installation, use Windows Apps settings instead.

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
