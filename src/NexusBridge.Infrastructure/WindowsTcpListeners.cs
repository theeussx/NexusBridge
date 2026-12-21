using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;

namespace NexusBridge.Infrastructure;

internal static class WindowsTcpListeners
{
    private const uint InsufficientBuffer = 122;
    private const int OwnerPidListener = 3;

    internal sealed record Listener(IPAddress Address, int Port, int ProcessId);

    public static IReadOnlyList<Listener> Read() =>
        ReadTable(2, 24, 4, 4, 8, 20).Concat(ReadTable(23, 56, 0, 16, 20, 52)).ToArray();

    private static IReadOnlyList<Listener> ReadTable(int family, int rowSize, int addressOffset,
        int addressLength, int portOffset, int processOffset)
    {
        uint size = 0;
        var result = GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, OwnerPidListener, 0);
        for (var attempt = 0; result == InsufficientBuffer && attempt < 4; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(checked((int)size));
            try
            {
                result = GetExtendedTcpTable(buffer, ref size, false, family, OwnerPidListener, 0);
                if (result != 0)
                    continue;

                var count = Marshal.ReadInt32(buffer);
                var listeners = new List<Listener>(count);
                for (var index = 0; index < count; index++)
                {
                    var row = IntPtr.Add(buffer, sizeof(uint) + index * rowSize);
                    var bytes = new byte[addressLength];
                    Marshal.Copy(IntPtr.Add(row, addressOffset), bytes, 0, bytes.Length);
                    var port = (ushort)IPAddress.NetworkToHostOrder(Marshal.ReadInt16(row, portOffset));
                    listeners.Add(new Listener(new IPAddress(bytes), port, Marshal.ReadInt32(row, processOffset)));
                }
                return listeners;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        if (result != 0)
            throw new Win32Exception(checked((int)result), "Não foi possível verificar os processos que escutam no Windows.");
        return [];
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref uint size,
        [MarshalAs(UnmanagedType.Bool)] bool ordered, int addressFamily, int tableClass, uint reserved);
}
