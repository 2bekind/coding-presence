<img src="assets/coding-presence-mark.png" alt="" width="64" align="left">

# Coding Presence

Discord Rich Presence for Codex and OpenCode on Windows.

[Windows x64](https://github.com/2bekind/coding-presence/releases/latest/download/CodingPresence-2.0.0-Windows-x64.zip) · [All downloads](https://github.com/2bekind/coding-presence/releases) · [Русский](#русский)

## Usage

1. Extract the archive and run CodingPresence.exe. Keep the two executables together. To upgrade, quit the previous tray version first. Look for the black Coding Presence icon with the white mark in the Windows notification area.
2. Left-click the tray icon to open the dashboard. Right-click for the Discord toggle or Quit. Language and startup controls are in Settings.
3. Open apps supply the icons. The active app takes priority, followed by whichever worked most recently. Between requests, Discord shows the most recent detected model for each open app. After 15 minutes of inactivity, the subtitle changes to **All agents are asleep…**. The second line shows applicable badges. The timer starts with the first coding app and survives Discord and tray restarts while that session continues. Turning off sharing or closing both apps ends the session. Discord clears the activity when both apps close.

The Tauri tray app uses an accompanying local activity engine. Uses the local Discord desktop client and published app icons. Reads model and activity fields from the apps' local databases in read-only mode. Shares recognized model names and the display timer. Requires no account token and sends no chat contents, prompts, project names or file paths.

**Compatibility:** Windows 10 or 11 with .NET Framework 4.8, Discord Desktop, and a compatible Codex or OpenCode desktop installation. The 2.0 desktop archive targets x64 and requires WebView2. Windows 7/8 and native ARM64 are unverified. Support also depends on what your versions of Discord and the coding apps can run.

Build locally with PowerShell, Node.js, Rust/MSVC and the system C# compiler.

~~~powershell
.\build-desktop.ps1
~~~

## Models and badges

Right-click the tray icon to open model personalization, the achievement collection, usage statistics, or the live preview. Badge names and short names are shared only when visible. Descriptions stay in the app. Discord can show a short list of badge names on the image tooltip.

Usage tracking starts when the profile is created. It counts agent work intervals from local metadata. Concurrent work is counted once in combined totals. Calendar days use the current Windows time zone.

[Achievement guide](https://2bekind.github.io/coding-presence/achievements/)

Achievement percentages count participating installations that earned a badge at least once. Participation is off by default. When enabled in Settings, the desktop app shares a random installation ID and the IDs of earned achievements with the community statistics service. Turning it off withdraws that installation's contribution when the service is reachable.

## Support

[Report an issue](https://github.com/2bekind/coding-presence/issues/new/choose) · [Support the developer](https://github.com/2bekind/codex-switch#support-with-usdt)

## Русский

Coding Presence показывает в Discord, какое приложение открыто и с какой моделью идёт работа. Левый клик по значку открывает главное окно. Правый клик открывает меню с переключателем публикации и выходом. Язык и автозапуск доступны в настройках. Таймер начинается с запуска первого приложения и сохраняется через перезапуски Discord и утилиты, пока продолжается та же сессия. Когда закрыты оба приложения, статус очищается. Если точное имя модели неизвестно, строка модели пропускается.

[Скачать Windows x64](https://github.com/2bekind/coding-presence/releases/latest/download/CodingPresence-2.0.0-Windows-x64.zip) · [Сообщить об ошибке](https://github.com/2bekind/coding-presence/issues/new/choose) · [Поддержать разработку](https://github.com/2bekind/codex-switch#support-with-usdt)

Исходный код доступен по лицензии [MIT](LICENSE). Иконки Codex и OpenCode принадлежат их владельцам и используются в карточке Discord.
