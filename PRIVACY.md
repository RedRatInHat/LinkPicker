# LinkPicker privacy

LinkPicker is a Windows desktop utility published by [Red Rat in Hat](https://redratinhat.com/). It runs locally. No account, telemetry, advertising SDK, background service or network request is needed.

When an application sends an HTTP or HTTPS link to LinkPicker, the chooser displays its origin. Selecting a destination passes the full original URL, including its query and fragment, to the selected browser. That browser and the destination site have their own privacy policies. Cancelling dismisses the chooser without opening the link. LinkPicker keeps no browsing history.

To show available choices, LinkPicker checks Windows registrations, local application icons, browser profile indexes and the presence of profile files. It does not read passwords, cookies or browsing history. Profile labels are visible on screen. Manually added browser paths are saved for the current Windows user. To remove an entry, open **+ Browser** and select **Remove from list**. The unpackaged uninstaller preserves these preferences.

**Full URL** displays the entire link, including any private parameters. **Copy link** and **Ctrl+C** place it on the Windows clipboard. Windows clipboard history and sync settings apply.

When you save a choice or edit settings, LinkPicker stores browser and profile identifiers, display names, order, visibility and rules locally in %LOCALAPPDATA%\LinkPicker\settings.json for the desktop edition. MSIX may redirect this file into the app's local storage. Rules contain the selected host, path, destination and private mode. A path can include personal information. Query strings, fragments and URL credentials are excluded from rules. Matching links open automatically. Remove rules under **Settings → Rules**.

For questions, email [contact@redratinhat.com](mailto:contact@redratinhat.com). Please omit private links and account names when reporting issues.

## Конфиденциальность

LinkPicker работает на компьютере. Приложение не требует учётной записи, не отправляет телеметрию, не хранит историю переходов и не обращается к серверам издателя.

В окне видны источник ссылки и названия профилей. После выбора браузер получает исходный адрес целиком, включая параметры и фрагмент. Дальше действуют правила браузера и сайта. При отмене LinkPicker не открывает ссылку.

Для формирования списка приложение проверяет регистрации Windows, значки программ, индексы профилей и наличие файлов профиля. Пароли, cookie и историю браузера оно не читает. Вручную добавленные пути к браузерам сохраняются для текущего пользователя Windows. Их можно убрать через меню «+ Браузер». Удаление версии без MSIX сохраняет эти настройки.

Кнопка «Весь URL» показывает адрес целиком, включая личные параметры. Кнопка «Копировать» и сочетание Ctrl+C помещают ссылку в буфер обмена Windows. Для него действуют системные настройки журнала и синхронизации.

При сохранении выбора или настроек LinkPicker записывает идентификаторы браузеров и профилей, их отображаемые имена, порядок, видимость и правила в %LOCALAPPDATA%\LinkPicker\settings.json. В версии MSIX Windows может перенаправить файл в локальную папку приложения. В правиле сохраняются сайт, выбранный путь, браузер, профиль и режим открытия. Путь может содержать личные данные. Параметры запроса, фрагмент и реквизиты входа в правила не попадают. Подходящие ссылки открываются автоматически. Правила можно удалить в разделе «Настройки → Правила».

Связаться с Red Rat in Hat можно по адресу [contact@redratinhat.com](mailto:contact@redratinhat.com). Пожалуйста, не присылайте личные ссылки и имена аккаунтов.
