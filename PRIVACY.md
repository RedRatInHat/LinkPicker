# LinkPicker privacy

LinkPicker is a Windows desktop utility published by [Red Rat in Hat](https://redratinhat.com/). It runs locally. No account, telemetry, advertising SDK, background service or network request is needed.

When an application sends an HTTP or HTTPS link to LinkPicker, the chooser displays the full address. Selecting a destination passes the full original URL, including its query and fragment, to the selected browser. That browser and the destination site have their own privacy policies. Cancelling dismisses the chooser without opening the link. LinkPicker keeps no browsing history.

To show available choices, LinkPicker checks Windows registrations, local application icons, browser profile indexes and the presence of profile files. It does not read passwords, cookies or browsing history. Profile labels are visible on screen. Manually added browser paths are saved for the current Windows user. To remove an entry, click the window icon with a plus sign and select **Remove from list**. The standalone Unregister.ps1 script preserves these preferences.

Private parameters can be visible on screen. The copy icon and **Ctrl+C** place the full address on the Windows clipboard. Windows clipboard history and sync settings apply.

When you save a choice or edit settings, LinkPicker stores browser and profile identifiers, display names, order, visibility and rules locally in %LOCALAPPDATA%\LinkPicker\settings.json for the desktop edition. MSIX may redirect this file into the app's local storage. Rules contain the selected host, path, destination and private mode. A path can include personal information. Query strings, fragments and URL credentials are excluded from rules. Matching links open automatically. Remove rules under **Settings → Rules**.

For app-specific routing, LinkPicker checks the process name of the foreground window at startup. It keeps no source history. Only source names you choose in rules are saved. An **Always ask** rule opens the picker. Test links stay in memory while the tester is open. The optional JSON export contains your settings, including local paths and source rules. Keep this file private.

The language selection is stored locally. Portable settings and added browser paths use portable.json and portable-browsers.txt in the LinkPicker folder under LocalAppData. Registering with Windows adds an optional per-user HTTP and HTTPS handler. Uninstall app in Settings removes the selected desktop edition and its local preferences. Exported files remain where you saved them. For the Store edition Windows manages removal.

For questions, email [contact@redratinhat.com](mailto:contact@redratinhat.com). Please omit private links and account names when reporting issues.

## Конфиденциальность

Для правил по приложению LinkPicker проверяет имя процесса активного окна при запуске. История источников не ведётся. Сохраняются только имена приложений, явно заданные в правилах. Правило «Всегда спрашивать» возвращает окно выбора. Адрес для проверки остаётся в памяти на время работы окна проверки. При экспорте файл JSON содержит настройки, включая локальные пути и правила по приложениям. Храните его в надёжном месте.

LinkPicker работает на компьютере. Приложение не требует учётной записи, не отправляет телеметрию, не хранит историю переходов и не обращается к серверам издателя.

В окне видны полный адрес и названия профилей. После выбора браузер получает исходный адрес целиком, включая параметры и фрагмент. Дальше действуют правила браузера и сайта. При отмене LinkPicker не открывает ссылку.

Для формирования списка приложение проверяет регистрации Windows, значки программ, индексы профилей и наличие файлов профиля. Пароли, cookie и историю браузера оно не читает. Вручную добавленные пути к браузерам сохраняются для текущего пользователя Windows. Их можно убрать через значок окна с плюсом. При удалении через Unregister.ps1 эти настройки сохраняются.

На экране могут быть видны личные параметры ссылки. Значок копирования и сочетание Ctrl+C помещают весь адрес в буфер обмена Windows. Для него действуют системные настройки журнала и синхронизации.

При сохранении выбора или настроек LinkPicker записывает идентификаторы браузеров и профилей, их отображаемые имена, порядок, видимость и правила в %LOCALAPPDATA%\LinkPicker\settings.json. В версии MSIX Windows может перенаправить файл в локальную папку приложения. В правиле сохраняются сайт, выбранный путь, браузер, профиль и режим открытия. Путь может содержать личные данные. Параметры запроса, фрагмент и реквизиты входа в правила не попадают. Подходящие ссылки открываются автоматически. Правила можно удалить в разделе «Настройки → Правила».

Выбор языка хранится локально. Переносная версия сохраняет настройки и пути к добавленным браузерам в portable.json и portable-browsers.txt в папке LinkPicker внутри LocalAppData. Регистрация обработчика HTTP и HTTPS для текущего пользователя Windows выполняется по желанию. Кнопка «Удалить приложение» удаляет выбранную версию и её настройки. Экспортированные файлы остаются на месте. Удалением версии из Store управляет Windows.

Связаться с Red Rat in Hat можно по адресу [contact@redratinhat.com](mailto:contact@redratinhat.com). Пожалуйста, не присылайте личные ссылки и имена аккаунтов.
