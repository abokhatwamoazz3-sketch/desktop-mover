using DesktopMover.Core;
using Xunit;

namespace DesktopMover.Tests;

public class BuildTableTests
{
    [Theory]
    [InlineData(17763, 0)]
    [InlineData(19045, 5487)]
    public void Windows_10_uses_the_windows_10_ids(int build, int ubr)
    {
        var s = Builds.Lookup(build, ubr);
        Assert.Equal(SupportLevel.Supported, s.Level);
        Assert.Same(Builds.Windows10, s.Set);
    }

    [Theory]
    [InlineData(22621, 3085)]
    [InlineData(22631, 4890)]
    [InlineData(26100, 2605)]
    [InlineData(26200, 7000)]
    public void Current_windows_11_uses_the_windows_11_ids(int build, int ubr)
    {
        var s = Builds.Lookup(build, ubr);
        Assert.Equal(SupportLevel.Supported, s.Level);
        Assert.Same(Builds.Windows11, s.Set);
    }

    [Fact]
    public void Windows_11_before_the_january_2024_update_asks_for_updates()
    {
        var s = Builds.Lookup(22631, 3007);
        Assert.Equal(SupportLevel.Unsupported, s.Level);
        Assert.Null(s.Set);
        Assert.Contains("Windows Update", s.Message);
    }

    [Theory]
    [InlineData(17134, false)]
    [InlineData(22000, false)]
    [InlineData(20348, true)]
    [InlineData(19045, true)]
    public void Unsupported_builds_get_no_ids(int build, bool server)
    {
        var s = Builds.Lookup(build, 0, server);
        Assert.Equal(SupportLevel.Unsupported, s.Level);
        Assert.Null(s.Set);
        Assert.False(string.IsNullOrWhiteSpace(s.Message));
    }

    [Fact]
    public void Newer_builds_are_tried_but_flagged()
    {
        var s = Builds.Lookup(27000, 1);
        Assert.Equal(SupportLevel.Untested, s.Level);
        Assert.Same(Builds.Windows11, s.Set);
        Assert.Contains("stop safely", s.Message);
    }

    [Fact]
    public void Each_set_has_its_own_desktop_ids()
    {
        Assert.NotEqual(Builds.Windows10.VirtualDesktop, Builds.Windows11.VirtualDesktop);
        Assert.NotEqual(Builds.Windows10.ManagerInternal, Builds.Windows11.ManagerInternal);
        Assert.Equal(Builds.Windows10.ViewCollection, Builds.Windows11.ViewCollection);
        Assert.NotEqual(Guid.Empty, Builds.ClsidImmersiveShell);
    }
}

public class ActionTests
{
    [Theory]
    [InlineData("MoveLeft", ActionKind.MoveLeft, 0)]
    [InlineData("moveright", ActionKind.MoveRight, 0)]
    [InlineData("MoveTo3", ActionKind.MoveTo, 3)]
    [InlineData("JumpTo12", ActionKind.JumpTo, 12)]
    public void Parses_actions(string text, ActionKind kind, int n)
    {
        Assert.True(DesktopAction.TryParse(text, out var a));
        Assert.Equal(new DesktopAction(kind, n), a);
        Assert.True(DesktopAction.TryParse(a.ToString(), out var again));
        Assert.Equal(a, again);
    }

    [Theory]
    [InlineData("")]
    [InlineData("MoveTo0")]
    [InlineData("MoveTo21")]
    [InlineData("Teleport")]
    public void Rejects_unknown_actions(string text) => Assert.False(DesktopAction.TryParse(text, out _));
}

public class SettingsTests
{
    private static readonly string[] WindowsOwn =
    {
        "Win+Ctrl+Left", "Win+Ctrl+Right", "Win+Ctrl+D", "Win+Ctrl+F4", "Win+Ctrl+Shift+B",
        "Win+Ctrl+{n}", "Win+Ctrl+Shift+{n}", "Win+Alt+{n}", "Win+Shift+{n}", "Win+{n}",
        "Win+Shift+Left", "Win+Shift+Right",
    };

    [Fact]
    public void Defaults_are_all_valid_and_avoid_windows_own_shortcuts()
    {
        var (valid, problems) = Settings.Default().Resolve();
        Assert.Empty(problems);
        Assert.Equal(20, valid.Count);
        var reserved = WindowsOwn.SelectMany(k => k.Contains("{n}") ? Enumerable.Range(0, 10).Select(i => k.Replace("{n}", i.ToString())) : new[] { k })
                                 .Select(Hotkey.Parse).ToHashSet();
        Assert.DoesNotContain(valid, v => reserved.Contains(v.Keys));
        // Ctrl+Alt+Shift+Win is the Office key: never use all four.
        Assert.DoesNotContain(valid, v => v.Keys.Mods == (Mods.Win | Mods.Ctrl | Mods.Alt | Mods.Shift));
    }

