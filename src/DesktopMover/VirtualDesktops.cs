using System.Runtime.InteropServices;
using DesktopMover.Core;

namespace DesktopMover;

/// <summary>
/// Talks to Explorer's internal virtual-desktop service.
///
/// The public IVirtualDesktopManager.MoveWindowToDesktop only moves windows that
/// belong to the calling program, so moving another app's window needs the
/// internal IVirtualDesktopManagerInternal. Its interface IDs change between
/// Windows versions; they come from the table in DesktopMover.Core.Builds.
///
/// Calls go straight through the COM vtable by slot number. Only the first
/// seven methods are used, and those slots are the same on every supported
/// version. If Windows changes the API, asking for the interface ID fails
/// (E_NOINTERFACE) and the program stops with a message: nothing is called
/// on an object it does not recognise.
/// </summary>
internal sealed unsafe class VirtualDesktops : IDisposable
{
    // IVirtualDesktopManagerInternal slots (0-2 are IUnknown).
    private const int SlotGetCount = 3;
    private const int SlotMoveViewToDesktop = 4;
    private const int SlotGetDesktops = 7;
    private const int SlotSwitchDesktop = 9;
    private const int SlotGetCurrentDesktop = 6;
    // IApplicationViewCollection
    private const int SlotGetViewForHwnd = 6;
    // IVirtualDesktop
    private const int SlotGetId = 4;
    // IObjectArray
    private const int SlotArrayGetCount = 3;
    private const int SlotArrayGetAt = 4;
    // IServiceProvider
    private const int SlotQueryService = 3;

    private const uint ClsctxLocalServer = 4;
    private const int GaRootOwner = 3;

