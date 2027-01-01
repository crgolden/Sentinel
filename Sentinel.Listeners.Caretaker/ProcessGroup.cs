namespace Sentinel.Listeners.Caretaker;

using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal sealed partial class ProcessGroup : IDisposable
{
    private const string Kernel = "kernel32.dll";

    private const string CreateJobEntryPoint = "CreateJobObjectW";

    private const int ExtendedLimitInformation = 9;

    private const int ExtendedLimitInformationBytes = 144;

    private const int LimitFlagsOffset = 16;

    private const uint KillWhenClosed = 0x2000;

    private const uint EndedExitCode = 1;

    private readonly SafeFileHandle _job;

    private ProcessGroup(SafeFileHandle job) => _job = job;

    public void Dispose() => _job.Dispose();

    internal static ProcessGroup? Of(Process process) => OperatingSystem.IsWindows() ? Holding(process) : null;

    internal void End()
    {
        if (!TerminateJobObject(_job, EndedExitCode))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    private static ProcessGroup Holding(Process process)
    {
        var group = new ProcessGroup(CreateJobObject(nint.Zero, null));
        try
        {
            var limits = new byte[ExtendedLimitInformationBytes];
            BinaryPrimitives.WriteUInt32LittleEndian(limits.AsSpan(LimitFlagsOffset), KillWhenClosed);
            if (!SetInformationJobObject(group._job, ExtendedLimitInformation, limits, limits.Length) || (!AssignProcessToJobObject(group._job, process.SafeHandle) && !process.HasExited))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            return group;
        }
        catch
        {
            group.Dispose();
            throw;
        }
    }

    [LibraryImport(Kernel, EntryPoint = CreateJobEntryPoint, SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeFileHandle CreateJobObject(nint attributes, string? name);

    [LibraryImport(Kernel, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(SafeFileHandle job, int kind, [In] byte[] information, int length);

    [LibraryImport(Kernel, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    [LibraryImport(Kernel, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateJobObject(SafeFileHandle job, uint exitCode);
}
