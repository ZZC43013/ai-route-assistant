using System;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// The per-app loopback listeners live inside the UI. The native engine must
// never outlive them and keep redirecting into closed ports after a crash.
sealed class EngineLifetime : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct BasicLimits {
        public long processTime,jobTime;
        public uint flags;
        public UIntPtr min,max;
        public uint processes;
        public UIntPtr affinity;
        public uint priority,scheduling;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ExtendedLimits {
        public BasicLimits basic;
        public ulong a,b,c,d,e,f;
        public UIntPtr proc,job,peakProc,peakJob;
    }
    [DllImport("kernel32.dll",SetLastError=true)]static extern SafeFileHandle CreateJobObject(IntPtr attributes,IntPtr name);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetInformationJobObject(SafeFileHandle job,int type,ref ExtendedLimits limits,int size);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
    readonly SafeFileHandle job=CreateJobObject(IntPtr.Zero,IntPtr.Zero);
    public EngineLifetime(Process process){
        var limits=new ExtendedLimits{basic=new BasicLimits{flags=0x2000}};
        if(job.IsInvalid || !SetInformationJobObject(job,9,ref limits,Marshal.SizeOf<ExtendedLimits>()) || !AssignProcessToJobObject(job,process.Handle)){
            var ex=new Win32Exception(Marshal.GetLastWin32Error());
            job.Dispose();
            throw ex;
        }
    }
    public void Dispose()=>job.Dispose();
}
