# Contributing to desktop-mover

The goal: **one key press moves a window, and an unknown Windows version never crashes anything.**

## When a Windows update breaks it

1. Find the new interface IDs for `IVirtualDesktop` and `IVirtualDesktopManagerInternal` (and `IApplicationViewCollection` if it changed). Public projects that track them are a good start; check them on a real PC with that build.
2. Check that the first seven methods of `IVirtualDesktopManagerInternal` are still, in order: GetCount, MoveViewToDesktop, CanViewMoveDesktops, GetCurrentDesktop, GetDesktops, GetAdjacentDesktop, SwitchDesktop. If the order or parameters changed, `VirtualDesktops.cs` needs a new code path, not just new IDs.
3. Add an `InterfaceSet` and the build range to `Builds.Lookup`, with a test in `tests/`.
4. In the pull request, say which build and update (`winver`) you tried it on.

## Other code

- Logic goes in `DesktopMover.Core` (no Windows calls) with a test.
- New default keys must not be in [Microsoft's list of Windows shortcuts](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts); a test checks the known ones.
- Anything new written to the registry or disk must also be removed by `--uninstall`.

```
dotnet test tests/DesktopMover.Tests
dotnet build DesktopMover.sln
```
