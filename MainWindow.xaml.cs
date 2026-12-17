using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace SquareBreath;
public partial class MainWindow : Window
{
    private readonly BreathClock clock;
    private readonly OceanBorder ocean;
    private readonly Settings settings;
    private readonly Stopwatch lifetime = Stopwatch.StartNew();
    private readonly Native.HookProc hookProc;
    private readonly Forms.NotifyIcon tray;
    private readonly System.Drawing.Icon appIcon;
    private readonly System.Collections.Generic.HashSet<uint> pressed = new();
    private IntPtr hwnd, hook;
    private double lastSpace = -10, presence, lastRaise = -10;
    private bool hotkeyRegistered;
    private bool overlayVisible;
    public MainWindow(Settings settings)
    {
        InitializeComponent();
        this.settings = settings;
        clock = new BreathClock(settings.PhaseSeconds);
        ocean = new OceanBorder(settings);
        Content = ocean;
        hookProc = Keyboard;
        using (var iconStream = typeof(MainWindow).Assembly.GetManifestResourceStream("SquareBreath.SquareBreath.ico")!)
            appIcon = new System.Drawing.Icon(iconStream);
        tray = new Forms.NotifyIcon { Icon = appIcon, Text = $"SquareBreath | {clock.PhaseSeconds:0.0}s per side", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show / hide overlay", null, (_, _) => ToggleOverlay());
        menu.Items.Add("Reset speed", null, (_, _) => ResetSpeed());
        var startupItem = new Forms.ToolStripMenuItem("Start with Windows") { Checked = StartupRegistration.Enabled() };
        startupItem.Click += (_, _) =>
        {
            try { StartupRegistration.Set(!startupItem.Checked); startupItem.Checked = StartupRegistration.Enabled(); }
            catch (Exception ex) { tray.ShowBalloonTip(3500, "SquareBreath", $"Could not update startup: {ex.Message}", Forms.ToolTipIcon.Warning); }
        };
        menu.Opening += (_, _) => startupItem.Checked = StartupRegistration.Enabled();
        menu.Items.Add(startupItem);
        var controls = new Forms.ToolStripMenuItem("Keyboard shortcuts");
        string activation = (settings.Control ? "Ctrl + " : "") + (settings.Alt ? "Alt + " : "") + (settings.Shift ? "Shift + " : "");
        if (activation.Length == 0) activation = "Ctrl + Alt + ";
        string activationKey = settings.ActivationKey is { Length: 1 } && char.IsAsciiLetterOrDigit(settings.ActivationKey[0]) ? settings.ActivationKey.ToUpperInvariant() : "B";
        foreach (var (action, shortcut) in new[] { ("Show / hide", activation+activationKey), ("Start / pause", "Space"), ("Restart", "Double Space"), ("Faster / slower", "↑ / ↓"), ("Reset speed", "Home"), ("Dismiss", "Esc") })
            controls.DropDownItems.Add(new Forms.ToolStripMenuItem(action) { ShortcutKeyDisplayString = shortcut, ShowShortcutKeys = true, Enabled = false });
        menu.Items.Add(controls);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quit SquareBreath", null, (_, _) => System.Windows.Application.Current.Shutdown());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => ToggleOverlay();
        SourceInitialized += (_, _) => SetupNative();
        Closed += (_, _) => Cleanup();
    }
    private void SetupNative()
    {
        hwnd = new WindowInteropHelper(this).Handle;
        long style = Native.GetWindowLongPtr(hwnd, -20).ToInt64();
        Native.SetWindowLongPtr(hwnd, -20, new IntPtr(style | 0x20 | 0x80 | 0x08000000));
        HwndSource.FromHwnd(hwnd)?.AddHook(WindowMessage);
        uint mods = 0x4000 | (settings.Control ? 2u : 0u) | (settings.Alt ? 1u : 0u) | (settings.Shift ? 4u : 0u);
        uint key = settings.ActivationKey is { Length: 1 } && char.IsAsciiLetterOrDigit(settings.ActivationKey[0]) ? char.ToUpperInvariant(settings.ActivationKey[0]) : 'B';
        if (mods == 0x4000) mods |= 3;
        hotkeyRegistered = Native.RegisterHotKey(hwnd, 1, mods, key);
        if (!hotkeyRegistered) tray.ShowBalloonTip(3000, "SquareBreath", "Activation shortcut unavailable. Use the tray icon or change settings.json.", Forms.ToolTipIcon.Warning);
    }
    private IntPtr WindowMessage(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message == 0x0312 && w.ToInt32() == 1) { handled = true; ToggleOverlay(); }
        if (message == 0x8010) { handled = true; ShowOverlay(); }
        return IntPtr.Zero;
    }
    public void PrepareHidden() => new WindowInteropHelper(this).EnsureHandle();
    private void RaiseOverlay()
    {
        if (hwnd != IntPtr.Zero) Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        lastRaise = lifetime.Elapsed.TotalSeconds;
    }
    public void ShowOverlay()
    {
        if (overlayVisible) return;
        Left = 0; Top = 0; Width = SystemParameters.PrimaryScreenWidth; Height = SystemParameters.PrimaryScreenHeight;
        clock.Reset(); presence = 0; lastSpace = -10;
        overlayVisible = true;
        Show();
        RaiseOverlay();
        ShowSpeed();
        hook = Native.SetWindowsHookEx(13, hookProc, Native.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) tray.ShowBalloonTip(3000, "SquareBreath", "Keyboard controls unavailable. Use the tray icon to close.", Forms.ToolTipIcon.Warning);
        CompositionTarget.Rendering += Render;
    }
    private void HideOverlay()
    {
        overlayVisible = false;
        CompositionTarget.Rendering -= Render;
        if (hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        pressed.Clear(); clock.Reset(); Hide();
    }
    private void ToggleOverlay() { if (overlayVisible) HideOverlay(); else ShowOverlay(); }
    private void Render(object? sender, EventArgs args)
    {
        if (!overlayVisible) return;
        if (lifetime.Elapsed.TotalSeconds - lastRaise > 1.5 && !tray.ContextMenuStrip!.Visible) RaiseOverlay();
        double target = clock.State == BreathState.Ready ? 0 : 1;
        presence += (target-presence)*0.15;
        ocean.Frame(lifetime.Elapsed.TotalSeconds, clock.Units, presence);
    }
    private IntPtr Keyboard(int code, IntPtr message, IntPtr data)
    {
        if (code < 0 || !overlayVisible) return Native.CallNextHookEx(hook, code, message, data);
        uint key = (uint)Marshal.ReadInt32(data);
        int msg = message.ToInt32();
        if (key is 0x20 or 0x1B or 0x26 or 0x28 or 0x24)
        {
            if (msg is 0x0101 or 0x0105 && pressed.Remove(key)) return new IntPtr(1);
            if (msg == 0x0100 && !Modified())
            {
                if (pressed.Add(key)) Dispatcher.BeginInvoke(() => Command(key));
                return new IntPtr(1);
            }
        }
        return Native.CallNextHookEx(hook, code, message, data);
    }
    private static bool Modified() => (Native.GetAsyncKeyState(0x10) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x11) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x12) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x5C) & 0x8000) != 0;
    private void Command(uint key)
    {
        if (!overlayVisible) return;
        switch (key)
        {
            case 0x1B: HideOverlay(); break;
            case 0x20:
                double now = lifetime.Elapsed.TotalSeconds;
                if (now-lastSpace <= 0.38) { clock.Restart(); lastSpace = -10; }
                else { clock.Toggle(); lastSpace = now; }
                break;
            case 0x26: clock.Adjust(-0.5); ShowSpeed(); break;
            case 0x28: clock.Adjust(0.5); ShowSpeed(); break;
            case 0x24: ResetSpeed(); break;
        }
        tray.Text = $"SquareBreath | {clock.PhaseSeconds:0.0}s per side";
    }
    private void ResetSpeed()
    {
        clock.SetPhaseSeconds(settings.PhaseSeconds);
        ShowSpeed();
    }
    private void ShowSpeed()
    {
        tray.Text = $"SquareBreath | {clock.PhaseSeconds:0.0}s per side";
        if (overlayVisible) ocean.ShowSpeed(clock.PhaseSeconds, lifetime.Elapsed.TotalSeconds);
    }
    private void Cleanup()
    {
        CompositionTarget.Rendering -= Render;
        if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
        if (hotkeyRegistered) Native.UnregisterHotKey(hwnd, 1);
        tray.Visible = false; tray.Dispose(); appIcon.Dispose();
    }
}
internal static class Native
{
    internal delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] internal static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint="SetWindowLongPtrW")] internal static extern IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", SetLastError=true)] internal static extern IntPtr SetWindowsHookEx(int type, HookProc callback, IntPtr module, uint thread);
    [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr message, IntPtr data);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string? className, string title);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
}
internal static class StartupRegistration
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "SquareBreath";
    public static bool Enabled()
    {
        try { using var key = Registry.CurrentUser.OpenSubKey(Key); return key?.GetValue(Name) is string command && !string.IsNullOrWhiteSpace(command); }
        catch { return false; }
    }
    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (!enabled) { key.DeleteValue(Name, false); return; }
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Executable path unavailable.");
        string command = $"\"{exe}\" --tray";
        if (System.IO.Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            command = $"\"{exe}\" \"{typeof(App).Assembly.Location}\" --tray";
        key.SetValue(Name, command, RegistryValueKind.String);
    }
}
