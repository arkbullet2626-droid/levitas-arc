using LevitasArc.Core.Color;
using LevitasArc.Core.Display;
using LevitasArc.Core.Safety;

// Levitas Arc phase 1 spike: proves each Windows call works on a real PC before the app is built.
// Every command that changes the screen saves a restore point first; "reset" puts everything back.

const string Usage = """
Levitas Arc spike

  levitas-spike info                         List monitors, current mode, vibrance support
  levitas-spike color <sat%> [bright] [contrast%] [warmth]
                                             Colour filter, e.g. "color 150" or "color 120 10 110 20"
                                             Stays on until you press Enter, then clears.
  levitas-spike gamma <value> [monitor#]     Gamma ramp, e.g. "gamma 1.3" (1 = normal)
  levitas-spike vibrance <0-100> [monitor#]  NVIDIA Digital Vibrance as % of the driver range
  levitas-spike modes [monitor#]             List resolutions and refresh rates
  levitas-spike res <w> <h> <hz> [monitor#]  Change resolution for 15 s, then revert
  levitas-spike reset                        Restore gamma and vibrance to how they were
""";

if (args.Length == 0) { Console.WriteLine(Usage); return 0; }

var monitors = Monitors.List();
string MonitorArg(int index)
{
    int n = args.Length > index && int.TryParse(args[index], out int v) ? v : 1;
    if (n < 1 || n > monitors.Count) throw new ArgumentException($"Monitor {n} not found. Run 'info' to list them.");
    return monitors[n - 1].DeviceName;
}

try
{
    switch (args[0].ToLowerInvariant())
    {
        case "info":
        {
            Console.WriteLine($"NVIDIA NVAPI available: {NvidiaVibrance.IsAvailable}");
            for (int i = 0; i < monitors.Count; i++)
            {
                var m = monitors[i];
                Console.WriteLine($"[{i + 1}] {m.DeviceName}{(m.IsPrimary ? " (primary)" : "")}  {m.AdapterName}");
                Console.WriteLine($"    mode: {DisplayModes.Current(m.DeviceName)}");
                var vib = NvidiaVibrance.IsAvailable ? NvidiaVibrance.Get(m.DeviceName) : null;
                Console.WriteLine(vib == null
                    ? "    vibrance: not available"
                    : $"    vibrance: level {vib.Current} (range {vib.Min}..{vib.Max}, default {vib.Default}, {vib.Percent}%, {(vib.UsesExApi ? "Ex API" : "legacy API")})");
            }
            var rp = RestorePoint.Load();
            Console.WriteLine(rp == null ? "No pending restore point." : "A restore point exists: run 'reset' to put settings back.");
            return 0;
        }
        case "color":
        {
            int Arg(int i, int fallback) => args.Length > i ? int.Parse(args[i]) : fallback;
            var settings = new ColorSettings
            {
                SaturationPercent = Arg(1, 100),
                Brightness = Arg(2, 0),
                ContrastPercent = Arg(3, 100),
                Warmth = Arg(4, 0),
            }.Clamped();
            using var filter = new ScreenColorFilter();
            filter.Apply(settings);
            Console.WriteLine($"Colour filter on: {settings}");
            Console.WriteLine("Press Enter to clear it (closing the window also clears it).");
            Console.ReadLine();
            return 0;
        }
        case "gamma":
        {
            double g = double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture);
            string mon = MonitorArg(2);
            RestorePoint.CaptureIfMissing();
            bool ok = GammaRamp.Set(mon, GammaRamp.Build(g));
            Console.WriteLine(ok ? $"Gamma {g} set on {mon}. Run 'reset' to undo." : "Windows rejected that gamma ramp (too extreme?).");
            return ok ? 0 : 2;
        }
        case "vibrance":
        {
            int pct = int.Parse(args[1]);
            string mon = MonitorArg(2);
            if (!NvidiaVibrance.IsAvailable) { Console.WriteLine("No NVIDIA driver found."); return 2; }
            RestorePoint.CaptureIfMissing();
            bool ok = NvidiaVibrance.SetPercent(mon, pct);
            var after = NvidiaVibrance.Get(mon);
            Console.WriteLine(ok ? $"Vibrance set: level {after?.Current} ({after?.Percent}%). Run 'reset' to undo." : "The driver refused the vibrance change.");
            return ok ? 0 : 2;
        }
        case "modes":
        {
            string mon = MonitorArg(1);
            Console.WriteLine($"Current: {DisplayModes.Current(mon)}");
            foreach (var mode in DisplayModes.Available(mon)) Console.WriteLine($"  {mode}");
            return 0;
        }
        case "res":
        {
            int w = int.Parse(args[1]), h = int.Parse(args[2]), hz = int.Parse(args[3]);
            string mon = MonitorArg(4);
            var result = DisplayModes.Apply(mon, w, h, hz);
            Console.WriteLine($"Change to {w}x{h} @ {hz} Hz: {result}");
            if (result != ModeChangeResult.Ok) return 2;
            Console.WriteLine("Reverting in 15 seconds...");
            Thread.Sleep(15_000);
            Console.WriteLine(DisplayModes.ResetToSaved(mon) ? "Reverted." : "Revert FAILED: change it back in Windows display settings.");
            return 0;
        }
        case "reset":
        {
            foreach (var line in RestorePoint.RestoreAndClear()) Console.WriteLine(line);
            return 0;
        }
        default:
            Console.WriteLine(Usage);
            return 1;
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    return 3;
}
