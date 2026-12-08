using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace JiYuToolbox
{
    class FileCastHost
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr GetProcAddress(IntPtr h, string name);
        [DllImport("kernel32")]
        static extern IntPtr GetProcAddress(IntPtr h, IntPtr ord);
        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        static extern bool SetDllDirectoryW(string path);
        [DllImport("kernel32")]
        static extern IntPtr VirtualAlloc(IntPtr addr, uint size, uint allocType, uint protect);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr FnCreate();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnSetup(IntPtr self,
            [MarshalAs(UnmanagedType.LPWStr)] string localIp,
            [MarshalAs(UnmanagedType.LPWStr)] string sessionIp,
            ushort port, float f1, float f3, int p6, int p7, float f8,
            ushort f2, ushort f4, int p11);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnSend(IntPtr self, IntPtr buf, uint len, int timeout, int first, int last, int reserved);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnStop(IntPtr self);

        static IntPtr EmitThunk(IntPtr target, int nArgs)
        {
            var code = new List<byte>();
            code.AddRange(new byte[] { 0x8B, 0x4C, 0x24, 0x04 });
            byte off = (byte)(4 + 4 * nArgs);
            for (int i = 0; i < nArgs; i++)
                code.AddRange(new byte[] { 0xFF, 0x74, 0x24, off });
            code.Add(0xB8);
            code.AddRange(BitConverter.GetBytes(target.ToInt32()));
            code.AddRange(new byte[] { 0xFF, 0xD0 });
            code.Add(0xC2);
            code.AddRange(BitConverter.GetBytes((ushort)(4 * (nArgs + 1))));
            byte[] b = code.ToArray();
            IntPtr p = VirtualAlloc(IntPtr.Zero, (uint)b.Length, 0x3000, 0x40);
            Marshal.Copy(b, 0, p, b.Length);
            return p;
        }

        static string Arg(string[] a, string key, string def)
        {
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == key) return a[i + 1];
            return def;
        }

        static string LocalIp()
        {
            try
            {
                foreach (var ip in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
            }
            catch { }
            return "127.0.0.1";
        }

        static int Main(string[] args)
        {
            string dllDir = Arg(args, "--dll", AppDomain.CurrentDomain.BaseDirectory);
            string localIp = Arg(args, "--local", LocalIp());
            string sessionIp = Arg(args, "--session", "");
            string file = Arg(args, "--file", "");
            int port = int.Parse(Arg(args, "--port", "6054"));
            int packet = int.Parse(Arg(args, "--chunk", "1024"));
            float speed = float.Parse(Arg(args, "--speed", "8192"));
            int waitMs = int.Parse(Arg(args, "--wait", "2500"));

            if (file.Length == 0 || !File.Exists(file)) { Console.WriteLine("ERR file missing: " + file); return 1; }
            if (sessionIp.Length == 0) { Console.WriteLine("ERR --session required"); return 1; }

            SetDllDirectoryW(dllDir);
            string dll = Path.Combine(dllDir, "LibNET30.dll");
            IntPtr h = LoadLibraryW(dll);
            if (h == IntPtr.Zero) { Console.WriteLine("ERR LoadLibrary " + dll + " err=" + Marshal.GetLastWin32Error()); return 2; }

            IntPtr pCreate = GetProcAddress(h, "?RMCreateSender@@YAPAVIReliableMulticastSender@@XZ");

            if (pCreate == IntPtr.Zero) pCreate = GetProcAddress(h, new IntPtr(271));
            if (pCreate == IntPtr.Zero) { Console.WriteLine("ERR RMCreateSender not found"); return 3; }

            var create = (FnCreate)Marshal.GetDelegateForFunctionPointer(pCreate, typeof(FnCreate));
            IntPtr sender = create();
            if (sender == IntPtr.Zero) { Console.WriteLine("ERR RMCreateSender returned null"); return 4; }

            IntPtr vt = Marshal.ReadIntPtr(sender);
            IntPtr pSetup = Marshal.ReadIntPtr(vt, 4);
            var setup = (FnSetup)Marshal.GetDelegateForFunctionPointer(EmitThunk(pSetup, 11), typeof(FnSetup));
            int ok = setup(sender, localIp, sessionIp, (ushort)port, speed, 16f, 0, 1, 1.0f, (ushort)packet, 96, 1);
            Console.WriteLine("SETUP " + ok);
            if (ok != 1) return 5;

            byte[] original = File.ReadAllBytes(file);
            string name = Path.GetFileName(file);
            byte[] stream = new byte[0x218 + original.Length];
            BitConverter.GetBytes((uint)original.Length).CopyTo(stream, 0);
            byte[] wide = System.Text.Encoding.Unicode.GetBytes(name);
            int n = Math.Min(wide.Length, 0x218 - 0x10 - 2);
            Array.Copy(wide, 0, stream, 0x10, n);
            Array.Copy(original, 0, stream, 0x218, original.Length);
            Console.WriteLine("STREAM " + original.Length + " " + name);

            IntPtr pSend = Marshal.ReadIntPtr(vt, 12);
            var send = (FnSend)Marshal.GetDelegateForFunctionPointer(EmitThunk(pSend, 6), typeof(FnSend));

            int off = 0, idx = 0, okCount = 0;
            while (off < stream.Length)
            {
                int len = Math.Min(packet, stream.Length - off);
                IntPtr p = Marshal.AllocHGlobal(len);
                Marshal.Copy(stream, off, p, len);
                int r = send(sender, p, (uint)len, -1, 1, 1, 0);
                Marshal.FreeHGlobal(p);
                if (r != 0) okCount++;
                Console.WriteLine("CHUNK " + idx + " " + off + " " + len + " " + r);
                off += len; idx++;
                System.Threading.Thread.Sleep(50);
            }

            System.Threading.Thread.Sleep(waitMs);
            IntPtr pStop = Marshal.ReadIntPtr(vt, 8);
            var stop = (FnStop)Marshal.GetDelegateForFunctionPointer(EmitThunk(pStop, 0), typeof(FnStop));
            stop(sender);

            Console.WriteLine("DONE chunks=" + idx + " ok=" + okCount + " bytes=" + stream.Length);
            return okCount == idx ? 0 : 6;
        }
    }
}
