using System.Security;
using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;
using Microsoft.Win32;

namespace Bastion.Windows.Startup;

/// <summary>
/// The registry in its 64-bit view, so the 32-bit Run key is read by its WOW6432Node
/// path and never redirected.
/// </summary>
public sealed class WindowsRegistryAccess : IRegistryAccess
{
    #region Public Methods
    public IReadOnlyList<RegistryStringValue> ReadStrings(RegistryRoot root, string keyPath)
    {
        using RegistryKey baseKey = OpenBase(root);
        using RegistryKey? key = baseKey.OpenSubKey(keyPath);

        if (key == null)
            return [];

        List<RegistryStringValue> values = [];

        foreach (string name in key.GetValueNames())
        {
            if (name.Length == 0)
                continue;

            RegistryValueKind kind = key.GetValueKind(name);

            if (kind != RegistryValueKind.String && kind != RegistryValueKind.ExpandString)
                continue;

            if (key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string value)
                values.Add(new RegistryStringValue(name, value));
        }

        return values;
    }

    public byte[]? ReadBinary(RegistryRoot root, string keyPath, string valueName)
    {
        using RegistryKey baseKey = OpenBase(root);
        using RegistryKey? key = baseKey.OpenSubKey(keyPath);
        return key?.GetValue(valueName) as byte[];
    }

    public void WriteBinary(RegistryRoot root, string keyPath, string valueName, byte[] data)
    {
        try
        {
            using RegistryKey baseKey = OpenBase(root);
            using RegistryKey key = baseKey.CreateSubKey(keyPath, true);
            key.SetValue(valueName, data, RegistryValueKind.Binary);
        }
        catch (SecurityException exception)
        {
            throw new UnauthorizedAccessException(exception.Message, exception);
        }
    }
    #endregion

    #region Static Methods
    private static RegistryKey OpenBase(RegistryRoot root)
    {
        RegistryHive hive = root == RegistryRoot.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
        return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
    }
    #endregion
}
