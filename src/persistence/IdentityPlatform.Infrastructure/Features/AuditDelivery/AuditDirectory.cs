using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Persist the Linux directory entry as well as the file contents before recording success.</summary>
internal static class AuditDirectory
{
    private const string Library = "libc", OpenCall = "open", SyncCall = "fsync";
    private const int ReadOnly = 0, CloseOnExec = 0x80000;
    private const int X64Directory = 0x10000, X64NoFollow = 0x20000, ArmDirectory = 0x4000, ArmNoFollow = 0x8000;

    /// <summary>Use Linux fcntl values for the calling ABI. Never silently substitute a different architecture's flags.</summary>
    internal static (int DirectoryOnly, int NoFollow) Flags(Architecture architecture) => architecture switch
    {
        Architecture.X64 or Architecture.X86 => (X64Directory, X64NoFollow),
        Architecture.Arm64 or Architecture.Arm => (ArmDirectory, ArmNoFollow),
        _ => throw new PlatformNotSupportedException()
    };

    /// <summary>Open an existing directory without following its final path component.</summary>
    [DllImport(Library, EntryPoint = OpenCall, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern SafeFileHandle Open([In] byte[] path, int flags);

    /// <summary>Require the backing filesystem to support explicit directory synchronization.</summary>
    [DllImport(Library, EntryPoint = SyncCall, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern int Sync(SafeFileHandle directory);

    /// <summary>Pin the existing directory without creating a file or following its final component.</summary>
    internal static SafeFileHandle OpenExisting(string path)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }
        var flags = Flags(RuntimeInformation.ProcessArchitecture);
        return Open(Encoding.UTF8.GetBytes(path + '\0'), ReadOnly | flags.DirectoryOnly | flags.NoFollow | CloseOnExec);
    }

    /// <summary>Also sync matching replays in case a previous process stopped immediately after rename.</summary>
    internal static void Flush(string path)
    {
        using var handle = OpenExisting(path);
        if (handle.IsInvalid || Sync(handle) != 0)
        {
            throw new IOException();
        }
    }
}
