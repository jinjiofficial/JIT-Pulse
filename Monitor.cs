global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.IO;
global using System.Threading.Tasks;
using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Globalization;

namespace JitPulse;

sealed class Options
{
    public bool Light { get; set; }
    public bool English { get; set; }
    public int Refresh { get; set; } = 1000;
    public int Interval { get; set; } = 5;
    public string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "JIT PULSE");
    public static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JIT STUDIO", "JIT PULSE", "settings.json");
    public static Options Load(string? file = null)
    {
        try
        {
            var x = JsonSerializer.Deserialize<Options>(File.ReadAllText(file ?? FileName))!;
            if (!new[] { 500, 1000, 2000, 5000 }.Contains(x.Refresh)) x.Refresh = 1000;
            if (!new[] { 1, 2, 5, 10, 30, 60, 300 }.Contains(x.Interval)) x.Interval = 5;
            if (!Path.IsPathFullyQualified(x.Folder)) x.Folder = new Options().Folder;
            return x;
        }
        catch { return new(); }
    }
    public void Save(string? file = null)
    {
        var path = file ?? FileName;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this));
        File.Move(path + ".tmp", path, true);
    }
}
abstract class Notify : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Update() => PropertyChanged?.Invoke(this, new(null));
}
sealed class Metric(string key, string unit) : Notify
{
    public string Key => key;
    public string Unit => unit;
    public string Label => Dashboard.T(key);
    public double? Value, Min, Max, Mean;
    public long Count;
    public readonly Queue<(long Tick, double? Value)> Points = new();
    string Format(double? v) => v?.ToString(unit is "RPM" or "MHz" or "MiB" ? "N0" : unit == "MB/s" ? "0.00" : "0.#") ?? "N/A";
    public string Current => Format(Value);
    public string Display => Value == null ? "N/A" : Current + " " + unit;
    public string Low => Format(Min);
    public string High => Format(Max);
    public string Average => Format(Mean);
    public void Push(long tick, double? v, bool graph)
    {
        Value = v is double x && double.IsFinite(x) ? x : null;
        if (Value is double n)
        {
            Min = Math.Min(n, Min ?? n);
            Max = Math.Max(n, Max ?? n);
            Mean = Count++ == 0 ? n : Mean + (n - Mean) / Count;
        }
        if (graph)
        {
            while (Points.Count > 0 && (tick - Points.Peek().Tick > 60000 || Points.Count >= 128)) Points.Dequeue();
            Points.Enqueue((tick, Value));
        }
        Update();
    }
    public void Reset() { Points.Clear(); Count = 0; Min = Max = Mean = Value = null; Update(); }
}
sealed class Card(Device d) : Notify
{
    public readonly string Id = d.Id;
    public int Group => d.Group;
    public string Title => Dashboard.Names[Group];
    public string Model => d.Model;
    public string Info { get; private set; } = d.Info;
    public List<Metric> Rows { get; } = d.Rows.Select(r => new Metric(r.Label, r.Unit)).ToList();
    public Metric Main => Rows[0];
    public IEnumerable<Metric> Extras => Rows.Skip(1).Take(2);
    public string WindowLabel => Dashboard.T("최근 60초|Last 60s");
    public void Push(Device? device, long tick)
    {
        Info = device?.Info ?? "N/A";
        foreach (var m in Rows) m.Push(tick, device?.Rows.Find(r => r.Label == m.Key)?.Value, m == Main);
        Update();
    }
}
sealed class Dashboard : Notify
{
    public static bool English;
    public static string T(string s) => s.Contains('|') ? s.Split('|')[English ? 1 : 0] : s;
    public static string[] Names => [T("대시보드|Overview"), "CPU", "GPU", "RAM", T("저장장치|Storage"), T("성능 기록|History"), T("설정|Settings")];
    public List<Card> Cards { get; } = new();
    public string Uptime
    {
        get { var u = TimeSpan.FromMilliseconds(Environment.TickCount64); return $"{u.Days}d  {u:hh\\:mm\\:ss}"; }
    }
    public bool Accept(List<Device> data, long tick)
    {
        bool changed = false;
        foreach (var d in data)
        {
            var old = Cards.Find(c => c.Id == d.Id);
            if (old != null && old.Rows.Select(m => m.Key).SequenceEqual(d.Rows.Select(r => r.Label))) continue;
            if (old != null) Cards.Remove(old);
            Cards.RemoveAll(c => c.Group == d.Group && c.Id.StartsWith("missing"));
            if (d.Id.StartsWith("missing") && Cards.Any(c => c.Group == d.Group)) continue;
            Cards.Add(new(d)); changed = true;
        }
        if (changed) Cards.Sort((a, b) => a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.Group == 4 && a.Id.StartsWith("/nvme") != b.Id.StartsWith("/nvme") ? (a.Id.StartsWith("/nvme") ? -1 : 1) : string.CompareOrdinal(a.Id, b.Id));
        foreach (var c in Cards) c.Push(data.Find(x => x.Id == c.Id), tick);
        Update(); return changed;
    }
    public string Tip(int g)
    {
        var card = Cards.FirstOrDefault(c => c.Group == g);
        return Names[g] + "   " + (card?.Main.Display ?? "N/A") + "   /   " + (card?.Rows.ElementAtOrDefault(1)?.Display ?? "N/A");
    }
    public void Reset() { foreach (var c in Cards) foreach (var m in c.Rows) m.Reset(); }
    public string Csv()
    {
        var now = DateTimeOffset.Now.ToString("O");
        static string Q(string s) => "\"" + ("=+-@\t\r".Contains(s.FirstOrDefault()) ? "'" : "") + s.Replace("\"", "\"\"") + "\"";
        static string F(double? d) => d?.ToString("0.####", CultureInfo.InvariantCulture) ?? "N/A";
        var b = new StringBuilder();
        foreach (var c in Cards) foreach (var m in c.Rows)
            b.AppendLine(string.Join(",", now, Q(c.Id), Q(c.Model), Q(m.Label), Q(m.Unit), F(m.Value), F(m.Min), F(m.Max), F(m.Mean), m.Count));
        return b.ToString();
    }
    public static async Task Write(string path, string csv)
    {
        await Task.Run(async () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (!File.Exists(path)) csv = "Time,Device,Model,Metric,Unit,Current,Minimum,Maximum,Average,Count\r\n" + csv;
            await File.AppendAllTextAsync(path, csv, new UTF8Encoding(true));
        });
    }
}

