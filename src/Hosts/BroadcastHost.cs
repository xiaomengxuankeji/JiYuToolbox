using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace JiYuToolbox
{
    class BroadcastHost
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string p);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr GetProcAddress(IntPtr h, string n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string p);
        [DllImport("ole32.dll")] static extern int CoInitialize(IntPtr p);
        [DllImport("kernel32.dll")] static extern IntPtr VirtualAlloc(IntPtr addr, uint size, uint type, uint protect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetMessage(out MSG m, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint msg; public IntPtr w, l; public uint time; public int x, y; }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr FnEvt(uint k);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr FnLayer(IntPtr evt);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr FnCreate(IntPtr p, uint K, IntPtr server, int flag, IntPtr hmon, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr FnCreate5(IntPtr p, uint K, IntPtr server, int flag, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FnSend(IntPtr self, IntPtr a1, IntPtr pkt, int len);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FnThunk(IntPtr self, IntPtr fn, uint a1, uint a2, uint a3);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] delegate int FnRun(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] delegate int FnSetQ(IntPtr self, int q);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] delegate int FnSetWnd(IntPtr self, IntPtr hwnd, int mode);

        const string EXP_27 = "?CreateInstance@IScreenBroadcastActive@@SAHPAUtagBROADCASTPARAMS@@KPAUIELCTCPServer@@HPAUHMONITOR__@@AAPAV1@@Z";
        const string EXP_207 = "?CreateInstance@IScreenBroadcastActive@@SAHPAUtagBROADCASTPARAMS@@KPAUIELCTCPServer@@HAAPAV1@@Z";

        static readonly object udpLock = new object();
        static UdpClient gUdp;
        static IPEndPoint gTarget;
        static FnSend gSendDelegate;

        static void Out(string s)
        {
            try { Console.Out.WriteLine(s); Console.Out.Flush(); } catch { }
        }

        static byte[] StubBytes(int retBytes, int kind)
        {

            var l = new System.Collections.Generic.List<byte>();
            if (kind == 3) { l.Add(0xD9); l.Add(0xEE); }
            if (kind == 1) { l.Add(0xB8); l.AddRange(BitConverter.GetBytes(unchecked((int)0x80004002))); }
            else if (kind == 2) { l.Add(0xB8); l.AddRange(BitConverter.GetBytes(1)); }
            else { l.Add(0x33); l.Add(0xC0); }
            l.Add(0xC2); l.Add((byte)(retBytes & 0xFF)); l.Add((byte)((retBytes >> 8) & 0xFF));
            return l.ToArray();
        }

        static int SendImpl(IntPtr self, IntPtr a1, IntPtr pkt, int len)
        {
            try
            {
                if (len <= 0 || len > 0x20000) return 0;
                UdpClient u = gUdp;
                if (u == null) return 0;
                byte[] b = new byte[len];
                Marshal.Copy(pkt, b, 0, len);
                lock (udpLock) { if (gUdp != null) u.Send(b, len, gTarget); }
            }
            catch { }
            return 0;
        }

        static IntPtr BuildFakeServer()
        {
            gSendDelegate = SendImpl;
            IntPtr ps = Marshal.GetFunctionPointerForDelegate(gSendDelegate);
            IntPtr vt = VirtualAlloc(IntPtr.Zero, 0x400, 0x3000, 0x40);
            for (int k = 0; k < 64; k++)
            {
                if (k == 3) { Marshal.WriteIntPtr(vt, k * 4, ps); continue; }
                int retBytes = 0, kind = 0;
                if (k == 0) { retBytes = 0x0C; kind = 1; }
                else if (k == 1) { retBytes = 0x04; kind = 2; }
                else if (k == 2) { retBytes = 0x04; }
                else if (k == 4) { retBytes = 0x04; kind = 3; }
                byte[] code = StubBytes(retBytes, kind);
                IntPtr mem = VirtualAlloc(IntPtr.Zero, 0x80, 0x3000, 0x40);
                Marshal.Copy(code, 0, mem, code.Length);
                Marshal.WriteIntPtr(vt, k * 4, mem);
            }
            IntPtr obj = VirtualAlloc(IntPtr.Zero, 0x80, 0x3000, 0x40);
            for (int k = 0; k < 0x80; k++) Marshal.WriteByte(obj, k, 0);
            Marshal.WriteIntPtr(obj, 0, vt);
            return obj;
        }

        static IntPtr InitThunk()
        {
            byte[] stub = new byte[] {
                0x8B,0x4C,0x24,0x04,
                0x8B,0x44,0x24,0x08,
                0xFF,0x74,0x24,0x14,
                0xFF,0x74,0x24,0x14,
                0xFF,0x74,0x24,0x14,
                0xFF,0xD0,
                0xC2,0x14,0x00
            };
            IntPtr mem = VirtualAlloc(IntPtr.Zero, 0x100, 0x3000, 0x40);
            Marshal.Copy(stub, 0, mem, stub.Length);
            return mem;
        }

        static uint IpToU32(string ip)
        {
            var b = IPAddress.Parse(ip).GetAddressBytes();
            return (uint)(b[0] | (b[1] << 8) | (b[2] << 16) | (b[3] << 24));
        }

        static string LocalIp()
        {
            string fallbackIp = null;
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    byte[] b = ua.Address.GetAddressBytes();
                    if (b[0] == 169) { if (fallbackIp == null) fallbackIp = ua.Address.ToString(); continue; }
                    return ua.Address.ToString();
                }
            }
            return fallbackIp;
        }

        static string NormalizeVer(string v)
        {
            if (string.IsNullOrEmpty(v)) return null;
            v = v.Trim().ToLowerInvariant();
            if (v == "27" || v == "2.7" || v == "2022" || v == "2023" || v == "2024" || v == "2025") return "27";
            if (v == "207" || v == "2.07" || v == "2016" || v == "2017" || v == "2021") return "207";
            return null;
        }

        [STAThread]
        static int Main(string[] args)
        {
            string dllDir = null, groupIp = null, localIp = null, ver = null;
            int port = 0;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--dll") dllDir = args[++i];
                else if (args[i] == "--group") groupIp = args[++i];
                else if (args[i] == "--port") int.TryParse(args[++i], out port);
                else if (args[i] == "--ip") localIp = args[++i];
                else if (args[i] == "--ver") ver = NormalizeVer(args[++i]);
            }
            if (string.IsNullOrEmpty(dllDir) || string.IsNullOrEmpty(groupIp) || port <= 0)
            {
                Out("ERROR: 参数缺失（--dll/--group/--port）");
                return 2;
            }
            if (string.IsNullOrEmpty(localIp)) localIp = LocalIp();
            if (string.IsNullOrEmpty(localIp)) { Out("ERROR: 未检测到本机 IPv4"); return 2; }

            try
            {
                CoInitialize(IntPtr.Zero);
                SetDllDirectory(dllDir);
                gTarget = new IPEndPoint(IPAddress.Parse(groupIp), port);
                gUdp = new UdpClient();
                try
                {
                    gUdp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 32);
                    gUdp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, IPAddress.Parse(localIp));
                }
                catch { }

                IntPtr hwnd = CreateWindowExW(0, "STATIC", "jy-broadcast", 0x80000000u, 0, 0, 2, 2, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                uint ip = IpToU32(localIp);

                IntPtr hCom = LoadLibrary(Path.Combine(dllDir, "LibComLayer.dll"));
                if (hCom == IntPtr.Zero) { Out("ERROR: 加载 LibComLayer.dll 失败 err=" + Marshal.GetLastWin32Error()); return 3; }
                IntPtr fe = GetProcAddress(hCom, "?CreateEventManager@@YAPAVIEventItemManager@@K@Z");
                IntPtr fl = GetProcAddress(hCom, "?CreateCommunicationLayer@@YAPAVICommunicationLayer@@PAVIEventItemManager@@@Z");
                if (fe == IntPtr.Zero || fl == IntPtr.Zero) { Out("ERROR: LibComLayer 导出缺失"); return 3; }
                IntPtr evt = ((FnEvt)Marshal.GetDelegateForFunctionPointer(fe, typeof(FnEvt)))(0x500000);
                IntPtr srv = ((FnLayer)Marshal.GetDelegateForFunctionPointer(fl, typeof(FnLayer)))(evt);
                if (srv == IntPtr.Zero) { Out("ERROR: 创建通信层失败"); return 3; }
                IntPtr startFn = Marshal.ReadIntPtr(Marshal.ReadIntPtr(srv), 0x20);
                FnThunk thunk = (FnThunk)Marshal.GetDelegateForFunctionPointer(InitThunk(), typeof(FnThunk));
                Out("comm start ret=" + thunk(srv, startFn, ip, ip, 4705));

                IntPtr h = LoadLibrary(Path.Combine(dllDir, "LibDeskMonitor.dll"));
                if (h == IntPtr.Zero) { Out("ERROR: 加载 LibDeskMonitor.dll 失败 err=" + Marshal.GetLastWin32Error()); return 3; }

                bool use27;
                IntPtr fn;
                if (ver == "27")
                {
                    fn = GetProcAddress(h, EXP_27); use27 = true;
                    if (fn == IntPtr.Zero) { Out("WARN: 未找到 2.7 导出，回退 2.07"); fn = GetProcAddress(h, EXP_207); use27 = false; }
                }
                else if (ver == "207")
                {
                    fn = GetProcAddress(h, EXP_207); use27 = false;
                    if (fn == IntPtr.Zero) { Out("WARN: 未找到 2.07 导出，回退 2.7"); fn = GetProcAddress(h, EXP_27); use27 = true; }
                }
                else
                {
                    fn = GetProcAddress(h, EXP_27); use27 = fn != IntPtr.Zero;
                    if (!use27) fn = GetProcAddress(h, EXP_207);
                }
                if (fn == IntPtr.Zero) { Out("ERROR: CreateInstance 导出缺失"); return 3; }
                Out("ABI=" + (use27 ? "2.7 (6参数)" : "2.07 (5参数)"));

                IntPtr buf = Marshal.AllocHGlobal(0x400);
                for (int k = 0; k < 0x400; k++) Marshal.WriteByte(buf, k, 0);
                Marshal.WriteInt32(buf, 0x00, 1);
                Marshal.WriteInt32(buf, 0x0C, unchecked((int)IpToU32(groupIp)));
                Marshal.WriteInt16(buf, 0x10, (short)port);
                Marshal.WriteInt32(buf, 0x12, unchecked((int)ip));
                Marshal.WriteInt16(buf, 0x16, (short)port);
                Marshal.WriteInt32(buf, 0x30, 2);
                Marshal.WriteInt32(buf, 0x34, 0x5000);
                Marshal.WriteInt32(buf, 0x38, 0x5A0);
                Marshal.WriteInt32(buf, 0x3C, 1);
                Marshal.WriteInt32(buf, 0x40, 25);
                Marshal.WriteInt32(buf, 0x44, 75);
                Marshal.WriteInt32(buf, 0x48, 1);
                Marshal.WriteInt32(buf, 0x4C, unchecked((int)ip));
                Marshal.WriteInt32(buf, 0x50, 5);
                Marshal.WriteInt32(buf, 0x54, 12);
                Marshal.WriteInt32(buf, 0x58, 16);

                IntPtr hmon = MonitorFromWindow(GetDesktopWindow(), 1);
                IntPtr fake = BuildFakeServer();
                IntPtr obj = IntPtr.Zero;
                IntPtr cr = use27
                    ? ((FnCreate)Marshal.GetDelegateForFunctionPointer(fn, typeof(FnCreate)))(buf, ip, fake, 1, hmon, out obj)
                    : ((FnCreate5)Marshal.GetDelegateForFunctionPointer(fn, typeof(FnCreate5)))(buf, ip, fake, 1, out obj);
                if (cr == IntPtr.Zero || obj == IntPtr.Zero) { Out("ERROR: CreateInstance 失败（版本/位数不匹配？）"); return 4; }
                IntPtr ovt = Marshal.ReadIntPtr(obj);
                if (use27)
                {

                    try { ((FnSetWnd)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(ovt, 0x14), typeof(FnSetWnd)))(obj, hwnd, 0x546); } catch (Exception e) { Out("SetWnd ex=" + e.Message); }
                    try { ((FnSetQ)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(ovt, 0x10), typeof(FnSetQ)))(obj, 75); } catch (Exception e) { Out("SetQ ex=" + e.Message); }
                    try { ((FnRun)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(ovt, 0x04), typeof(FnRun)))(obj); } catch (Exception e) { Out("Run ex=" + e.Message); }
                }
                else
                {

                    try { ((FnSetQ)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(ovt, 0x14), typeof(FnSetQ)))(obj, 75); } catch (Exception e) { Out("SetQ ex=" + e.Message); }
                    try { ((FnRun)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(ovt, 0x04), typeof(FnRun)))(obj); } catch (Exception e) { Out("Run ex=" + e.Message); }
                }
                Out("READY " + groupIp + ":" + port + " ip=" + localIp + " abi=" + (use27 ? "2.7" : "2.07"));

                MSG m;
                while (GetMessage(out m, IntPtr.Zero, 0, 0))
                {
                    TranslateMessage(ref m);
                    DispatchMessage(ref m);
                }
                return 0;
            }
            catch (Exception e)
            {
                Out("ERROR: " + e.Message);
                return 9;
            }
        }
    }
}
