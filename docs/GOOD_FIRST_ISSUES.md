# Good first issues

1. **A real tray icon.** Replace the default application icon with a small desktop-arrows icon (an .ico in the project).
2. **Show the desktop number.** After a move or jump, show "Desktop 3" briefly near the tray (a balloon or a small fading window).
3. **Move to a new desktop.** An action that creates a desktop at the end and moves the window there.
4. **Pin to all desktops.** A hotkey that shows the window on every desktop (needs the pinned-apps part of the internal API, per build).
5. **Settings window.** A small form to change keys instead of editing JSON, using the Core `Settings` class.
6. **Startup check.** If the build is "Untested", run one harmless call (count desktops) at start and report the result in Show hotkeys.
