using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;

namespace SquareBreath;
public partial class App : Application
{
    private Mutex? instance;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length > 0 && e.Args[0] == "--self-test")
        {
            Shutdown(BreathClock.SelfTest() && OceanRaster.SelfTest() ? 0 : 1);
            return;
        }
        if (e.Args.Length >= 2 && e.Args[0] == "--render-test")
        {
            var raster = new OceanRaster(1920,1080,1,52);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<30;i++) raster.Render(i/60.0,0.42+i/240.0,1,0.95,1);
            timer.Stop();
            if (e.Args.Length > 2 && double.TryParse(e.Args[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double previewPosition))
                raster.Render(1, (previewPosition+4)%4, 1, 0.95, 1);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(raster.Bitmap));
            using(var output = File.Create(e.Args[1])) encoder.Save(output);
            File.WriteAllText(e.Args[1]+".txt", $"Average render: {timer.Elapsed.TotalMilliseconds/30:0.00} ms/frame (30 frames, 1920x1080)");
            Shutdown(); return;
        }
        bool trayOnly = Array.Exists(e.Args, value => value == "--tray");
        instance = new Mutex(true, "Local\\SquareBreath.Instance", out bool first);
        if (!first)
        {
            IntPtr existing = Native.FindWindow(null, "SquareBreath");
            if (!trayOnly && existing != IntPtr.Zero) Native.PostMessage(existing, 0x8010, IntPtr.Zero, IntPtr.Zero);
            instance.Dispose(); instance = null; Shutdown(); return;
        }
        var settings = Settings.Load();
        var window = new MainWindow(settings);
        MainWindow = window;
        if (trayOnly) window.PrepareHidden(); else window.ShowOverlay();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        instance?.ReleaseMutex(); instance?.Dispose();
        base.OnExit(e);
    }
}

public sealed class Settings
{
    public string ActivationKey { get; set; } = "B";
    public bool Control { get; set; } = true;
    public bool Alt { get; set; } = true;
    public bool Shift { get; set; } = false;
    public double PhaseSeconds { get; set; } = 4;
    public double WaveWidth { get; set; } = 52;
    public double AmbientStrength { get; set; } = 0.95;
    public double WaveStrength { get; set; } = 1.0;
    public static Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "settings.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new Settings();
        }
        catch { return new Settings(); }
    }
}
