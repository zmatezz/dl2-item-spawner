using System;
using System.Runtime.InteropServices;

namespace DL2ItemSpawner
{
    internal static class NativeMethods
    {
        public const uint PROCESS_VM_READ = 0x0010;
        public const uint PROCESS_VM_WRITE = 0x0020;
        public const uint PROCESS_VM_OPERATION = 0x0008;
        public const uint PROCESS_QUERY_INFORMATION = 0x0400;
        public const uint PROCESS_ALL_ACCESS_NEEDED =
            PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION;

        public const uint MEM_COMMIT = 0x1000;
        public const uint MEM_RESERVE = 0x2000;
        public const uint MEM_RELEASE = 0x8000;
        public const uint MEM_FREE = 0x10000;

        public const uint PAGE_EXECUTE_READWRITE = 0x40;

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORY_BASIC_INFORMATION
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public uint __alignment1;
            public ulong RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
            public uint __alignment2;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ReadProcessMemory(
            IntPtr hProcess,
            IntPtr lpBaseAddress,
            byte[] lpBuffer,
            int nSize,
            out IntPtr lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool WriteProcessMemory(
            IntPtr hProcess,
            IntPtr lpBaseAddress,
            byte[] lpBuffer,
            int nSize,
            out IntPtr lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualAllocEx(
            IntPtr hProcess,
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint flAllocationType,
            uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool VirtualFreeEx(
            IntPtr hProcess,
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool VirtualProtectEx(
            IntPtr hProcess,
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint flNewProtect,
            out uint lpflOldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern UIntPtr VirtualQueryEx(
            IntPtr hProcess,
            IntPtr lpAddress,
            out MEMORY_BASIC_INFORMATION lpBuffer,
            UIntPtr dwLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool FlushInstructionCache(
            IntPtr hProcess,
            IntPtr lpBaseAddress,
            UIntPtr dwSize);

        public static byte[] ReadBytes(IntPtr hProcess, long address, int size)
        {
            byte[] buf = new byte[size];
            IntPtr read;
            if (!ReadProcessMemory(hProcess, new IntPtr(address), buf, size, out read) || read.ToInt64() != size)
                return null;
            return buf;
        }

        public static bool WriteBytes(IntPtr hProcess, long address, byte[] data)
        {
            IntPtr written;
            return WriteProcessMemory(hProcess, new IntPtr(address), data, data.Length, out written)
                   && written.ToInt64() == data.Length;
        }

        public static bool WriteProtectedBytes(IntPtr hProcess, long address, byte[] data)
        {
            uint oldProt;
            IntPtr addr = new IntPtr(address);
            UIntPtr sz = new UIntPtr((uint)data.Length);
            if (!VirtualProtectEx(hProcess, addr, sz, PAGE_EXECUTE_READWRITE, out oldProt))
                return false;

            bool ok = WriteBytes(hProcess, address, data);
            FlushInstructionCache(hProcess, addr, sz);

            uint unused;
            VirtualProtectEx(hProcess, addr, sz, oldProt, out unused);
            return ok;
        }

        public static int ReadInt32(IntPtr hProcess, long address)
        {
            byte[] b = ReadBytes(hProcess, address, 4);
            return b == null ? 0 : BitConverter.ToInt32(b, 0);
        }

        public static long ReadInt64(IntPtr hProcess, long address)
        {
            byte[] b = ReadBytes(hProcess, address, 8);
            return b == null ? 0 : BitConverter.ToInt64(b, 0);
        }

        public static float ReadFloat(IntPtr hProcess, long address)
        {
            byte[] b = ReadBytes(hProcess, address, 4);
            return b == null ? 0f : BitConverter.ToSingle(b, 0);
        }

        public static byte ReadByte(IntPtr hProcess, long address)
        {
            byte[] b = ReadBytes(hProcess, address, 1);
            return b == null ? (byte)0 : b[0];
        }

        public static long AllocNear(IntPtr hProcess, long targetAddress, int size)
        {
            const long granularity = 0x10000;
            const long maxRange = 0x60000000; // ~1.5 GB (safely inside +/-2GB rel32 range)

            long minAddr = Math.Max(0x10000L, targetAddress - maxRange);
            long maxAddr = targetAddress + maxRange;

            // Search upwards then downwards from targetAddress
            long[] starts = { targetAddress, minAddr };
            foreach (long s in starts)
            {
                long addr = (s + granularity - 1) & ~(granularity - 1);
                long end = (s == targetAddress) ? maxAddr : targetAddress;
                while (addr < end)
                {
                    MEMORY_BASIC_INFORMATION mbi;
                    UIntPtr ret = VirtualQueryEx(
                        hProcess,
                        new IntPtr(addr),
                        out mbi,
                        new UIntPtr((uint)Marshal.SizeOf(typeof(MEMORY_BASIC_INFORMATION))));
                    if (ret == UIntPtr.Zero)
                        break;

                    long regionBase = mbi.BaseAddress.ToInt64();
                    long regionSize = (long)mbi.RegionSize;
                    if (regionSize <= 0)
                        break;

                    if (mbi.State == MEM_FREE && regionSize >= size)
                    {
                        long candidate = (regionBase + granularity - 1) & ~(granularity - 1);
                        if (candidate + size <= regionBase + regionSize &&
                            Math.Abs(candidate - targetAddress) <= maxRange)
                        {
                            IntPtr alloc = VirtualAllocEx(
                                hProcess,
                                new IntPtr(candidate),
                                new UIntPtr((uint)size),
                                MEM_COMMIT | MEM_RESERVE,
                                PAGE_EXECUTE_READWRITE);
                            if (alloc != IntPtr.Zero)
                                return alloc.ToInt64();
                        }
                    }

                    addr = regionBase + regionSize;
                }
            }

            return 0;
        }
    }
}
