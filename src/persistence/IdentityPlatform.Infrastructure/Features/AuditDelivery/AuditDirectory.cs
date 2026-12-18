using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Persist the Linux directory entry as well as the file contents before recording success.</summary>
internal static class AuditDirectory
{
    private const string Library = "libc", OpenCall = "open", SyncCall = "fsync";
    private const int ReadOnly = 0, DirectoryOnly = 0x10000, NoFollow = 0x20000, CloseOnExec = 0x80000;

    /// <summary>Open an existing directory without following its final path component.</summary>
    [DllImport(Library, EntryPoint = OpenCall, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern SafeFileHandle Open([In] byte[] path, int flags);

    /// <summary>Require the backing filesystem to support explicit directory synchronization.</summary>
    [DllImport(Library, EntryPoint = SyncCall, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern int Sync(SafeFileHandle directory);

    /// <summary>Also sync matching replays in case a previous process stopped immediately after rename.</summary>
    internal static void Flush(string path)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }
        using var handle = Open(Encoding.UTF8.GetBytes(path + '\0'), ReadOnly | DirectoryOnly | NoFollow | CloseOnExec);
        if (handle.IsInvalid || Sync(handle) != 0)
        {
            throw new IOException();
        }
    }
}
