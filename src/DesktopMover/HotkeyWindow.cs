using System.Runtime.InteropServices;
using DesktopMover.Core;

namespace DesktopMover;

/// <summary>An invisible window that owns the global hotkeys and receives WM_HOTKEY.</summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly Dictionary<int, DesktopAction> _actions = new();
    public event Action<DesktopAction>? Pressed;

    public HotkeyWindow() => CreateHandle(new CreateParams());

    /// <summary>Registers every binding; returns one sentence for each that Windows refused.</summary>
    public List<string> Register(IEnumerable<(Hotkey Keys, DesktopAction Action)> bindings)
    {
        UnregisterAll();
        var failed = new List<string>();
        var id = 1;
        foreach (var (keys, action) in bindings)
        {
            if (RegisterHotKey(Handle, id, (uint)keys.Mods | ModNoRepeat, (uint)keys.Vk))
            {
                _actions[id] = action;
                id++;
            }
            else
            {
                var why = Marshal.GetLastWin32Error() == ErrorHotkeyAlreadyRegistered ? "another program already uses it" : "Windows refused it";
                failed.Add($"{keys} ({action.Describe()}): {why}.");
            }
        }
        return failed;
    }

    public void UnregisterAll()
    {
        foreach (var id in _actions.Keys) UnregisterHotKey(Handle, id);
        _actions.Clear();
    }

    public int Count => _actions.Count;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && _actions.TryGetValue((int)m.WParam, out var a)) Pressed?.Invoke(a);
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        UnregisterAll();
        DestroyHandle();
    }
}
