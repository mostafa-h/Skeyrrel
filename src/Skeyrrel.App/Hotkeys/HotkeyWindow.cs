using System.Windows.Forms;
using Skeyrrel.App.Interop;

namespace Skeyrrel.App.Hotkeys;

public sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private int _id;
    private uint _modifiers, _key;
    public bool IsRegistered => _id != 0;
    public event EventHandler? Pressed;
    public HotkeyWindow() => CreateHandle(new CreateParams { Caption = "Skeyrrel.Hotkey", Parent = new IntPtr(-3) });

    public bool TryRegister(uint modifiers, uint key)
    {
        if (_id != 0 && modifiers == _modifiers && key == _key) return true;
        var next = _id == 1 ? 2 : 1;
        // Register the replacement first so a conflict cannot discard the working shortcut.
        if (!NativeMethods.RegisterHotKey(Handle, next, modifiers | 0x4000, key)) return false;
        if (_id != 0) NativeMethods.UnregisterHotKey(Handle, _id);
        _id = next; _modifiers = modifiers; _key = key;
        return true;
    }
    public void Unregister()
    { if (_id != 0) NativeMethods.UnregisterHotKey(Handle, _id); _id = 0; }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == _id) Pressed?.Invoke(this, EventArgs.Empty);
        base.WndProc(ref m);
    }
    public void Dispose() { Unregister(); DestroyHandle(); }
}
