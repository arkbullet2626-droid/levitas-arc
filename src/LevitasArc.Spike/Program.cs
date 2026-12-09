using System.Globalization;
using System.Text;
using LevitasArc.Core.Color;
using LevitasArc.Core.Display;
using LevitasArc.Core.Safety;

// Levitas Arc phase 1 spike: proves each Windows call works on a real PC before the app is built.
// Every command that changes the screen saves a restore point first; "reset" puts everything back.
// Double-clicked (no arguments), it opens a menu instead of exiting straight away.

const string Usage = """
Levitas Arc spike commands

  info                         List monitors, current mode, vibrance support
  color <sat%> [bright] [contrast%] [warmth]
                               Colour filter, e.g. "color 150" or "color 120 10 110 20"
                               Stays on until you press Enter, then clears.
  gamma <value> [monitor#]     Gamma ramp, e.g. "gamma 1.3" (1 = normal; main monitor if none given)
  vibrance <0-100> [monitor#]  NVIDIA Digital Vibrance as % of the driver range
  modes [monitor#]             List resolutions and refresh rates
  res <w> <h> <hz> [monitor#]  Change resolution for 15 s, then revert
  reset                        Restore gamma and vibrance to how they were
""";

if (args.Length > 0) return Run(args);
return Menu();

int Menu()
{
    Console.Title = "Levitas Arc test tool";
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine("Levitas Arc test tool");
        Console.WriteLine("---------------------");
        Console.WriteLine("  1  Run the guided test (about 1 minute, saves a report)");
        Console.WriteLine("  2  Show monitor info");
        Console.WriteLine("  3  Type a command yourself");
        Console.WriteLine("  4  Reset gamma and vibrance");
        Console.WriteLine("  5  Quit");
        Console.Write("Choose 1-5: ");
        string? choice = Console.ReadLine()?.Trim();
        if (choice == null) return 0; // input closed
        switch (choice)
        {
            case "1": GuidedTest(); break;
            case "2": Run(new[] { "info" }); break;
            case "3":
                Console.WriteLine(Usage);
                Console.Write("Command: ");
                string? line = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(line))
                    Run(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                break;
            case "4": Run(new[] { "reset" }); break;
            case "5":
                if (RestorePoint.Load() != null)
                {
                    Console.WriteLine("Putting gamma and vibrance back before closing...");
                    Run(new[] { "reset" });
                }
                return 0;
            default: Console.WriteLine("Please type a number from 1 to 5."); break;
        }
    }
}

void GuidedTest()
{
    var report = new StringBuilder();
    var console = Console.Out;
    var tee = new TeeWriter(console, report);
    Console.SetOut(tee);
    try
    {
        Console.WriteLine($"Levitas Arc test report, {DateTime.Now:yyyy-MM-dd HH:mm}");
        Console.WriteLine($"Windows {Environment.OSVersion.Version}");
        Console.WriteLine();

        Step("1. Monitor info", () => Run(new[] { "info" }));

        Step("2. Colour filter at 150% saturation", () =>
        {
            Console.WriteLine("Your screen should look more colourful now.");
            Run(new[] { "color", "150" });
            Ask("Did the colours get stronger");
        });

        Step("3. NVIDIA vibrance at 70%", () =>
        {
            if (Run(new[] { "vibrance", "70" }) == 0) Ask("Did the colours change");
        });

        Step("4. Gamma 1.3", () =>
        {
            if (Run(new[] { "gamma", "1.3" }) == 0) Ask("Did dark and middle tones get brighter");
        });

        Step("5. Reset", () =>
        {
            Run(new[] { "reset" });
            Ask("Is your screen back to normal");
        });
    }
    finally
    {
        Console.SetOut(console);
    }

    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "levitas-test-report.txt");
    try
    {
        File.WriteAllText(path, report.ToString());
        Console.WriteLine();
        Console.WriteLine($"Done. The report is saved on your desktop: {path}");
        Console.WriteLine("Please send that file (or copy its text) back to Opifex.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Could not save the report ({ex.Message}). Copy the text above instead.");
    }
}

void Step(string title, Action action)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ==");
    try { action(); }
    catch (Exception ex) { Console.WriteLine($"Error: {ex.Message}"); }
}

void Ask(string question)
{
    Console.Write($"{question}? (y/n): ");
    string answer = Console.ReadLine()?.Trim() ?? "";
    // The tee already records the prompt; record the answer on its own line too.
    Console.WriteLine($"   answer: {(answer.Length == 0 ? "(none)" : answer)}");
}

int Run(string[] args)
{
    var monitors = Monitors.List();
    string MonitorArg(int index)
    {
        if (args.Length <= index || !int.TryParse(args[index], out int n))
            return Monitors.Primary(monitors)?.DeviceName ?? throw new InvalidOperationException("No monitors found.");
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
                int Arg(int i, int fallback) => args.Length > i ? int.Parse(args[i], CultureInfo.InvariantCulture) : fallback;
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
                double g = double.Parse(args[1], CultureInfo.InvariantCulture);
                string mon = MonitorArg(2);
                RestorePoint.CaptureIfMissing();
                bool ok = GammaRamp.Set(mon, GammaRamp.Build(g));
                Console.WriteLine(ok ? $"Gamma {g} set on {mon}. Run 'reset' to undo." : "Windows rejected that gamma ramp (too extreme?).");
                return ok ? 0 : 2;
            }
            case "vibrance":
            {
                int pct = int.Parse(args[1], CultureInfo.InvariantCulture);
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
                int w = int.Parse(args[1], CultureInfo.InvariantCulture), h = int.Parse(args[2], CultureInfo.InvariantCulture), hz = int.Parse(args[3], CultureInfo.InvariantCulture);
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
}

/// <summary>Writes to the console and to a report at the same time.</summary>
sealed class TeeWriter(TextWriter console, StringBuilder report) : TextWriter
{
    public override Encoding Encoding => console.Encoding;
    public override void Write(char value) { console.Write(value); report.Append(value); }
    public override void Write(string? value) { console.Write(value); report.Append(value); }
    public override void WriteLine(string? value) { console.WriteLine(value); report.AppendLine(value); }
    public override void Flush() => console.Flush();
}
