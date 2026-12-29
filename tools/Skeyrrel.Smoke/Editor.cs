using System.Runtime.InteropServices;

namespace Skeyrrel.Smoke;

/// <summary>A text box that can misbehave like real programs do.</summary>
internal sealed class TestBox : TextBox
{
    public int CopyDelayMs, PasteDelayMs, CopiesLaterMs, TypeDelayMs, PastesToMiss;
    /// <summary>The keyboard layout in use for each letter, which Word turns into its font.</summary>
    public List<uint> LettersTypedWith { get; } = new();
    public bool IgnoresPaste, CopiesWholeLine;

    public void BehaveWell() { CopyDelayMs = PasteDelayMs = CopiesLaterMs = TypeDelayMs = PastesToMiss = 0; LettersTypedWith.Clear(); IgnoresPaste = CopiesWholeLine = false; }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        Thread.Sleep(TypeDelayMs);
        if (char.IsLetter(e.KeyChar)) LettersTypedWith.Add(unchecked((uint)InputLanguage.CurrentInputLanguage.Handle.ToInt64()));
        base.OnKeyPress(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e is { Control: true, KeyCode: Keys.V })
        {
            Thread.Sleep(PasteDelayMs);
            if (IgnoresPaste || PastesToMiss-- > 0) e.SuppressKeyPress = true;
        }
        if (e is { Control: true, KeyCode: Keys.Insert })
        {
            Thread.Sleep(CopyDelayMs);
            if (CopiesLaterMs > 0) // Like a browser: the window responds, but the page copies later.
            {
                var later = new System.Windows.Forms.Timer { Interval = CopiesLaterMs, Enabled = true };
                later.Tick += (_, _) => { later.Dispose(); Copy(); };
                e.Handled = true;
            }
            if (CopiesWholeLine && SelectionLength == 0)
            {
                Clipboard.SetText(Lines[GetLineFromCharIndex(SelectionStart)] + "\r\n");
                e.Handled = true;
            }
        }
        base.OnKeyDown(e);
    }
}

/// <summary>A window on its own thread, so a slow editor does not slow Skeyrrel down.</summary>
internal sealed class Editor : IDisposable
{
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    private readonly Form _form = null!;
    private readonly TestBox _box = null!;
    private readonly TextBox _other = null!;
    private readonly Thread _thread;

    public Editor()
    {
        using var ready = new ManualResetEventSlim();
        Form? form = null; TestBox? box = null; TextBox? other = null;
        _thread = new Thread(() =>
        {
            form = new Form { Text = "Skeyrrel test window", ClientSize = new Size(700, 330), StartPosition = FormStartPosition.CenterScreen, TopMost = true };
            box = new TestBox { Multiline = true, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 24), AcceptsReturn = true, HideSelection = false };
            other = new TextBox { Text = "Unrelated", Dock = DockStyle.Bottom };
            form.Controls.Add(box); form.Controls.Add(other);
            form.Shown += (_, _) => ready.Set();
            Application.Run(form);
        });
        _thread.SetApartmentState(ApartmentState.STA); _thread.Start(); ready.Wait();
        _form = form!; _box = box!; _other = other!;
    }

    public T Get<T>(Func<TestBox, T> read) => _box.Invoke(() => read(_box));
    public void Do(Action<TestBox> action) => _box.Invoke(() => action(_box));
    public string Text => Get(b => b.Text.Replace("\r\n", "\n"));
    public string OtherText => _form.Invoke(() => _other.Text);
    public IntPtr Handle => _form.Invoke(() => _form.Handle);
    public void Focus() => _form.Invoke(() => { _form.Activate(); SetForegroundWindow(_form.Handle); _box.Focus(); });
    public void FocusOther() => _form.Invoke(() => _other.Focus());
    public void WaitForClose() => _thread.Join();
    public void Dispose() { _form.Invoke(_form.Close); _thread.Join(); }
}
