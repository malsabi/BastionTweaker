using System.Runtime.InteropServices;

namespace Bastion.EndToEnd.Machine;

internal static class NativeMethods
{
    #region Constants
    internal const uint LoadAsDataFile = 0x00000002;
    internal const int ManifestResourceType = 24;
    #endregion

    #region Static Methods
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr LoadLibraryExW(string fileName, IntPtr file, uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool FreeLibrary(IntPtr module);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr FindResourceW(IntPtr module, IntPtr name, IntPtr type);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr LoadResource(IntPtr module, IntPtr resource);

    [DllImport("kernel32.dll")]
    internal static extern IntPtr LockResource(IntPtr loaded);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern uint SizeofResource(IntPtr module, IntPtr resource);
    #endregion
}
