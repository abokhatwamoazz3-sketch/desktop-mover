# desktop-mover

**Move the window you are using to another virtual desktop with one key press.** Windows lets you switch desktops with Win+Ctrl+Left/Right, but moving a window there means opening Task View and dragging it. Desktop Mover adds the missing hotkeys (asked for in [PowerToys #16](https://github.com/microsoft/PowerToys/issues/16) and [#19](https://github.com/microsoft/PowerToys/issues/19)):

| Keys | What happens |
|---|---|
| Win+Ctrl+Shift+Left / Right | Move the window to the desktop on the left / right, and go with it |
| Win+Alt+Shift+1 ... 9 | Move the window to desktop 1 ... 9, and go with it |
| Win+Ctrl+Alt+1 ... 9 | Go to desktop 1 ... 9 |

These defaults avoid every combination Microsoft lists for Windows itself (Win+Ctrl+number and Win+Ctrl+Shift+number open taskbar apps, for example). Change any of them in the settings file.

It runs as a small icon next to the clock: **Pause hotkeys**, **Show hotkeys**, **Edit settings**, **Reload settings**, **Start with Windows**, **Exit**.

## Download

Get `desktop-mover-windows.zip` from the [latest release](https://github.com/abokhatwamoazz3-sketch/desktop-mover/releases/latest), unzip it anywhere, and double-click `Start.bat`. Nothing to install: .NET is built into the .exe.

## Which Windows it works on

Microsoft gives programs a public way to move a window between desktops, `IVirtualDesktopManager.MoveWindowToDesktop`, but it only works for the program's **own** windows ([documentation](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ivirtualdesktopmanager-movewindowtodesktop)). Moving another app's window needs Explorer's internal desktop service, which Microsoft does not document and changes between versions. Every tool that does this uses that internal service.

Desktop Mover keeps the version-specific IDs in **one table** ([`Builds.cs`](src/DesktopMover.Core/Builds.cs)):

| Windows | Build | Status |
|---|---|---|
| Windows 10, 1809 to 22H2 | 17763 to 19045 | supported |
| Windows 11 22H2 / 23H2 with the January 2024 update or later | 22621.3085+, 22631.3085+ | supported |
| Windows 11 24H2 and 25H2 | 26100 to 26299 | supported |
| Windows 11 21H2, and 22H2 / 23H2 before January 2024 | 22000, 22621/22631 below .3085 | not supported: install Windows updates |
| Newer builds | above 26299 | tried, and stops safely if Windows changed the API |
| Windows Server before 2025 | | not supported |

**Fails safely.** Before calling anything, Desktop Mover asks Explorer for the interface by the ID in the table. If Windows changed the API, that request is refused, Desktop Mover shows a message and turns its hotkeys off. It never calls into an object it does not recognise. If an update breaks it, please open an issue with your build number.

The interface IDs come from public research by others (MScholtes/VirtualDesktop and Ciantic/VirtualDesktopAccessor document them). The code here is written from scratch.

## Settings

`%APPDATA%\DesktopMover\settings.json`, made on first start. Comments are allowed.

```json
{
  "FollowWindow": true,   // after moving, go to the window's new desktop
  "Wrap": false,          // moving left from the first desktop goes to the last
  "Bindings": [
    { "Action": "MoveLeft",  "Keys": "Win+Ctrl+Shift+Left" },
    { "Action": "MoveTo3",   "Keys": "Win+Alt+Shift+3" },
    { "Action": "JumpTo3",   "Keys": "Win+Ctrl+Alt+3" }
  ]
}
```

Actions: `MoveLeft`, `MoveRight`, `MoveTo1` to `MoveTo20`, `JumpTo1` to `JumpTo20`. After editing, pick **Reload settings**. If another program already holds one of the keys, **Show hotkeys** says which one could not be set.

## Install and remove

Needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

1. Download `desktop-mover-win-x64` from the latest successful **build** run under Actions, or build it (below). Put the folder somewhere permanent, for example `%LOCALAPPDATA%\Programs\DesktopMover`.
2. Run `DesktopMover.exe`. Tick **Start with Windows** in the tray menu if you want it every day.

**Uninstall:** pick **Exit**, then run `DesktopMover.exe --uninstall`. It removes the `DesktopMover` value under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run` and the `%APPDATA%\DesktopMover` folder. Then delete the program folder. Nothing else is written.

## Build

```
dotnet publish src/DesktopMover/DesktopMover.csproj -c Release -r win-x64 --self-contained false -o publish
```

## What it cannot do

- It depends on an undocumented Windows API. A Windows update can stop it until the table is updated (it then says so and does nothing).
- Desktop names and creating or deleting desktops are left to Windows (Win+Ctrl+D, Win+Ctrl+F4).
- Some windows cannot be moved at all, such as the desktop and the taskbar. It says so instead of failing silently.
- It moves windows of programs running as administrator only if Windows allows it; that has not been tested yet.

## Project layout

```
src/DesktopMover.Core/   no Windows calls: the build table, actions, settings, desktop math, key parsing
src/DesktopMover/        the Windows app: internal desktop API through COM vtables, hotkeys, tray icon
tests/                   xUnit tests for Core
```

```
dotnet test tests/DesktopMover.Tests
```

## License

MIT. See [LICENSE](LICENSE).
