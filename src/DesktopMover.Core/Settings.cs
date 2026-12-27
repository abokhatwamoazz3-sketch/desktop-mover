using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopMover.Core;

public enum ActionKind { MoveLeft, MoveRight, MoveTo, JumpTo }

/// <summary>What a hotkey does. MoveTo and JumpTo carry a desktop number from 1.</summary>
public readonly record struct DesktopAction(ActionKind Kind, int Desktop = 0)
{
    public override string ToString() => Kind is ActionKind.MoveTo or ActionKind.JumpTo ? $"{Kind}{Desktop}" : Kind.ToString();

    public static bool TryParse(string? text, out DesktopAction action)
    {
        action = default;
        var t = (text ?? "").Trim();
        if (t.Equals("MoveLeft", StringComparison.OrdinalIgnoreCase)) { action = new(ActionKind.MoveLeft); return true; }
        if (t.Equals("MoveRight", StringComparison.OrdinalIgnoreCase)) { action = new(ActionKind.MoveRight); return true; }
        foreach (var (prefix, kind) in new[] { ("MoveTo", ActionKind.MoveTo), ("JumpTo", ActionKind.JumpTo) })
        {
            if (t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && int.TryParse(t[prefix.Length..], out var n) && n is >= 1 and <= 20)
            {
                action = new(kind, n);
                return true;
            }
        }
        return false;
    }

    public string Describe() => Kind switch
    {
        ActionKind.MoveLeft => "Move the window to the desktop on the left",
        ActionKind.MoveRight => "Move the window to the desktop on the right",
        ActionKind.MoveTo => $"Move the window to desktop {Desktop}",
        _ => $"Go to desktop {Desktop}",
    };
}

public sealed class Binding
{
    public string Action { get; set; } = "";
    public string Keys { get; set; } = "";
}

public sealed class Settings
{
    /// <summary>After moving a window, go to its new desktop with it.</summary>
    public bool FollowWindow { get; set; } = true;

    /// <summary>Moving left from the first desktop goes to the last one, and the other way round.</summary>
    public bool Wrap { get; set; }

    public List<Binding> Bindings { get; set; } = new();

    /// <summary>
    /// The default keys. Windows itself uses Win+Ctrl+Left/Right (switch desktop),
    /// Win+Ctrl+number (taskbar app) and Win+Ctrl+Shift+number (taskbar app as administrator),
    /// so those are avoided.
    /// </summary>
    public static Settings Default()
    {
        var s = new Settings();
        s.Bindings.Add(new Binding { Action = "MoveLeft", Keys = "Win+Ctrl+Shift+Left" });
        s.Bindings.Add(new Binding { Action = "MoveRight", Keys = "Win+Ctrl+Shift+Right" });
        for (var i = 1; i <= 9; i++) s.Bindings.Add(new Binding { Action = $"MoveTo{i}", Keys = $"Win+Alt+Shift+{i}" });
        for (var i = 1; i <= 9; i++) s.Bindings.Add(new Binding { Action = $"JumpTo{i}", Keys = $"Win+Ctrl+Alt+{i}" });
        return s;
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string FilePath(string appData) => Path.Combine(appData, "DesktopMover", "settings.json");

    /// <summary>Loads the file, or writes the defaults first if there is none.</summary>
    public static Settings LoadOrCreate(string file, out string? error)
    {
        error = null;
        if (!File.Exists(file))
        {
            var d = Default();
            d.Save(file);
            return d;
        }
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), Json) ?? Default();
        }
        catch (JsonException ex)
        {
            error = $"The settings file has a mistake ({ex.Message}). The default keys are used until it is fixed.";
            return Default();
        }
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
    }

    /// <summary>The bindings that can be used, and a plain sentence for each one that cannot.</summary>
    public (List<(Hotkey Keys, DesktopAction Action)> Valid, List<string> Problems) Resolve()
    {
        var valid = new List<(Hotkey, DesktopAction)>();
        var problems = new List<string>();
        var seen = new Dictionary<Hotkey, string>();
        foreach (var b in Bindings)
        {
            if (!DesktopAction.TryParse(b.Action, out var a)) { problems.Add($"'{b.Action}' is not an action (use MoveLeft, MoveRight, MoveTo1 to MoveTo20, JumpTo1 to JumpTo20)."); continue; }
            if (!Hotkey.TryParse(b.Keys, out var h, out var err)) { problems.Add($"{a}: {err}"); continue; }
            if (h.Mods == Mods.None) { problems.Add($"{a}: {h} has no modifier key, so it would block normal typing."); continue; }
            if (seen.TryGetValue(h, out var other)) { problems.Add($"{h} is set for both {other} and {a}; the first one is used."); continue; }
            seen[h] = a.ToString();
            valid.Add((h, a));
        }
        return (valid, problems);
    }
}

public static class DesktopMath
{
    /// <summary>
    /// The 0-based desktop an action goes to, or null with a reason when there is none
    /// (already at the edge, or no desktop with that number).
    /// </summary>
    public static int? Target(DesktopAction action, int current, int count, bool wrap, out string reason)
    {
        reason = "";
        if (count <= 0 || current < 0 || current >= count) { reason = "Windows did not report the desktops."; return null; }
        switch (action.Kind)
        {
            case ActionKind.MoveLeft:
                if (current > 0) return current - 1;
                if (wrap && count > 1) return count - 1;
                reason = count == 1 ? "There is only one desktop. Press Win+Ctrl+D to add one." : "This is already the first desktop.";
                return null;
            case ActionKind.MoveRight:
                if (current < count - 1) return current + 1;
                if (wrap && count > 1) return 0;
                reason = count == 1 ? "There is only one desktop. Press Win+Ctrl+D to add one." : "This is already the last desktop.";
                return null;
            default:
                var t = action.Desktop - 1;
                if (t >= count) { reason = $"There is no desktop {action.Desktop}; you have {count}."; return null; }
                if (t == current) { reason = action.Kind == ActionKind.JumpTo ? $"You are already on desktop {action.Desktop}." : $"The window is already on desktop {action.Desktop}."; return null; }
                return t;
        }
    }
}

public static class Autostart
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "DesktopMover";

    public static string Command(string exePath) => "\"" + exePath + "\"";

    /// <summary>True when the Run value starts this very program file.</summary>
    public static bool PointsTo(string? value, string exePath) =>
        value != null && value.Trim().Trim('"').Equals(exePath, StringComparison.OrdinalIgnoreCase);
}
