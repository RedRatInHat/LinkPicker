# LinkPicker privacy

LinkPicker is a Windows desktop utility published by [Red Rat in Hat](https://redratinhat.com/). It runs locally. No account, telemetry, advertising SDK, background service or network request is needed.

When an application sends an HTTP or HTTPS link to LinkPicker, the chooser displays its origin. Selecting a destination passes the full original URL, including its query and fragment, to the selected browser. That browser and the destination site have their own privacy policies. Cancelling dismisses the chooser without opening the link. LinkPicker keeps no browsing history.

To show available choices, LinkPicker checks Windows registrations, local application icons, browser profile indexes and the presence of profile files. It does not read passwords, cookies or browsing history. Profile labels are visible on screen. Manually added browser paths are saved for the current Windows user. To remove an entry, open **Add browser** and select **Remove from list**. The unpackaged uninstaller preserves these preferences.

For questions, email [contact@redratinhat.com](mailto:contact@redratinhat.com). Please omit private links and account names when reporting issues.

## Конфиденциальность

LinkPicker работает на компьютере. Приложение не требует учётной записи, не отправляет телеметрию, не хранит историю переходов и не обращается к серверам издателя.

В окне видны источник ссылки и названия профилей. После выбора браузер получает исходный адрес целиком, включая параметры и фрагмент. Дальше действуют правила браузера и сайта. При отмене LinkPicker не открывает ссылку.

Для формирования списка приложение проверяет регистрации Windows, значки программ, индексы профилей и наличие файлов профиля. Пароли, cookie и историю браузера оно не читает. Вручную добавленные пути к браузерам сохраняются для текущего пользователя Windows. Их можно убрать через меню «Добавить браузер». Удаление версии без MSIX сохраняет эти настройки.

Связаться с Red Rat in Hat можно по адресу [contact@redratinhat.com](mailto:contact@redratinhat.com). Пожалуйста, не присылайте личные ссылки и имена аккаунтов.
