using System.Globalization;
using Google.Protobuf;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

internal static class AdbDeviceList
{
    // Wire field numbers from the AOSP adb_host.proto Devices and Device messages.
    private const uint DeviceMessage = (1 << 3) | 2;
    private const uint SerialField = (1 << 3) | 2;
    private const uint StateField = 2 << 3;
    private const uint ProductField = (4 << 3) | 2;
    private const uint ModelField = (5 << 3) | 2;
    private const uint ConnectionTypeField = 7 << 3;
    private const uint TransportIdField = 10 << 3;
    private const int Usb = 1;

    public static IReadOnlyList<AndroidDevice> Decode(byte[] payload)
    {
        var devices = new List<AndroidDevice>();
        using var input = new CodedInputStream(payload);
        for (var tag = input.ReadTag(); tag != 0; tag = input.ReadTag())
        {
            if (tag == DeviceMessage)
                devices.Add(ReadDevice(input.ReadBytes().ToByteArray()));
            else
                input.SkipLastField();
        }
        return devices;
    }

    private static AndroidDevice ReadDevice(byte[] payload)
    {
        using var input = new CodedInputStream(payload);
        var serial = "";
        var model = "";
        var product = "";
        var connectionType = 0;
        var state = 0;
        long transportId = 0;

        for (var tag = input.ReadTag(); tag != 0; tag = input.ReadTag())
        {
            switch (tag)
            {
                case SerialField: serial = input.ReadString(); break;
                case StateField: state = input.ReadEnum(); break;
                case ProductField: product = input.ReadString(); break;
                case ModelField: model = input.ReadString(); break;
                case ConnectionTypeField: connectionType = input.ReadEnum(); break;
                case TransportIdField: transportId = input.ReadInt64(); break;
                default: input.SkipLastField(); break;
            }
        }

        var (availability, reason) = state switch
        {
            2 or 3 => (DeviceState.Unauthorized, "Autorize a depuração USB no Android"),
            4 => (DeviceState.Unavailable, "ADB sem permissão para acessar o dispositivo"),
            6 => (DeviceState.Offline, "Dispositivo offline"),
            8 => (DeviceState.Available, "USB autorizado"),
            _ => (DeviceState.Unavailable, "Transporte indisponível")
        };
        var name = model.Length > 0 ? model : product.Length > 0 ? product : "Android";
        return new AndroidDevice(serial, name.Replace('_', ' '), availability, connectionType == Usb, reason,
            transportId > 0 ? transportId.ToString(CultureInfo.InvariantCulture) : null);
    }
}
