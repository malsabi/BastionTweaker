using System.Runtime.InteropServices;
using Bastion.Windows.Cleaning;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Threading;

namespace Bastion.Windows.Unlock;

/// <summary>
/// Finds processes with an open handle to a file, or to anything inside a folder, by
/// listing every handle in the system. It catches what the Restart Manager misses, such as
/// a folder held open or a file opened by a program the Restart Manager does not track.
///
/// Each handle is copied into Bastion's process and asked for its type first: only handles
/// to files on disk are asked for their path, because asking a pipe can hang. The search
/// stops when its time is up.
/// </summary>
internal static unsafe partial class OpenHandleScanner
{
    #region Constants
    private const int SystemExtendedHandleInformation = 64;
    private const int InfoLengthMismatch = unchecked((int)0xC0000004);
    private const int LargestBuffer = 512 * 1024 * 1024;
    private const uint DuplicateSameAccess = 0x00000002;
    #endregion

    #region Static Methods
    /// <summary>
    /// The process numbers holding the path, except Bastion's own.
    /// </summary>
    internal static IReadOnlySet<int> Find(string finalPath, bool isFolder, TimeSpan timeLimit, CancellationToken cancellationToken)
    {
        HashSet<int> holders = [];
        byte[]? buffer = ReadHandleTable();

        if (buffer == null)
            return holders;

        int ownId = (int)PInvoke.GetCurrentProcessId();
        DateTime deadline = DateTime.UtcNow + timeLimit;
        string target = finalPath.TrimEnd('\\');
        Dictionary<int, SafeFileHandle?> processes = [];

        try
        {
            fixed (byte* table = buffer)
            {
                long count = (long)*(nuint*)table;
                HandleEntry* entries = (HandleEntry*)(table + (2 * sizeof(nuint)));

                for (long index = 0; index < count; index++)
                {
                    if (cancellationToken.IsCancellationRequested || DateTime.UtcNow > deadline)
                        break;

                    HandleEntry entry = entries[index];
                    int processId = (int)entry.UniqueProcessId;

                    if (processId == ownId || processId <= 4 || holders.Contains(processId))
                        continue;

                    SafeFileHandle? process = OpenForDuplicate(processes, processId);

                    if (process == null)
                        continue;

                    string? path = PathOf(process, entry.HandleValue);

                    if (path != null && Matches(path, target, isFolder))
                        holders.Add(processId);
                }
            }
        }
        finally
        {
            foreach (SafeFileHandle? process in processes.Values)
                process?.Dispose();
        }

        return holders;
    }

    private static bool Matches(string path, string target, bool isFolder)
    {
        if (string.Equals(path, target, StringComparison.OrdinalIgnoreCase))
            return true;

        return isFolder && path.StartsWith(target + "\\", StringComparison.OrdinalIgnoreCase);
    }

    private static SafeFileHandle? OpenForDuplicate(Dictionary<int, SafeFileHandle?> processes, int processId)
    {
        if (processes.TryGetValue(processId, out SafeFileHandle? existing))
            return existing;

        SafeFileHandle opened = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_DUP_HANDLE, false, (uint)processId);
        SafeFileHandle? usable = opened.IsInvalid ? null : opened;

        if (usable == null)
            opened.Dispose();

        processes[processId] = usable;
        return usable;
    }

    private static string? PathOf(SafeFileHandle process, nuint handleValue)
    {
        HANDLE copy;
        HANDLE own = PInvoke.GetCurrentProcess();

        if (!PInvoke.DuplicateHandle((HANDLE)process.DangerousGetHandle(), (HANDLE)(nint)handleValue, own, &copy, 0, false, (DUPLICATE_HANDLE_OPTIONS)DuplicateSameAccess))
            return null;

        using SafeFileHandle duplicate = new SafeFileHandle(copy, true);

        // Only files on disk: asking a pipe or a device for its name can hang.
        if (PInvoke.GetFileType(duplicate) != FILE_TYPE.FILE_TYPE_DISK)
            return null;

        try
        {
            return FinalPath.Of(duplicate);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static byte[]? ReadHandleTable()
    {
        int length = 4 * 1024 * 1024;

        while (length <= LargestBuffer)
        {
            byte[] buffer = new byte[length];
            int status;
            int returned;

            fixed (byte* pointer = buffer)
            {
                status = NtQuerySystemInformation(SystemExtendedHandleInformation, pointer, length, &returned);
            }

            if (status == 0)
                return buffer;

            if (status != InfoLengthMismatch)
                return null;

            length = Math.Max(length * 2, returned + (1024 * 1024));
        }

        return null;
    }

    [LibraryImport("ntdll.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int NtQuerySystemInformation(int informationClass, void* information, int length, int* returnedLength);
    #endregion

    /// <summary>
    /// SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct HandleEntry
    {
        public nint Object;
        public nuint UniqueProcessId;
        public nuint HandleValue;
        public uint GrantedAccess;
        public ushort CreatorBackTraceIndex;
        public ushort ObjectTypeIndex;
        public uint HandleAttributes;
        public uint Reserved;
    }
}
