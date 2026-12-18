using System.Runtime.InteropServices;

namespace GTEX.PosAssistant;

// Native callback only sets a flag. No device I/O, UI access or unregister from callback.
internal sealed class WindowsDeviceNotifications : IDisposable
{
    [StructLayout(LayoutKind.Explicit, Size = 416)]
    private struct Filter
    {
        [FieldOffset(0)] public uint Size;
        [FieldOffset(4)] public uint Flags;
        [FieldOffset(8)] public uint Type;
        [FieldOffset(12)] public uint Reserved;
        [FieldOffset(16)] public Guid InterfaceClass;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint Callback(IntPtr notification, IntPtr context, uint action, IntPtr data, uint dataSize);
    private readonly Callback _callback;
    private IntPtr _handle;
    private int _pending;
    // If native unregister fails, keep the delegate rooted until process exit.
    private static readonly List<Callback> FailedUnregisterCallbacks = new();
    public bool Active => _handle != IntPtr.Zero;
    public WindowsDeviceNotifications() => _callback = OnNotification;

    public bool TryStart(bool allInterfaces = false)
    {
        if (Active) return true;
        try
        {
            var filter = new Filter { Size = (uint)Marshal.SizeOf<Filter>(), Type = 0, Flags = allInterfaces ? 1u : 0u,
                InterfaceClass = allInterfaces ? Guid.Empty : new Guid("86e0d1e0-8089-11d0-9ce4-08003e301f73") };
            if (CM_Register_Notification(ref filter, IntPtr.Zero, _callback, out var handle) != 0)
                return false;
            _handle = handle;
            return Active;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        { return false; }
    }

    private uint OnNotification(IntPtr notification, IntPtr context, uint action, IntPtr data, uint dataSize)
    {
        if (action is 0 or 1) Interlocked.Exchange(ref _pending, 1);
        return 0;
    }

    public bool Consume() => Interlocked.Exchange(ref _pending, 0) != 0;

    public void Dispose()
    {
        if (_handle == IntPtr.Zero) return;
        var handle = _handle;
        _handle = IntPtr.Zero;
        if (CM_Unregister_Notification(handle) != 0)
            lock (FailedUnregisterCallbacks) FailedUnregisterCallbacks.Add(_callback);
        GC.KeepAlive(_callback);
    }

    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Register_Notification(ref Filter filter, IntPtr context, Callback callback, out IntPtr notification);
    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Unregister_Notification(IntPtr notification);
}
