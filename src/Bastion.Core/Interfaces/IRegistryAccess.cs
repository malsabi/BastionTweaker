using Bastion.Core.Enums;
using Bastion.Core.Models;

namespace Bastion.Core.Interfaces;

/// <summary>
/// The registry reads and writes startup entries need, in the 64-bit view.
/// </summary>
public interface IRegistryAccess
{
    /// <summary>
    /// The key's string values, with environment variables left as written. A missing key
    /// has none.
    /// </summary>
    public IReadOnlyList<RegistryStringValue> ReadStrings(RegistryRoot root, string keyPath);

    public byte[]? ReadBinary(RegistryRoot root, string keyPath, string valueName);

    /// <summary>
    /// Writes a binary value, creating the key when needed. Throws
    /// <see cref="UnauthorizedAccessException"/> without the rights to write.
    /// </summary>
    public void WriteBinary(RegistryRoot root, string keyPath, string valueName, byte[] data);
}
