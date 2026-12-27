using System.Diagnostics;
using DesktopMover.Core;
using Microsoft.Win32;

namespace DesktopMover;

/// <summary>The tray icon and everything behind it.</summary>
internal sealed class TrayContext : ApplicationContext
{
    private readonly NotifyIcon _icon = new() { Icon = SystemIcons.Application, Visible = true, Text = "Desktop Mover" };
    private readonly HotkeyWindow _hotkeys = new();
    private readonly ToolStripMenuItem _statusItem = new() { Enabled = false };
    private readonly ToolStripMenuItem _pause = new("Pause hotkeys");
    private readonly ToolStripMenuItem _autostart = new("Start with Windows");
    private readonly string _settingsFile;
    private readonly string _exe;
    private readonly Support _support;
    private VirtualDesktops? _desktops;
    private Settings _settings = Settings.Default();
    private List<string> _problems = new();

    public TrayContext(string settingsFile, string exe, Support support)
    {
        _settingsFile = settingsFile;
        _exe = exe;
        _support = support;
        var menu = new ContextMenuStrip();
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_pause);
        menu.Items.Add("Show hotkeys", null, (_, _) => ShowHotkeys());
        menu.Items.Add("Edit settings", null, (_, _) => Process.Start(new ProcessStartInfo("notepad.exe", "\"" + _settingsFile + "\"") { UseShellExecute = true }));
        menu.Items.Add("Reload settings", null, (_, _) => Reload(showResult: true));
        menu.Items.Add(_autostart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        _icon.ContextMenuStrip = menu;
        _icon.DoubleClick += (_, _) => ShowHotkeys();

        _pause.Click += (_, _) => SetPaused(!_pause.Checked);
        _autostart.Checked = Autostart.PointsTo(Registry.CurrentUser.OpenSubKey(Autostart.RunKey)?.GetValue(Autostart.ValueName) as string, _exe);
        _autostart.Click += (_, _) => ToggleAutostart();
        _hotkeys.Pressed += OnPressed;

        if (_support.Set == null)
        {
            _statusItem.Text = "Not available on this Windows";
            Tell(_support.Message, ToolTipIcon.Warning);
            return;
        }
        try
        {
            _desktops = new VirtualDesktops(_support.Set);
            _statusItem.Text = _support.Level == SupportLevel.Untested ? "Running (untested Windows build)" : "Running";
        }
        catch (DesktopApiException ex)
        {
            _statusItem.Text = "Not available on this Windows";
            Tell(ex.Message + " Hotkeys are off. Look for a newer Desktop Mover version.", ToolTipIcon.Warning);
            return;
        }
        Reload(showResult: false);
    }

    private void Reload(bool showResult)
    {
        _settings = Settings.LoadOrCreate(_settingsFile, out var error);
        var (valid, problems) = _settings.Resolve();
        _problems = problems;
        if (error != null) _problems.Insert(0, error);
        if (_desktops != null && !_pause.Checked) _problems.AddRange(_hotkeys.Register(valid));
        if (_problems.Count > 0) Tell($"{_problems.Count} hotkey(s) could not be set. Open \"Show hotkeys\" for details.", ToolTipIcon.Warning);
        else if (showResult) Tell($"{_hotkeys.Count} hotkeys are on.", ToolTipIcon.Info);
    }

    private void SetPaused(bool paused)
    {
        _pause.Checked = paused;
        if (paused) _hotkeys.UnregisterAll();
        else Reload(showResult: false);
        _icon.Text = paused ? "Desktop Mover (paused)" : "Desktop Mover";
    }

    private void OnPressed(DesktopAction a)
    {
        if (_desktops == null) return;
        try
        {
            var count = _desktops.Count();
            var current = _desktops.CurrentIndex();
            var target = DesktopMath.Target(a, current, count, _settings.Wrap, out var reason);
            if (target == null) { Tell(reason, ToolTipIcon.Info); return; }
            if (a.Kind == ActionKind.JumpTo) _desktops.SwitchTo(target.Value);
            else _desktops.MoveWindow(VirtualDesktops.Foreground(), target.Value, _settings.FollowWindow);
        }
        catch (DesktopApiException ex) { Tell(ex.Message, ToolTipIcon.Warning); }
    }

    private void ToggleAutostart()
    {
        using var key = Registry.CurrentUser.CreateSubKey(Autostart.RunKey);
        if (_autostart.Checked) key.DeleteValue(Autostart.ValueName, throwOnMissingValue: false);
        else key.SetValue(Autostart.ValueName, Autostart.Command(_exe));
        _autostart.Checked = !_autostart.Checked;
    }

    private void ShowHotkeys()
    {
        var lines = new List<string> { _support.Message, "" };
        foreach (var (keys, action) in _settings.Resolve().Valid) lines.Add($"{keys,-24} {action.Describe()}");
        lines.Add("");
        lines.Add($"After moving, go with the window: {(_settings.FollowWindow ? "yes" : "no")}. Wrap around at the ends: {(_settings.Wrap ? "yes" : "no")}.");
        if (_problems.Count > 0) { lines.Add(""); lines.Add("Not set:"); lines.AddRange(_problems.Select(p => "- " + p)); }
        lines.Add("");
        lines.Add("Settings file: " + _settingsFile);
        MessageBox.Show(string.Join(Environment.NewLine, lines), "Desktop Mover hotkeys");
    }

    private void Tell(string text, ToolTipIcon icon) => _icon.ShowBalloonTip(4000, "Desktop Mover", text, icon);

    protected override void ExitThreadCore()
    {
        _hotkeys.Dispose();
        _desktops?.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        base.ExitThreadCore();
    }
}
