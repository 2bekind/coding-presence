<img src="assets/coding-presence-mark.png" alt="" width="64" align="left">

# Coding Presence

Discord Rich Presence for Codex and OpenCode on Windows.

[Windows x64](https://github.com/2bekind/coding-presence/releases/latest/download/CodingPresence.Windows.x64.exe) · [Windows x86](https://github.com/2bekind/coding-presence/releases/latest/download/CodingPresence.Windows.x86.exe) · [All downloads](https://github.com/2bekind/coding-presence/releases) · [Русский](#русский)

## Usage

1. Download and run the executable. Look for the black Coding Presence icon with the white mark in the Windows notification area.
2. Left-click the icon to toggle sharing. Right-click for **Language**, **Start with Windows**, or **Quit**.
3. Open apps supply the icons. The active app takes priority, followed by whichever worked most recently. Between requests, Discord shows the most recent detected model for each open app. After 15 minutes of inactivity, the subtitle changes to **All agents are asleep…**. The timer starts with the first coding app and survives Discord and tray restarts while that session continues. Turning off sharing or closing both apps ends the session. Discord clears the activity when both apps close.

Runs in one tray process. Uses the local Discord desktop client and published app icons. Reads model and activity fields from the apps' local databases in read-only mode. Shares recognized model names and the display timer. Requires no account token and sends no chat contents, prompts, project names or file paths.

**Compatibility:** Windows 10 or 11 with .NET Framework 4.8, Discord Desktop, and a compatible Codex or OpenCode desktop installation. x64 and x86 binaries are provided. Windows 7/8 and native ARM64 are unverified. Support also depends on what your versions of Discord and the coding apps can run.

Build locally with PowerShell using the system C# compiler.

~~~powershell
.\build.ps1
~~~

## Support

[Report an issue](https://github.com/2bekind/coding-presence/issues/new/choose) · [Support the developer](https://github.com/2bekind/codex-switch#support-with-usdt)

## Русский

Coding Presence показывает в Discord, какое приложение открыто и с какой моделью идёт работа. Левый клик по значку Coding Presence в трее включает или выключает публикацию. Правый клик открывает меню языка, автозапуска и выхода. Таймер начинается с запуска первого приложения и сохраняется через перезапуски Discord и утилиты, пока продолжается та же сессия. Когда закрыты оба приложения, статус очищается. Если точное имя модели неизвестно, строка модели пропускается.

[Скачать Windows x64](https://github.com/2bekind/coding-presence/releases/latest/download/CodingPresence.Windows.x64.exe) · [Скачать Windows x86](https://github.com/2bekind/coding-presence/releases/latest/download/CodingPresence.Windows.x86.exe) · [Сообщить об ошибке](https://github.com/2bekind/coding-presence/issues/new/choose) · [Поддержать разработку](https://github.com/2bekind/codex-switch#support-with-usdt)

Исходный код доступен по лицензии [MIT](LICENSE). Иконки Codex и OpenCode принадлежат их владельцам и используются в карточке Discord.
