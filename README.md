# SquareBreath

A small Windows desktop overlay for 4–4–4–4 box breathing. A soft blue wave travels around the screen, with a luminous point to follow and each corner marking a new phase. No account, internet connection or screen capture required.

## Run

Extract the Windows x64 release ZIP and run `SquareBreath.exe`. Requires the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0). The overlay appears immediately; press Space to begin.

| Shortcut | Action |
| --- | --- |
| Ctrl + Alt + B | Show or hide the overlay |
| Space | Start / pause |
| Double Space | Restart the cycle |
| Up / Down | Faster / slower (0.5 s per phase) |
| Home | Reset speed |
| Esc | Dismiss overlay |

The tray menu provides shortcuts, speed reset, quit and optional start with Windows. The overlay is click-through, but breathing keys are reserved while it is active. The primary monitor is supported. Optional `settings.json` controls the shortcut, timing and appearance.

## Build

Install the .NET 10 SDK and run `dotnet build -c Release`. For a portable, framework-dependent single-file build:

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:EnableRuntimePackDownload=false -p:DebugType=None -o release
```

Run `SquareBreath.exe --self-test` to check timing, speed reset and visual continuity at the corners (exit code 0 on success).
