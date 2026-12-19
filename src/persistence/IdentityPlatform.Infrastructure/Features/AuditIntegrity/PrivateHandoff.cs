using System.Runtime.InteropServices;
using System.Text;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Protection;
using Microsoft.Win32.SafeHandles;

namespace IdentityPlatform.Infrastructure.Features.AuditIntegrity;

/// <summary>Keep file findings distinct from command failure. Never parse, create, synchronize or repair suspect files.</summary>
internal enum FileFinding
{
    Verified, Missing, Changed, Unsafe
}

/// <summary>Pin a trusted Linux directory and compare regular private files relative to that handle.</summary>
internal sealed class PrivateHandoff : IDisposable
{
    private const string Library = "libc", StatCall = "statx", OpenCall = "openat";
    private const int NoEntry = 2, NonBlocking = 0x800, CloseOnExec = 0x80000, NoTerminal = 0x100;
    private const int EmptyPath = 0x1000, NoSymlink = 0x100;
    private const uint TypeModeLinks = 0x07, ChangeTime = 0x80, Inode = 0x100, Size = 0x200;
    private const uint Required = TypeModeLinks | ChangeTime | Inode | Size;
    private const ushort Regular = 0x8000, Directory = 0x4000;
    private const ushort Read = (ushort)UnixFileMode.UserRead, Write = (ushort)UnixFileMode.UserWrite, Execute = (ushort)UnixFileMode.UserExecute;
    private static readonly byte[] Self = [0];
    private readonly SafeFileHandle root;

    /// <summary>Use the fixed Linux statx ABI, independent of libc's architecture-specific stat structure.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Status
    {
        [FieldOffset(0)] internal uint Mask;
        [FieldOffset(16)] internal uint Links;
        [FieldOffset(28)] internal ushort Mode;
        [FieldOffset(32)] internal ulong Number;
        [FieldOffset(40)] internal ulong Length;
        [FieldOffset(96)] internal long Changed;
        [FieldOffset(104)] internal uint Nanoseconds;
        [FieldOffset(136)] internal uint DeviceMajor;
        [FieldOffset(140)] internal uint DeviceMinor;
    }

    /// <summary>Read only metadata for the named entry or the pinned descriptor itself.</summary>
    [DllImport(Library, EntryPoint = StatCall, ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern int Stat(SafeFileHandle directory, [In] byte[] name, int flags, uint mask, out Status status);

    /// <summary>Do not follow symlinks or block on a FIFO substituted after the metadata check.</summary>
    [DllImport(Library, EntryPoint = OpenCall, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern SafeFileHandle Open(SafeFileHandle directory, [In] byte[] name, int flags);

    /// <summary>Check all trusted ancestors and the opened directory itself without a writable probe.</summary>
    internal PrivateHandoff(string path)
    {
        root = AuditDirectory.OpenExisting(Path.TrimEndingDirectorySeparator(PrivateStorage.RequireDirectory(path)));
        if (root.IsInvalid || Stat(root, Self, EmptyPath, Required, out var directory) != 0 ||
            (directory.Mask & Required) != Required || directory.Mode != (Directory | Read | Write | Execute))
        {
            root.Dispose();
            throw new IOException();
        }
    }

    /// <summary>Accept only the original, singly linked private regular file throughout the comparison.</summary>
    internal FileFinding Compare(AuditDispatch dispatch, byte[] expected)
    {
        var name = Encoding.UTF8.GetBytes(AuditSpool.FileName(dispatch) + '\0');
        if (Stat(root, name, NoSymlink, Required, out var initial) != 0)
        {
            return Marshal.GetLastPInvokeError() == NoEntry ? FileFinding.Missing : FileFinding.Unsafe;
        }
        if ((initial.Mask & Required) != Required || initial.Links != 1 ||
            (initial.Mode != (Regular | Read) && initial.Mode != (Regular | Read | Write)) ||
            initial.Length > PrivateStorage.MaximumFileBytes)
        {
            return FileFinding.Unsafe;
        }
        var flags = AuditDirectory.Flags(RuntimeInformation.ProcessArchitecture);
        using var file = Open(root, name, flags.NoFollow | NonBlocking | CloseOnExec | NoTerminal);
        if (file.IsInvalid || !Unchanged(file, Self, EmptyPath, initial))
        {
            return FileFinding.Unsafe;
        }
        try
        {
            var equal = initial.Length == (ulong)expected.Length && Matches(file, expected);
            if (!Unchanged(file, Self, EmptyPath, initial) || !Unchanged(root, name, NoSymlink, initial))
            {
                return FileFinding.Unsafe;
            }
            return equal ? FileFinding.Verified : FileFinding.Changed;
        }
        catch (IOException) { return FileFinding.Unsafe; }
        catch (UnauthorizedAccessException) { return FileFinding.Unsafe; }
    }

    /// <summary>Read no more than the canonical document and a single byte to detect concurrent growth.</summary>
    private static bool Matches(SafeFileHandle file, byte[] expected)
    {
        var actual = new byte[expected.Length + 1];
        var offset = 0;
        while (offset < actual.Length)
        {
            var read = RandomAccess.Read(file, actual.AsSpan(offset), offset);
            if (read == 0)
            {
                break;
            }
            offset += read;
        }
        return actual.AsSpan(0, offset).SequenceEqual(expected);
    }

    /// <summary>Check identity, size, metadata-change time and permissions before trusting any read.</summary>
    private static bool Unchanged(SafeFileHandle handle, byte[] name, int flags, Status before) =>
        Stat(handle, name, flags, Required, out var after) == 0 && (after.Mask & Required) == Required &&
        before.Number == after.Number && before.DeviceMajor == after.DeviceMajor && before.DeviceMinor == after.DeviceMinor &&
        before.Length == after.Length && before.Mode == after.Mode && before.Links == after.Links &&
        before.Changed == after.Changed && before.Nanoseconds == after.Nanoseconds;

    /// <summary>Release only the read-only directory handle.</summary>
    public void Dispose() => root.Dispose();
}
