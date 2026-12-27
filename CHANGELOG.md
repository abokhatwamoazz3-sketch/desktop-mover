# Changelog

## 0.1.0 (first release)

- Hotkeys to move the active window to the desktop on the left/right or to desktop 1-9, and to go to desktop 1-9.
- Defaults that avoid Windows' own shortcuts; keys, following the window and wrapping set in a JSON file.
- Interface IDs per Windows build in one table: Windows 10 1809-22H2, Windows 11 22H2/23H2 (January 2024 update and later), 24H2 and 25H2.
- Stops safely with a message when Windows does not recognise the interface ID.
- Tray menu with pause, hotkey list, settings, start with Windows; `--uninstall` removes everything it wrote.
