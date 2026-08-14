using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UmaruKeyPet;

internal sealed class GlobalMouseHook : IDisposable
{
    private const int WhMouseLl = 14;
    private const int WmMouseMove = 0x0200;

    private readonly LowLevelMouseProc _callback;
    private IntPtr _hookId;
    private bool _disposed;

    public GlobalMouseHook()
    {
        _callback = HookCallback;
        _hookId = SetHook(_callback);

        if (_hookId == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                $"Unable to install the mouse hook. Win32 error: {Marshal.GetLastWin32Error()}");
        }
    }

    public event EventHandler<GlobalMouseMoveEventArgs>? MouseMoved;

    private static IntPtr SetHook(LowLevelMouseProc callback)
    {
        using Process process = Process.GetCurrentProcess();
        using ProcessModule? module = process.MainModule;
        IntPtr moduleHandle = module is null ? IntPtr.Zero : GetModuleHandle(module.ModuleName);
        return SetWindowsHookEx(WhMouseLl, callback, moduleHandle, 0);
    }

    private IntPtr HookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0 && message.ToInt32() == WmMouseMove)
        {
            MouseHookData hookData = Marshal.PtrToStructure<MouseHookData>(data);
            MouseMoved?.Invoke(this, new GlobalMouseMoveEventArgs(hookData.Position.X, hookData.Position.Y));
        }

        return CallNextHookEx(_hookId, code, message, data);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseHookData
    {
        public NativePoint Position;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    private delegate IntPtr LowLevelMouseProc(int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int hookId,
        LowLevelMouseProc callback,
        IntPtr moduleHandle,
        uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookId);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(
        IntPtr hookId,
        int code,
        IntPtr message,
        IntPtr data);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}

internal sealed class GlobalMouseMoveEventArgs(int x, int y) : EventArgs
{
    public int X { get; } = x;

    public int Y { get; } = y;
}
