using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;
using static LibreHardwareMonitor.Hardware.SensorType;

namespace JitPulse;

record Reading(string Label, string Unit, double? Value);
record Device(int Group, string Id, string Model, string Info, List<Reading> Rows);

sealed class Sensors : IDisposable
{
    readonly Computer pc = new();
    readonly Dictionary<string, string> disks = new(), pnp = new(), smart = new();
    string cpu = "N/A", ram = "N/A", topology = "";
    readonly Dictionary<int, List<int>> cores = new();
    long healthDue;
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx([In, Out] ulong[] data);
    [DllImport("kernel32")] static extern bool GetSystemCpuSetInformation(byte[] buffer, uint length, out uint returned, IntPtr process, uint flags);
    [DllImport("powrprof")] static extern uint CallNtPowerInformation(int level, IntPtr input, int length, [Out] uint[] buffer, int size);

    static void Query(string table, Action<ManagementObject> use, string scope = @"root\cimv2")
    {
        try
        {
            using var q = new ManagementObjectSearcher(scope, "SELECT * FROM " + table);
            q.Options.Timeout = System.TimeSpan.FromSeconds(4);
            using var result = q.Get();
            foreach (ManagementObject row in result) using (row) use(row);
        }
        catch (Exception e) { System.Diagnostics.Trace.WriteLine(e.Message); }
    }
    public Sensors()
    {
        Query("Win32_Processor", r =>
        {
            cpu = r["Name"].ToString()!.Trim();
            topology = $"{r["NumberOfCores"]}C / {r["NumberOfLogicalProcessors"]}T";
        });
        var modules = new List<string>();
        Query("Win32_PhysicalMemory", r =>
        {
            var type = Convert.ToInt32(r["SMBIOSMemoryType"]) switch { 34 => "DDR5", 26 => "DDR4", 24 => "DDR3", 35 => "LPDDR5", 30 => "LPDDR4", _ => "RAM" };
            modules.Add($"{type} {Convert.ToDouble(r["Capacity"]) / 1073741824:0.#} GiB  ·  {r["ConfiguredClockSpeed"]} MT/s  ·  {r["PartNumber"].ToString()?.Trim()}");
        });
        if (modules.Count > 0) ram = string.Join("   /   ", modules.GroupBy(x => x).Select(g => $"{g.Count()} × {g.Key}"));
        Query("Win32_DiskDrive", r => pnp[$"{r["Index"]}"] = $"{r["PNPDeviceID"]}");
        Query("MSFT_PhysicalDisk", r =>
        {
            var bus = Convert.ToInt32(r["BusType"]) switch { 17 => "NVMe ", 11 => "SATA ", 7 => "USB ", _ => "" };
            disks[$"{r["DeviceId"]}"] = bus + (Convert.ToInt32(r["MediaType"]) switch { 3 => "HDD", 4 => "SSD", _ => "" });
        }, @"root\Microsoft\Windows\Storage");
        var b = new byte[65536];
        if (GetSystemCpuSetInformation(b, (uint)b.Length, out var end, IntPtr.Zero, 0))
            for (int i = 0; i + 16 <= end;)
            {
                int n = BitConverter.ToInt32(b, i);
                if (n < 16) break;
                if (BitConverter.ToInt32(b, i + 4) == 0 && BitConverter.ToUInt16(b, i + 12) == 0)
                {
                    if (!cores.TryGetValue(b[i + 15], out var list)) cores[b[i + 15]] = list = new();
                    list.Add(b[i + 14] + 1);
                }
                i += n;
            }
        try { pc.Open(); } catch (Exception) { }
        try { pc.IsCpuEnabled = true; } catch (Exception) { }
        try { pc.IsGpuEnabled = true; } catch (Exception) { }
        try { pc.IsStorageEnabled = true; } catch (Exception) { }
    }
    static double? Frequency()
    {
        var buf = new uint[Environment.ProcessorCount * 6];
        if (CallNtPowerInformation(11, IntPtr.Zero, 0, buf, buf.Length * 4) != 0) return null;
        return buf.Where((v, i) => i % 6 == 2 && v > 0).Select(x => (double?)x).Average();
    }
    public List<Device> Read()
    {
        if (Environment.TickCount64 >= healthDue)
        {
            healthDue = Environment.TickCount64 + 60000;
            smart.Clear(); foreach (var (num, kind) in disks) if (kind.StartsWith("NVMe") && int.TryParse(num, out var index)) smart[num] = Nvme.Health(index);
            Query("MSStorageDriver_FailurePredictStatus", r =>
            {
                foreach (var (id, path) in pnp)
                    if (path.Length > 0 && $"{r["InstanceName"]}".StartsWith(path + "_", StringComparison.OrdinalIgnoreCase) && r["PredictFailure"] is bool fail)
                        smart[id] = fail ? "FAIL" : "OK";
            }, @"root\wmi");
        }
        List<Device> result = new();
        IHardware[] devices;
        try { devices = pc.Hardware.ToArray(); } catch { devices = []; }
        foreach (var h in devices)
        {
            try
            {
                var g = h.HardwareType switch { HardwareType.Cpu => 1, HardwareType.GpuAmd or HardwareType.GpuIntel or HardwareType.GpuNvidia => 2, HardwareType.Storage => 4, _ => 0 };
                if (g == 0) continue;
                ISensor[] sensors;
                try { h.Update(); sensors = h.Sensors; } catch { sensors = []; }
                double? Get(SensorType type, params string[] names)
                {
                    foreach (var name in names)
                        foreach (var s in sensors)
                            if (s.SensorType == type && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && s.Value is float v && float.IsFinite(v) && v >= 0 && !(v == 0 && type is Temperature or Power)) return v;
                    return null;
                }
                var rows = new List<Reading>();
                void Add(string label, string unit, double? v) => rows.Add(new(label, unit, v));
                var id = h.Identifier.ToString();
                string info = "";
                if (g == 1)
                {
                    info = topology;
                    Add("사용률|Load", "%", Get(Load, "CPU Total"));
                    Add("온도|Temperature", "°C", Get(Temperature, "Core (Tctl/Tdie)", "CPU Package", "Core (Tdie)", "Core (Tctl)", "CPU Core", "Core Average"));
                    var mhz = Get(Clock, "Cores (Average)");
                    if (mhz is not > 0) mhz = sensors.Where(s => s.SensorType == Clock && s.Name.StartsWith("CPU Core #") && s.Value > 0).Select(s => (double?)s.Value).Average();
                    Add(mhz > 0 ? "클럭|Clock" : "클럭 (OS)|Clock (OS)", "MHz", mhz > 0 ? mhz : Frequency());
                    Add("전력|Power", "W", Get(Power, "Package", "CPU Package", "CPU Cores") is > 0 and var watts ? watts : null);
                    var threads = sensors.Where(s => s.SensorType == Load && s.Name.StartsWith("CPU Core #")).ToArray();
                    if (threads.Length == cores.Values.Sum(x => x.Count) && cores.Count > 0 && threads.All(s => int.TryParse(s.Name[10..], out _)))
                    {
                        int core = 0; foreach (var group in cores.OrderBy(p => p.Key).Select(p => p.Value))
                        {
                            int idx = core++;
                            var vals = group.Select(i => Get(Load, "CPU Core #" + i)).ToArray();
                            Add($"코어 {idx + 1:00}|Core {idx + 1:00}", "%", vals.Any(v => v == null) ? null : vals.Average());
                        }
                    }
                    else foreach (var t in threads) Add(t.Name, "%", Get(Load, t.Name));
                }
                else if (g == 2)
                {
                    Add("사용률|Load", "%", Get(Load, "GPU Core", "GPU 3D", "D3D 3D", "GPU Total"));
                    Add("온도|Temperature", "°C", Get(Temperature, "GPU Core", "GPU Temperature", "GPU"));
                    Add("전력|Power", "W", Get(Power, "GPU Package", "GPU Power", "GPU Board Power", "GPU Total", "GPU Core"));
                    Add("핫스팟|Hot spot", "°C", Get(Temperature, "GPU Hot Spot", "GPU Hotspot"));
                    Add("코어 클럭|Core clock", "MHz", Get(Clock, "GPU Core", "GPU Clock"));
                    Add("메모리 클럭|Memory clock", "MHz", Get(Clock, "GPU Memory"));
                    Add("사용 VRAM|Used VRAM", "MiB", Get(SmallData, "GPU Memory Used", "D3D Dedicated Memory Used"));
                    Add("전체 VRAM|Total VRAM", "MiB", Get(SmallData, "GPU Memory Total", "D3D Dedicated Memory Total"));
                    Add("팬 속도|Fan speed", "RPM", Get(Fan, "GPU Fan", "GPU Fan 1", "GPU Fan #1"));
                }
                else
                {
                    var num = id.Split('/').Last();
                    info = disks.GetValueOrDefault(num) + "    ·    SMART  " + smart.GetValueOrDefault(num, "N/A");
                    Add("활성 시간|Activity", "%", Get(Load, "Total Activity"));
                    Add("읽기|Read", "MB/s", Get(Throughput, "Read Rate") / 1e6);
                    Add("쓰기|Write", "MB/s", Get(Throughput, "Write Rate") / 1e6);
                    Add("온도|Temperature", "°C", Get(Temperature, "Composite Temperature", "Temperature", "Temperature #1", "Drive Temperature"));
                    var total = Get(Data, "Total Space");
                    Add("사용 용량|Used", "GB", total - Get(Data, "Free Space"));
                    Add("전체 용량|Capacity", "GB", total);
                    Add("공간 사용률|Space used", "%", Get(Load, "Used Space"));
                    Add("남은 수명|Remaining life", "%", Get(Level, "Life"));
                }
                result.Add(new(g, id, h.Name, info, rows));
            }
            catch (Exception e) { System.Diagnostics.Trace.WriteLine(e.Message); }
        }
        ulong[] mem = new ulong[8]; mem[0] = 64;
        bool ok = GlobalMemoryStatusEx(mem) && mem[1] > 0;
        double? cap = ok ? mem[1] / 1073741824d : null, free = ok ? mem[2] / 1073741824d : null;
        result.Add(new(3, "ram", ram, "", [new("사용률|Load", "%", 100 * (cap - free) / cap), new("사용 중|Used", "GiB", cap - free), new("사용 가능|Available", "GiB", free), new("전체 용량|Total", "GiB", cap)]));
        foreach (int group in new[] { 1, 2, 4 })
            if (!result.Any(d => d.Group == group)) result.Add(new(group, "missing" + group, group == 1 ? cpu : "N/A", "", [new("사용률|Load", "%", null)]));
        return result.OrderBy(d => d.Group).ToList();
    }
    public void Dispose() { try { pc.Close(); } catch { } }
}
