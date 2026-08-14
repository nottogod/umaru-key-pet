using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UmaruKeyPet;

internal sealed class GlobalKeyboardHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private readonly LowLevelKeyboardProc _callback;
    private IntPtr _hookId;
    private bool _disposed;

    public GlobalKeyboardHook()
    {
        _callback = HookCallback;
        _hookId = SetHook(_callback);

        if (_hookId == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                $"Unable to install the keyboard hook. Win32 error: {Marshal.GetLastWin32Error()}");
        }
    }

    public event EventHandler<GlobalKeyEventArgs>? KeyChanged;

    private static IntPtr SetHook(LowLevelKeyboardProc callback)
    {
        using Process process = Process.GetCurrentProcess();
        using ProcessModule? module = process.MainModule;
        IntPtr moduleHandle = module is null ? IntPtr.Zero : GetModuleHandle(module.ModuleName);
        return SetWindowsHookEx(WhKeyboardLl, callback, moduleHandle, 0);
    }

    private IntPtr HookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            int messageId = message.ToInt32();
            bool isDown = messageId is WmKeyDown or WmSysKeyDown;
            bool isUp = messageId is WmKeyUp or WmSysKeyUp;

            if (isDown || isUp)
            {
                uint virtualKey = unchecked((uint)Marshal.ReadInt32(data));
                KeyChanged?.Invoke(this, new GlobalKeyEventArgs(virtualKey, isDown));
            }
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

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int hookId,
        LowLevelKeyboardProc callback,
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

internal sealed class GlobalKeyEventArgs(uint virtualKey, bool isDown) : EventArgs
{
    public uint VirtualKey { get; } = virtualKey;

    public bool IsDown { get; } = isDown;

    public bool IsLetter => VirtualKey is >= 0x41 and <= 0x5A;

    public char Letter => (char)VirtualKey;
}
