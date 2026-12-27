namespace DesktopMover.Core;

/// <summary>
/// The interface IDs of Windows' internal virtual-desktop API. Microsoft does not
/// publish this API and changes these IDs between Windows versions, so every
/// version this program knows is listed here and nowhere else.
/// </summary>
public sealed record InterfaceSet(string Name, Guid VirtualDesktop, Guid ManagerInternal, Guid ViewCollection);

public enum SupportLevel { Supported, Untested, Unsupported }

public sealed record Support(SupportLevel Level, InterfaceSet? Set, string Message);

public static class Builds
{
    public static readonly Guid ClsidImmersiveShell = new("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    public static readonly Guid ClsidManagerInternal = new("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
    public static readonly Guid IidServiceProvider = new("6D5140C1-7436-11CE-8034-00AA006009FA");
    public static readonly Guid IidObjectArray = new("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9");

    private static readonly Guid ViewCollection = new("1841C6D7-4F9D-42C0-AF41-8747538F10E5");

    public static readonly InterfaceSet Windows10 = new("Windows 10",
        new("FF72FFDD-BE7E-43FC-9C03-AD81681E88E4"), new("F31574D6-B682-4CDC-BD56-1827860ABEC6"), ViewCollection);

    public static readonly InterfaceSet Windows11 = new("Windows 11 (January 2024 update and later)",
        new("3F07F4BE-B107-441A-AF0F-39D82529072C"), new("53F5CA0B-158F-4124-900C-057158060B27"), ViewCollection);

    /// <summary>The newest build the table was checked against.</summary>
    public const int NewestKnownBuild = 26100;

    /// <summary>Picks the interface IDs for a Windows build (CurrentBuildNumber) and update revision (UBR).</summary>
    public static Support Lookup(int build, int ubr, bool isServer = false)
    {
        if (isServer && build < 26100)
            return new(SupportLevel.Unsupported, null, $"Windows Server build {build} is not supported.");
        if (build >= 17763 && build <= 19045)
            return new(SupportLevel.Supported, Windows10, $"Windows 10 build {build}.{ubr}.");
        if (build is 22621 or 22631)
        {
            if (ubr >= 3085) return new(SupportLevel.Supported, Windows11, $"Windows 11 build {build}.{ubr}.");
            return new(SupportLevel.Unsupported, null,
                $"Windows 11 build {build}.{ubr} is older than the January 2024 update (.3085). Install the latest updates in Settings > Windows Update and start the program again.");
        }
        if (build == 22000)
            return new(SupportLevel.Unsupported, null, "Windows 11 21H2 (build 22000) is not supported. Updating to a newer Windows 11 version makes it work.");
        if (build >= 26100 && build <= NewestKnownBuild + 199)
            return new(SupportLevel.Supported, Windows11, $"Windows 11 build {build}.{ubr}.");
        if (build > NewestKnownBuild)
            return new(SupportLevel.Untested, Windows11,
                $"Windows build {build} is newer than the ones this version was checked on. It will try, and stop safely if Windows has changed the API.");
        return new(SupportLevel.Unsupported, null, $"Windows build {build} is not supported (Windows 10 1809 or later, or Windows 11, is needed).");
    }
}
