# LinkPicker · Microsoft Store

The matching MSIX is in the msix folder. Use only a Store build with the reserved Partner Center identity for submission. The Preview package is for local checks.

## Состав

- В каждой из 13 языковых папок лежат тексты карточки Listing.md и шесть изображений 1920 × 1080. Загружайте их в порядке 01-picker, 02-profiles, 03-rules, 04-mcp, 05-privacy, 06-setup. Подписи в Listing.md идут в том же порядке.
- Для галереи используется тёмная тема. Для проверки интерфейса отдельно сохранены picker.png и setup.png. Их в Store загружать не нужно.
- StoreTile.png — значок 300 × 300. Изображения собраны из интерфейса приложения с демонстрационными именами.

## Ссылки для карточки

- Издатель — Red Rat in Hat
- Сайт — https://redratinhat.com/ru/products/
- Поддержка — https://github.com/RedRatInHat/LinkPicker/issues
- Конфиденциальность — https://github.com/RedRatInHat/LinkPicker/blob/main/PRIVACY.md
- Исходный код — https://github.com/RedRatInHat/LinkPicker
- Лицензия — https://github.com/RedRatInHat/LinkPicker/blob/main/LICENSE


## Restricted capability explanation

LinkPicker uses runFullTrust because it is a WPF desktop application. It enumerates locally registered web browsers, reads available profile indexes, and starts the browser the user selects with the original web URL or a local HTML file. It runs with the current user's permissions. It does not require elevation, a background service, browser extensions or a remote server.

## Notes for certification

Install the MSIX on a Windows x64 desktop with a browser. Launch LinkPicker from Start. In Windows Settings, click Set default on the LinkPicker page and check HTTP, HTTPS, .html and .htm. Open a local .html file and confirm that the picker appears. Open a link from an external app that uses Windows defaults. Select a row by number or mouse. Confirm the selected browser opens the URL. If available, use two Chromium profiles to verify the two choices. Check the full URL and copy icon. Verify the browser numbers and hover hints. Select a path in Remember choice for… and choose a profile. Open a child link and verify it uses this profile. Remove the rule in Settings. Press Esc on the next link to cancel. No sign-in or test account is required. Restore your previous defaults after testing.

Check the Red Rat in Hat logo in both Windows app color modes. Reopen the picker after switching modes. The logo has dark lettering on light backgrounds and light lettering on dark backgrounds. The first launch from Start registers the local MCP server in detected supported clients. Select Undo on the initial notice or disconnect clients in Settings → Agents. No agent is required to test browser selection.

## Документация Microsoft

- https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist
- https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/screenshots-and-images
- https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/package-version-numbering?pivots=store-installer-msix
