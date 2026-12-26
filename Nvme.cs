using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace JitPulse;

// Query the SMART / Health Information log via the Windows storage stack.
// No write access, passthrough commands or changes to disk settings.
internal static class Nvme
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr sa, uint mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle file, uint code, byte[] input, int inputSize, [Out] byte[] output, int outputSize, out int returned, IntPtr overlapped);
    public static string Health(int index)
    {
        try
        {
            using var file = CreateFile(@"\\.\PhysicalDrive" + index, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (file.IsInvalid) return "N/A";
            byte[] query = new byte[560], reply = new byte[560];
            // STORAGE_PROPERTY_QUERY + STORAGE_PROTOCOL_SPECIFIC_DATA
            int[] fields = [50, 0, 3, 2, 2, 0, 40, 512];
            Buffer.BlockCopy(fields, 0, query, 0, fields.Length * 4);
            if (!DeviceIoControl(file, 0x2D1400, query, query.Length, reply, reply.Length, out int size, IntPtr.Zero)) return "N/A";
            int offset = BitConverter.ToInt32(reply, 24);
            if (BitConverter.ToInt32(reply, 0) != 48 || BitConverter.ToInt32(reply, 4) != 48 ||
                BitConverter.ToInt32(reply, 8) != 3 || BitConverter.ToInt32(reply, 12) != 2 ||
                offset < 40 || offset > size - 520 || BitConverter.ToInt32(reply, 28) < 512) return "N/A";
            var page = reply.AsSpan(offset + 8, 512);
            if (!page.ContainsAnyExcept((byte)0) || !page.ContainsAnyExcept((byte)255)) return "N/A";
            return page[0] == 0 ? "OK" : $"WARN 0x{page[0]:X2}";
        }
        catch { return "N/A"; }
    }
}