    [Fact]
    public void Problems_are_explained_and_the_rest_still_works()
    {
        var s = new Settings();
        s.Bindings.Add(new Binding { Action = "MoveLeft", Keys = "Win+Ctrl+Shift+Left" });
        s.Bindings.Add(new Binding { Action = "Fly", Keys = "Win+Ctrl+Shift+F" });
        s.Bindings.Add(new Binding { Action = "MoveTo2", Keys = "Win+Banana" });
        s.Bindings.Add(new Binding { Action = "MoveTo3", Keys = "F9" });
        s.Bindings.Add(new Binding { Action = "MoveRight", Keys = "win+shift+ctrl+left" });
        var (valid, problems) = s.Resolve();
        Assert.Single(valid);
        Assert.Equal(4, problems.Count);
        Assert.Contains(problems, p => p.Contains("'Fly' is not an action"));
        Assert.Contains(problems, p => p.Contains("Unknown key 'Banana'"));
        Assert.Contains(problems, p => p.Contains("no modifier"));
        Assert.Contains(problems, p => p.Contains("set for both MoveLeft and MoveRight"));
    }

    [Fact]
    public void First_start_writes_the_defaults_and_they_load_back()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dm-" + Guid.NewGuid().ToString("N"));
        var file = Settings.FilePath(dir);
        try
        {
            var a = Settings.LoadOrCreate(file, out var e1);
            Assert.Null(e1);
            Assert.True(File.Exists(file));
            a.Wrap = true;
            a.Save(file);
            var b = Settings.LoadOrCreate(file, out var e2);
            Assert.Null(e2);
            Assert.True(b.Wrap);
            Assert.Equal(a.Bindings.Count, b.Bindings.Count);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_broken_file_falls_back_to_defaults_with_a_message()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dm-" + Guid.NewGuid().ToString("N"));
        var file = Settings.FilePath(dir);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "{ \"Wrap\": tru ");
        try
        {
            var s = Settings.LoadOrCreate(file, out var error);
            Assert.NotNull(error);
            Assert.Contains("mistake", error);
            Assert.Equal(20, s.Bindings.Count);
            Assert.Equal("{ \"Wrap\": tru ", File.ReadAllText(file)); // the user's file is left for them to fix
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dm-" + Guid.NewGuid().ToString("N"));
        var file = Settings.FilePath(dir);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "{ // mine\n \"FollowWindow\": false, \"Bindings\": [ { \"Action\": \"JumpTo1\", \"Keys\": \"Win+Ctrl+Alt+1\" }, ], }");
        try
        {
            var s = Settings.LoadOrCreate(file, out var error);
            Assert.Null(error);
            Assert.False(s.FollowWindow);
            Assert.Single(s.Bindings);
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class DesktopMathTests
{
    private static int? T(string action, int current, int count, bool wrap, out string reason)
    {
        Assert.True(DesktopAction.TryParse(action, out var a));
        return DesktopMath.Target(a, current, count, wrap, out reason);
    }

    [Fact]
    public void Moves_left_and_right()
    {
        Assert.Equal(1, T("MoveLeft", 2, 4, false, out _));
        Assert.Equal(3, T("MoveRight", 2, 4, false, out _));
    }

    [Fact]
    public void Stops_at_the_ends_unless_wrapping()
    {
        Assert.Null(T("MoveLeft", 0, 4, false, out var r1));
        Assert.Equal("This is already the first desktop.", r1);
        Assert.Equal(3, T("MoveLeft", 0, 4, true, out _));
        Assert.Null(T("MoveRight", 3, 4, false, out var r2));
        Assert.Equal("This is already the last desktop.", r2);
        Assert.Equal(0, T("MoveRight", 3, 4, true, out _));
    }

    [Fact]
    public void One_desktop_explains_how_to_add_another()
    {
        Assert.Null(T("MoveRight", 0, 1, true, out var r));
        Assert.Contains("Win+Ctrl+D", r);
    }

    [Fact]
    public void Numbered_desktops()
    {
        Assert.Equal(2, T("MoveTo3", 0, 4, false, out _));
        Assert.Null(T("MoveTo5", 0, 4, false, out var r));
        Assert.Equal("There is no desktop 5; you have 4.", r);
        Assert.Null(T("JumpTo1", 0, 4, false, out var r2));
        Assert.Equal("You are already on desktop 1.", r2);
        Assert.Null(T("JumpTo2", -1, 4, false, out var r3));
        Assert.Contains("did not report", r3);
    }
}

public class AutostartAndKeyTests
{
    [Fact]
    public void Run_value_quotes_the_path_and_is_recognised()
    {
        var exe = @"C:\Users\Sam\Apps\DesktopMover\DesktopMover.exe";
        var v = Autostart.Command(exe);
        Assert.Equal("\"" + exe + "\"", v);
        Assert.True(Autostart.PointsTo(v, exe));
        Assert.False(Autostart.PointsTo(@"""C:\Other\DesktopMover.exe""", exe));
        Assert.False(Autostart.PointsTo(null, exe));
    }

    [Theory]
    [InlineData("Win+Ctrl+Shift+Left", "Win+Ctrl+Shift+Left")]
    [InlineData("shift+alt+win+3", "Win+Alt+Shift+3")]
    public void Key_text_is_normalised(string input, string expected) => Assert.Equal(expected, Hotkey.Parse(input).ToString());
}
