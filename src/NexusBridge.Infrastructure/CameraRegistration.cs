using Microsoft.Win32;

namespace NexusBridge.Infrastructure;

public static class CameraRegistration
{
    public const string ClassId = "{419E54BE-FEA1-4D6C-8FDD-588125616B67}";
    public const string VideoInputCategory = "{860BB310-5D01-11D0-BD3B-00A0C911CE86}";
    public const string FriendlyName = "Nexus Bridge Camera";

    public static bool IsRegistered(string path)
    {
        if (!OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(path) || !File.Exists(path))
            return false;
        using var classes = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, RegistryView.Registry64);
        using var server = classes.OpenSubKey($@"CLSID\{ClassId}\InprocServer32");
        if (server?.GetValue(null) is not string dll || !string.Equals(dll, path, StringComparison.OrdinalIgnoreCase))
            return false;
        using var category = classes.OpenSubKey($@"CLSID\{VideoInputCategory}\Instance");
        if (category is null)
            return false;
        foreach (var name in category.GetSubKeyNames())
        {
            using var instance = category.OpenSubKey(name);
            if (instance?.GetValue("FriendlyName") as string == FriendlyName &&
                string.Equals(instance.GetValue("CLSID") as string, ClassId, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