    private readonly InterfaceSet _set;
    private IntPtr _manager;
    private IntPtr _views;

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid clsid, IntPtr outer, uint context, in Guid iid, out IntPtr ppv);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, int flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    public VirtualDesktops(InterfaceSet set)
    {
        _set = set;
        Connect();
    }

    private void Connect()
    {
        Release();
        Check(CoCreateInstance(Builds.ClsidImmersiveShell, IntPtr.Zero, ClsctxLocalServer, Builds.IidServiceProvider, out var shell), "open the Windows shell");
        try
        {
            _manager = QueryService(shell, Builds.ClsidManagerInternal, _set.ManagerInternal, "the virtual desktop service");
            _views = QueryService(shell, _set.ViewCollection, _set.ViewCollection, "the window list");
        }
        finally { Marshal.Release(shell); }
    }

    private static IntPtr QueryService(IntPtr provider, Guid service, Guid iid, string what)
    {
        IntPtr result;
        var hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, Guid*, IntPtr*, int>)Vtbl(provider)[SlotQueryService])(provider, &service, &iid, &result);
        if (hr < 0)
            throw new DesktopApiException($"Windows did not give access to {what} (0x{hr:X8}). This Windows version has probably changed its internal desktop API.");
        return result;
    }

    private static IntPtr* Vtbl(IntPtr obj) => *(IntPtr**)obj;

    private static void Check(int hr, string what) => Throw(hr, what);

    /// <summary>Runs an action; if Explorer restarted meanwhile, connects again once and retries.</summary>
    private T Retry<T>(Func<T> f)
    {
        try { return f(); }
        catch (DesktopApiException ex) when (ex.HResult is unchecked((int)0x80010108) or unchecked((int)0x800706BA))
        {
            Connect();
            return f();
        }
    }

    public int Count() => Retry(() =>
    {
        int n;
        var hr = ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Vtbl(_manager)[SlotGetCount])(_manager, &n);
        Throw(hr, "count the desktops");
        return n;
    });

    /// <summary>The 0-based number of the desktop on screen now.</summary>
    public int CurrentIndex() => Retry(() =>
    {
        IntPtr current;
        Throw(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Vtbl(_manager)[SlotGetCurrentDesktop])(_manager, &current), "find the current desktop");
        try
        {
            var id = IdOf(current);
            var desktops = DesktopIds();
            return desktops.IndexOf(id);
        }
        finally { Marshal.Release(current); }
    });

    private static Guid IdOf(IntPtr desktop)
    {
        Guid id;
        Throw(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, int>)Vtbl(desktop)[SlotGetId])(desktop, &id), "read a desktop's ID");
        return id;
    }

    private List<Guid> DesktopIds()
    {
        var ids = new List<Guid>();
        WithDesktops((array, n) => { for (var i = 0; i < n; i++) ids.Add(WithDesktop(array, i, IdOf)); });
        return ids;
    }

    /// <summary>Gets the list of desktops (an IObjectArray) and its length, and releases it afterwards.</summary>
    private void WithDesktops(Action<IntPtr, int> body)
    {
        IntPtr array;
        Throw(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Vtbl(_manager)[SlotGetDesktops])(_manager, &array), "list the desktops");
        try
        {
            uint n;
            Throw(((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Vtbl(array)[SlotArrayGetCount])(array, &n), "count the desktops");
            body(array, (int)n);
        }
        finally { Marshal.Release(array); }
    }

    /// <summary>Opens desktop number index (0-based) as IVirtualDesktop. Asking for the build's interface ID is the safety check.</summary>
    private T WithDesktop<T>(IntPtr array, int index, Func<IntPtr, T> body)
    {
        var iid = _set.VirtualDesktop;
        IntPtr d;
        Throw(((delegate* unmanaged[Stdcall]<IntPtr, uint, Guid*, IntPtr*, int>)Vtbl(array)[SlotArrayGetAt])(array, (uint)index, &iid, &d), "open a desktop");
        try { return body(d); }
        finally { Marshal.Release(d); }
    }

    /// <summary>Moves a window (by default the one in front) to the desktop with this 0-based number.</summary>
    public void MoveWindow(IntPtr hwnd, int index, bool follow) => Retry(() =>
    {
        var root = GetAncestor(hwnd, GaRootOwner);
        if (root == IntPtr.Zero) root = hwnd;
        IntPtr view;
        var hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Vtbl(_views)[SlotGetViewForHwnd])(_views, root, &view);
        if (hr < 0 || view == IntPtr.Zero) throw new DesktopApiException("This window cannot be moved between desktops (the desktop and taskbar cannot, for example).");
        var theView = view;
        try
        {
            WithDesktops((array, n) =>
            {
                if (index >= n) throw new DesktopApiException($"There is no desktop {index + 1}.");
                WithDesktop(array, index, d =>
                {
                    Throw(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)Vtbl(_manager)[SlotMoveViewToDesktop])(_manager, theView, d), "move the window");
                    if (follow)
                    {
                        Throw(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Vtbl(_manager)[SlotSwitchDesktop])(_manager, d), "switch desktop");
                        SetForegroundWindow(root);
                    }
                    return 0;
                });
            });
        }
        finally { Marshal.Release(theView); }
        return 0;
    });

    public void SwitchTo(int index) => Retry(() =>
    {
        WithDesktops((array, n) =>
        {
            if (index >= n) throw new DesktopApiException($"There is no desktop {index + 1}.");
            WithDesktop(array, index, d =>
            {
                Throw(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Vtbl(_manager)[SlotSwitchDesktop])(_manager, d), "switch desktop");
                return 0;
            });
        });
        return 0;
    });

    public static IntPtr Foreground() => GetForegroundWindow();

    private static void Throw(int hr, string what)
    {
        if (hr < 0) throw new DesktopApiException($"Could not {what} (0x{hr:X8}).") { HResult = hr };
    }

    private void Release()
    {
        if (_views != IntPtr.Zero) { Marshal.Release(_views); _views = IntPtr.Zero; }
        if (_manager != IntPtr.Zero) { Marshal.Release(_manager); _manager = IntPtr.Zero; }
    }

    public void Dispose() => Release();
}

internal sealed class DesktopApiException : Exception
{
    public DesktopApiException(string message) : base(message) { }
}
