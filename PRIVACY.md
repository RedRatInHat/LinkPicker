# LinkPicker privacy

LinkPicker is a Windows desktop utility published by [Red Rat in Hat](https://redratinhat.com/). It runs locally. No account, telemetry, advertising SDK, background service or network request is needed.

When an application sends an HTTP or HTTPS link to LinkPicker, the chooser displays the full address. Selecting a destination passes the full original URL, including its query and fragment, to the selected browser. That browser and the destination site have their own privacy policies. Cancelling dismisses the chooser without opening the link. LinkPicker keeps no browsing history.

To show available choices, LinkPicker checks Windows registrations, local application icons, browser profile indexes and the presence of profile files. It does not read passwords, cookies or browsing history. Profile labels are visible on screen. Manually added browser paths are saved for the current Windows user. To remove an entry, click the window icon with a plus sign and select **Remove from list**. The standalone Unregister.ps1 script preserves these preferences.

Private parameters can be visible on screen. The copy icon and **Ctrl+C** place the full address on the Windows clipboard. Windows clipboard history and sync settings apply.

When you save a choice or edit settings, LinkPicker stores browser and profile identifiers, display names, order, visibility and rules locally in %LOCALAPPDATA%\LinkPicker\settings.json for the desktop edition. MSIX may redirect this file into the app's local storage. Rules contain the selected host, path, destination and private mode. A path can include personal information. Query strings, fragments and URL credentials are excluded from rules. Matching links open automatically. Remove rules under **Settings → Rules**.

LinkPicker uses the app name supplied at launch or a temporary Windows process snapshot to check the parent chain. It can also check the foreground window's process name. If the source is unknown, LinkPicker skips all rules and opens the picker. It keeps no source history. Only source names you choose in rules are saved. An **Always ask** rule opens the picker. Test links stay in memory while the tester is open. The optional JSON export contains your settings, including local paths and source rules. Keep this file private.

The language selection is stored locally. Portable settings and added browser paths use portable.json and portable-browsers.txt in the LinkPicker folder under LocalAppData. Registering with Windows registers this copy for HTTP, HTTPS, .html and .htm. Windows asks you to confirm the defaults. Uninstall app in Settings removes the selected desktop edition and its local preferences. Exported files remain where you saved them. For the Store edition Windows manages removal.

For a local .html or .htm file, LinkPicker displays its path and passes it to the browser you choose. LinkPicker does not read the HTML content or save the path in rules. Connected agents can explicitly request the path of a file in an open picker.

### Agent connections

On the first standalone launch, LinkPicker checks local installation paths and adds a local MCP entry to supported clients' user configurations. It reads those files locally to avoid overwriting existing entries. It saves binding IDs and cleanup information in an edition-specific file under LocalAppData. It keeps no copy of client configurations. **Undo** reverses the initial connections. **Settings → Agents** controls each connection. Launch with `--setup` to skip automatic registration.

Connected agents can see host names, request full URLs (including private parameters), read profile labels and rules, use the copy action, change preferences and open links. Consider which clients you trust with this data. Their processing, logging and cloud policies apply. LinkPicker itself does not send this information to the publisher. A separately configured manual `--mcp` connection must be removed in its client.

For questions, email [contact@redratinhat.com](mailto:contact@redratinhat.com). Please omit private links and account names when reporting issues.

## Конфиденциальность

LinkPicker использует имя приложения, переданное при запуске, или проверяет цепочку родительских процессов по временному снимку списка процессов Windows. Также он может проверить имя процесса активного окна. Если источник неизвестен, LinkPicker пропускает все правила и показывает окно выбора. История источников не ведётся. Сохраняются только имена приложений, явно заданные в правилах. Правило «Всегда спрашивать» возвращает окно выбора. Адрес для проверки остаётся в памяти на время работы окна проверки. При экспорте файл JSON содержит настройки, включая локальные пути и правила по приложениям. Храните его в надёжном месте.

LinkPicker работает на компьютере. Приложение не требует учётной записи, не отправляет телеметрию, не хранит историю переходов и не обращается к серверам издателя.

В окне видны полный адрес и названия профилей. После выбора браузер получает исходный адрес целиком, включая параметры и фрагмент. Дальше действуют правила браузера и сайта. При отмене LinkPicker не открывает ссылку.

Для формирования списка приложение проверяет регистрации Windows, значки программ, индексы профилей и наличие файлов профиля. Пароли, cookie и историю браузера оно не читает. Вручную добавленные пути к браузерам сохраняются для текущего пользователя Windows. Их можно убрать через значок окна с плюсом. При удалении через Unregister.ps1 эти настройки сохраняются.

На экране могут быть видны личные параметры ссылки. Значок копирования и сочетание Ctrl+C помещают весь адрес в буфер обмена Windows. Для него действуют системные настройки журнала и синхронизации.

При сохранении выбора или настроек LinkPicker записывает идентификаторы браузеров и профилей, их отображаемые имена, порядок, видимость и правила в %LOCALAPPDATA%\LinkPicker\settings.json. В версии MSIX Windows может перенаправить файл в локальную папку приложения. В правиле сохраняются сайт, выбранный путь, браузер, профиль и режим открытия. Путь может содержать личные данные. Параметры запроса, фрагмент и реквизиты входа в правила не попадают. Подходящие ссылки открываются автоматически. Правила можно удалить в разделе «Настройки → Правила».

Выбор языка хранится локально. Переносная версия сохраняет настройки и пути к добавленным браузерам в portable.json и portable-browsers.txt в папке LinkPicker внутри LocalAppData. Регистрация добавляет эту копию в список приложений для HTTP, HTTPS, .html и .htm. Выбор приложения по умолчанию подтверждаете вы в параметрах Windows. Кнопка «Удалить приложение» удаляет выбранную версию и её настройки. Экспортированные файлы остаются на месте. Удалением версии из Store управляет Windows.

Для локального файла .html или .htm LinkPicker показывает путь и передаёт его выбранному браузеру. LinkPicker не читает содержимое HTML и не сохраняет путь в правилах. Подключённый агент может отдельно запросить путь к файлу в открытом окне выбора.

### Подключение к агентам

При первом самостоятельном запуске LinkPicker проверяет локальные пути установки и добавляет запись MCP в пользовательские настройки поддерживаемых клиентов. Приложение читает эти файлы локально, чтобы сохранить существующие записи. В отдельном файле в LocalAppData остаются идентификаторы подключений и сведения для их удаления. Копии конфигураций клиентов не сохраняются. Кнопка **Отменить** убирает подключения первого запуска. Раздел **Настройки → Агенты** управляет каждым клиентом отдельно. Запуск с `--setup` пропускает автоподключение.

Подключённые агенты видят имена сайтов, могут запросить полные ссылки с личными параметрами, читать названия профилей и правила, копировать ссылки, менять настройки и открывать страницы. Подключайте только клиентов, которым доверяете эти данные. У каждого клиента свои правила обработки данных, ведения журналов и передачи информации в облако. LinkPicker не отправляет эти сведения издателю. Если вы вручную добавили `--mcp` в отдельный клиент, отключите эту запись в самом клиенте.

Связаться с Red Rat in Hat можно по адресу [contact@redratinhat.com](mailto:contact@redratinhat.com). Пожалуйста, не присылайте личные ссылки и имена аккаунтов.
