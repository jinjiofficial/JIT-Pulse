using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace JitPulse;

public partial class MainWindow
{
    async Task Test(bool soak)
    {
        string folder = Path.Combine(Path.GetTempPath(), "JitPulse-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        using var report = new StreamWriter(Path.Combine(folder, "test.txt")) { AutoFlush = true };
        void Check(bool ok, string name)
        {
            report.WriteLine((ok ? "PASS " : "FAIL ") + name);
            if (!ok) throw new Exception(name);
        }
        void Capture(string name)
        {
            UpdateLayout();
            var target = (FrameworkElement)Content;
            var bmp = new RenderTargetBitmap((int)target.ActualWidth, (int)target.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(target);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using var f = File.Create(Path.Combine(folder, name + ".png")); enc.Save(f);
        }
        try
        {
            var m = new Metric("test", "%");
            for (int i = 0; i < 1000; i++) m.Push(i * 500, i, true);
            Check(m.Points.Count == 121 && m.Mean == 499.5 && m.Min == 0 && m.Max == 999, "60s and stats");
            m.Push(500000, null, true); Check(m.Count == 1000 && m.Current == "N/A", "missing");
            m.Reset(); Check(m.Count == 0 && m.Mean == null && m.Points.Count == 0, "reset");
            for (int i = 0; i < 80 && vm.Cards.Count == 0; i++) await Task.Delay(250);
            Check(vm.Cards.Count >= 4, "devices");
            opt.Folder = folder; opt.Interval = 1; opt.Refresh = 1000; opt.English = false; opt.Light = false; Apply();
            var config = Path.Combine(folder, "settings.json");
            opt.Save(config);
            Check(Options.Load(config).Folder == folder && Options.Load(config).Interval == 1, "settings roundtrip");
            File.WriteAllText(config, "{broken");
            Check(Options.Load(config).Refresh == 1000, "invalid settings fallback");
            Export(); await Task.Delay(500);
            Check(Directory.GetFiles(folder, "*summary*.csv").Length == 1, "export");
            Navigate(5); Toggle();
            await Task.Delay(3400);
            var file = log!;
            Toggle();
            Check(File.ReadLines(file).Count() > vm.Cards.Sum(c => c.Rows.Count) * 2, "CSV periodic");
            Check(vm.Cards.Any(c => c.Main.Count >= 3), "live readings");
            Apply(); Navigate(0); await Task.Delay(300);
            if (soak)
            {
                var proc = System.Diagnostics.Process.GetCurrentProcess();
                var cpu = proc.TotalProcessorTime;
                var begin = Environment.TickCount64;
                await Task.Delay(63000);
                proc.Refresh();
                report.WriteLine($"CPU % {(proc.TotalProcessorTime - cpu).TotalMilliseconds * 100 / (Environment.TickCount64 - begin) / Environment.ProcessorCount:F2}, working set MiB {proc.WorkingSet64 / 1048576.0:F1}");
                Check(vm.Cards.All(c => c.Main.Points.Count <= 61) && vm.Cards.First(c => c.Group == 3).Main.Points.Count >= 50, "live 60s");
            }
            Capture("home");
            foreach (var c in vm.Cards) report.WriteLine(c.Model + " " + c.Info + " " + c.Main.Display);
            for (int i = 1; i <= 6; i++) { Navigate(i); await Task.Delay(220); if (i == 4) Capture("disk"); }
            opt.Light = true; opt.English = true; Apply(); await Task.Delay(300); Capture("settings");
            Check(Heading.Text == "Settings", "language");
            Width = 770; Navigate(0); await Task.Delay(300); Check(Columns == 1, "compact");
            Hide(); await Task.Delay(1250); Restore(); Check(IsVisible && tray.Visible && tray.Text.Contains("GPU"), "tray");
            report.WriteLine("DONE");
        }
        catch (Exception ex) { report.WriteLine(ex); Environment.ExitCode = 1; }
        finally { Close(); }
    }
}


