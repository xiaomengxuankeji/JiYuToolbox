using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace JiYuToolbox
{
    public partial class TeacherSimCore
    {
        static readonly string MCAST = "224.50" + ".50.42";

        static readonly string MCAST2 = "224.60" + ".60.43";
        const int PORT = 4705;

        const int DISC_PORT = 4988;

        static readonly string TEACHER_GROUP = "224.20" + ".20.20";
        const int TEACHER_PORT = 4808;
        static readonly string SESSION_MCAST_PREFIX = "225" + ".2";
        const int SESSION_BASE_PORT = 5000;
        const int SESSION_PORT_STRIDE = 0x200;
        static readonly Guid TGUID = new Guid("F96A6D19-5B29-46B9-AB95-8A143ECDDC26");

        static readonly byte[] GUID_LPNT = new byte[] { 0xaa, 0x3a, 0x8d, 0xbe, 0x2b, 0x90, 0x66, 0x45, 0x90, 0x8e, 0xa2, 0x95, 0x26, 0x21, 0x85, 0x40 };
        static readonly byte[] GUID_DMOC = new byte[] { 0xce, 0x90, 0xfd, 0x38, 0x3d, 0xf5, 0x84, 0x4c, 0x85, 0x7f, 0xa3, 0x51, 0x83, 0xc0, 0x51, 0xf3 };
        static readonly byte[] GUID_CMD = new byte[] { 0xf9, 0x6a, 0x6d, 0x19, 0x5b, 0x29, 0x46, 0xb9, 0xab, 0x95, 0x8a, 0x14, 0x3e, 0xcd, 0xdc, 0x26 };

        const uint M_OONC = 0x434E4F4F, M_NANC = 0x434E414E, M_CANC = 0x434E4143;
        const uint M_WACA = 0x41434157, M_SRNT = 0x544E5253, M_LPNT = 0x544E504C;
        const uint M_KACA = 0x4143414B, M_TRMC = 0x434D5254, M_TRNT = 0x544E5254;
        const uint M_DENT = 0x544E4544, M_LANT = 0x544E414C, M_ANNO = 0x4F4E4E41;
        const uint M_LOGI = 0x49474F4C, M_MESS = 0x5353454D, M_DMOC = 0x434F4D44;
        const uint M_LOGO = 0x4F474F4C;

        const uint M_TQNC = 0x434E5154, M_TFNC = 0x434E4654, M_PANC = 0x434E4150;

        const uint M_FNXT = 0x54584E46;
        const uint M_NCTC = 0x4354434E, M_TRXT = 0x54585254;

        const uint M_JRTC = 0x4354524A;

        const uint M_SINC = 0x434E4953;

        public string LocalIp { get; private set; }
        public int ChannelId { get; private set; }

        public string RealTeacherIp
        {
            get { lock (realLock) { return realTeacherFound ? realTeacherIp : ""; } }
        }

        public int SeenPeerCount
        {
            get { lock (studentsLock) { return seenPeers.Count; } }
        }

        public int RealTeacherChannel
        {
            get { lock (realLock) { return realChannel; } }
        }
        bool IsRealTeacher(string ip)
        {
            lock (realLock) return realTeacherFound && ip == realTeacherIp;
        }
        public string SMCAST { get; private set; }
        public int SPORT { get; private set; }
        public bool Running { get; private set; }

        public readonly Dictionary<string, StudentInfo> Students = new Dictionary<string, StudentInfo>();
        readonly object studentsLock = new object();

        readonly HashSet<string> seenPeers = new HashSet<string>();

        Socket sock, sock2, sockSniff, sockDisc;
        uint ooncSeq = 0, cmdSeq = 0;

        readonly uint teacherNodeId;
        Thread thBroadcast, thSession, thMainRecv, thSessionRecv, thSniff, thDisc;
        volatile bool runningFlag;

        public enum BroadcastMode { Normal, LowTraffic, Stealth }
        private BroadcastMode broadcastMode = BroadcastMode.Normal;
        private System.Threading.Timer broadcastTimer;
        private int broadcastCycle = 0;

        class ReplayPacket { public byte[] Data; public IPEndPoint Target; }
        volatile bool replayCapture;
        readonly object replayLock = new object();
        readonly List<ReplayPacket> replayCache = new List<ReplayPacket>();

        static readonly object realLock = new object();
        static bool realTeacherFound;
        static string realTeacherIp = "";
        static uint realNodeId;
        static byte[] realGuid;

        static byte[] realTqncPkt;
        static byte[] realFnxtPkt;

        static int realDiscPort;
        static int realSessPort;
        static int realChannel;
        static string realName = "";
        static uint selfNodeId;
        static string selfLocalIp = "";
        static Action<string> logSink;

        volatile bool hijackActive;
        DateTime hijackUntil;

        DateTime fnxtUntil;
        int hijackTick;

        RawUdp rawKick;
        readonly object rawLock = new object();

        volatile bool silentMode;
        public bool SilentMode { get { return silentMode; } }
        public void SetSilentMode(bool on)
        {
            silentMode = on;
            Log(on
                ? "[静默] 已开启：停发全部教师宣告，仅以真实教师身份转发命令（不会把老师踢下线）"
                : "[静默] 已关闭：恢复教师宣告（会接管学生列表）");
        }

        public enum ProtocolMode { Auto, V2015, V6, V2021, V2022, V2023, V2024, V2025 }
        private ProtocolMode protocolMode = ProtocolMode.Auto;
        public ProtocolMode GetProtocolMode() { return protocolMode; }
        public void SetProtocolMode(ProtocolMode mode)
        {
            protocolMode = mode;
            Log("[协议] 版本模式切换为：" + ProtocolModeName(mode));
        }
        static string ProtocolModeName(ProtocolMode m)
        {
            switch (m)
            {
                case ProtocolMode.V2015: return "极域 2015（ANNO 宣告）";
                case ProtocolMode.V6: return "极域 V6.0 / 2017";
                case ProtocolMode.V2021: return "极域 2021";
                case ProtocolMode.V2022: return "极域 2022";
                case ProtocolMode.V2023: return "极域 2023";
                case ProtocolMode.V2024: return "极域 2024";
                case ProtocolMode.V2025: return "极域 2025";
                default: return "自动（全版本兼容）";
            }
        }

        bool UseV2021 { get { return protocolMode >= ProtocolMode.V2021; } }
        bool UseV2022 { get { return protocolMode >= ProtocolMode.V2022; } }
        bool UseV2024 { get { return protocolMode >= ProtocolMode.V2024; } }
        bool UseV2025 { get { return protocolMode >= ProtocolMode.V2025; } }
        bool UseV6 { get { return protocolMode == ProtocolMode.Auto || protocolMode == ProtocolMode.V2015 || protocolMode == ProtocolMode.V6; } }

        bool UseAnno { get { return protocolMode == ProtocolMode.Auto || protocolMode == ProtocolMode.V2015 || protocolMode == ProtocolMode.V6; } }

        bool SendExtended { get { return protocolMode >= ProtocolMode.V2021; } }

        bool SendTrxt { get { return protocolMode >= ProtocolMode.V2022; } }

        bool SendNctc { get { return protocolMode >= ProtocolMode.V2024; } }

        bool HighFreqProbe { get { return protocolMode >= ProtocolMode.V2025; } }

        readonly Dictionary<string, PreviewState> previews = new Dictionary<string, PreviewState>();
        readonly Dictionary<string, uint> completedFrames = new Dictionary<string, uint>();
        readonly Dictionary<string, System.Threading.Timer> bsTimers = new Dictionary<string, System.Threading.Timer>();

        readonly HashSet<string> previewRequested = new HashSet<string>();

        uint lpntVersion = 0x1000;

        static readonly bool TraceRx = Environment.GetEnvironmentVariable("JY_TRACE") == "1";

        public event Action<string> OnLog;
        public event Action<StudentInfo> OnStudentChanged;
        public event Action<string, string> OnPreviewSaved;

        public event Action<string, byte[]> OnMonitorFrame;

        public bool Monitoring { get; private set; }
        readonly object monitorLock = new object();

        public event Action<string, byte[], int, int> OnRemoteFrame;
        public event Action<string, bool> OnRemoteViewState;
        public event Action<string, bool> OnRemoteControlState;
        const int TCP_COMM_PORT = 4806;
        const uint UMSP_VERSION = 0x10000;
        const uint UMSP_SELECT_MAGIC = 0x4F434853;
        const uint UMSP_DATA_MAGIC = 0x43504B54;
        const uint DESK_CHANNEL = 10;
        const int MAX_FRAME_SIZE = 0x241800;
        const uint MAGIC_JPEG = 0x46524A48;
        const uint MAGIC_H264 = 0x46524848;

        class RemoteViewSession
        {
            public string Sip;
            public TcpClient Client;
            public Thread Thread;
            public volatile bool Stop;
            public bool Connected;
            public Dictionary<uint, byte[]> Fragments = new Dictionary<uint, byte[]>();
            public Dictionary<uint, byte[]> FragSeen = new Dictionary<uint, byte[]>();
            public Dictionary<uint, int> FragReceived = new Dictionary<uint, int>();
            public int FrameCount;
        }
        readonly Dictionary<string, RemoteViewSession> remoteViews = new Dictionary<string, RemoteViewSession>();
        readonly object remoteLock = new object();

        class RemoteControlState
        {
            public int Port;
            public UdpClient Sock;
            public uint InputCount;
            public DateTime ReadyAt;
        }
        readonly Dictionary<string, RemoteControlState> remoteControls = new Dictionary<string, RemoteControlState>();

        void Log(string msg)
        {
            if (OnLog != null) { try { OnLog(msg); } catch { } }
        }

        void Trace(string tag, string sip, int sport, byte[] d, int n)
        {
            bool dmoc = n >= 4 && R32(d, 0) == M_DMOC;
            if (!TraceRx && !dmoc) return;
            StringBuilder sb = new StringBuilder();
            int m = Math.Min(n, dmoc ? 160 : 24);
            for (int i = 0; i < m; i++) sb.Append(d[i].ToString("X2"));
            string magic = n >= 4 ? Encoding.ASCII.GetString(d, 0, 4) : "?";
            Log("[收/" + tag + "] " + sip + ":" + sport + " " + MagicName(n >= 4 ? R32(d, 0) : 0) +
                " len=" + n + " " + magic + " " + sb);
        }

        static string MagicName(uint mag)
        {
            switch (mag)
            {
                case M_OONC: return "OONC";
                case M_NANC: return "NANC";
                case M_CANC: return "CANC";
                case M_WACA: return "WACA";
                case M_KACA: return "KACA";
                case M_LOGI: return "LOGI";
                case M_LOGO: return "LOGO";
                case M_MESS: return "MESS";
                case M_DMOC: return "DMOC";
                case M_TRMC: return "TRMC";
                case M_TRNT: return "TRNT";
                case M_DENT: return "DENT";
                case M_LANT: return "LANT";
                case M_LPNT: return "LPNT";
                case M_ANNO: return "ANNO";
                case M_SRNT: return "SRNT";
                case M_TQNC: return "TQNC";
                case M_TFNC: return "TFNC";
                case M_PANC: return "PANC";
                case M_NCTC: return "NCTC";
                case M_TRXT: return "TRXT";
                case M_JRTC: return "JRTC";
                case M_SINC: return "SINC";
                default: return mag.ToString("X8");
            }
        }

        static byte[] LE(uint v) { return BitConverter.GetBytes(v); }
        static byte[] LE(int v) { return BitConverter.GetBytes(v); }
        static byte[] LE(ushort v) { return BitConverter.GetBytes(v); }
        static byte[] IpBytes(string s) { return IPAddress.Parse(s).GetAddressBytes(); }
        static byte[] Concat(params byte[][] arr)
        {
            int n = 0; foreach (var a in arr) n += a.Length;
            byte[] r = new byte[n]; int o = 0;
            foreach (var a in arr) { Array.Copy(a, 0, r, o, a.Length); o += a.Length; }
            return r;
        }
        static uint R32(byte[] d, int o) { return BitConverter.ToUInt32(d, o); }
        static ushort R16(byte[] d, int o) { return BitConverter.ToUInt16(d, o); }
        static void W32(byte[] b, int o, uint v) { byte[] t = LE(v); Array.Copy(t, 0, b, o, 4); }

        public TeacherSimCore()
        {
            LocalIp = GetLocalIp();
            ChannelId = 1;
            SMCAST = SESSION_MCAST_PREFIX + "." + (ChannelId + 1) + ".1";
            SPORT = SESSION_BASE_PORT + ChannelId * SESSION_PORT_STRIDE;
            var rnd = new Random(unchecked(Environment.TickCount * 397 ^ LocalIp.GetHashCode()));

            teacherNodeId = BitConverter.ToUInt32(IPAddress.Parse(LocalIp).GetAddressBytes(), 0);
            selfNodeId = teacherNodeId;
            selfLocalIp = LocalIp;
            logSink = Log;
        }

        public void SetLocalIp(string ip)
        {
            IPAddress a;
            if (!IPAddress.TryParse(ip, out a)) return;
            LocalIp = a.ToString();
            selfLocalIp = LocalIp;
            SMCAST = SESSION_MCAST_PREFIX + "." + (ChannelId + 1) + ".1";
            SPORT = SESSION_BASE_PORT + ChannelId * SESSION_PORT_STRIDE;
        }

        public void SetChannel(int channel)
        {

            if (channel < 1) channel = 1;
            if (channel > 253) channel = 253;
            if (channel == ChannelId) return;
            bool wasRunning = Running;
            if (wasRunning)
            {
                CleanupOldChannel();
                Stop();
            }
            ChannelId = channel;
            SMCAST = SESSION_MCAST_PREFIX + "." + (ChannelId + 1) + ".1";
            SPORT = SESSION_BASE_PORT + ChannelId * SESSION_PORT_STRIDE;
            ClearState();
            if (wasRunning) Start();
        }

        void CleanupOldChannel()
        {
            List<string> oldIps;
            lock (studentsLock) oldIps = new List<string>(Students.Keys);
            foreach (var sip in oldIps)
            {
                try { sock.SendTo(BuildLpntNext(false), new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
            }

            foreach (var sip in oldIps) SendUnlock(sip);
            if (oldIps.Count > 0) Log("[频道] 已向旧频道 " + oldIps.Count + " 台学生发送停止截图/解锁");
        }

        byte[] BuildRemoteViewPayload(string sip)
        {
            byte[] params_ = new byte[604];
            WriteU32(params_, 0, 0);
            WriteIp(params_, 4, LocalIp);
            WriteU16(params_, 8, (ushort)SPORT);
            WriteIp(params_, 10, LocalIp);
            WriteU16(params_, 14, (ushort)SPORT);
            WriteU32(params_, 36, 1);
            WriteU32(params_, 40, 1);
            WriteU32(params_, 44, 20480);
            WriteU32(params_, 48, 1);
            WriteU32(params_, 52, 1440);
            WriteU32(params_, 56, 25);
            WriteU32(params_, 60, 75);
            WriteU32(params_, 64, 1);
            WriteIp(params_, 68, sip);
            WriteU32(params_, 72, 5);
            WriteU32(params_, 76, 12);
            WriteU32(params_, 80, 16);
            byte[] payload = Concat(LE(617), LE(8), LE(0x80000000), params_, new byte[] { 0 });
            return payload;
        }

        byte[] BuildRemoteViewStopPayload()
        {
            return Concat(LE(13), LE(0), LE(0), new byte[] { 0 });
        }

        void SendRemoteViewFeature(string sip, bool enabled)
        {
            byte[] payload = enabled ? BuildRemoteViewPayload(sip) : BuildRemoteViewStopPayload();
            SendMessToStudent(sip, payload);
            Log("[远程查看] " + (enabled ? "开始" : "停止") + " -> " + sip);
        }

        public void StartRemoteView(string sip)
        {
            RemoteViewSession old;
            lock (remoteLock) { remoteViews.TryGetValue(sip, out old); }
            if (old != null && !old.Stop)
            {
                Log("[远程查看] " + sip + " 已在查看中");
                return;
            }
            var session = new RemoteViewSession { Sip = sip };
            lock (remoteLock) remoteViews[sip] = session;
            try { SendRemoteViewFeature(sip, true); }
            catch (Exception e) { Log("[远程查看] 发送失败：" + e.Message); }
            session.Thread = new Thread(() => RemoteViewLoop(session));
            session.Thread.IsBackground = true;
            session.Thread.Start();
        }

        public void StopRemoteView(string sip)
        {
            RemoteViewSession session;
            lock (remoteLock) { remoteViews.TryGetValue(sip, out session); }
            if (session == null) return;
            session.Stop = true;
            try { SendRemoteViewFeature(sip, false); } catch { }
            try { if (session.Client != null) session.Client.Close(); } catch { }
            lock (remoteLock) remoteViews.Remove(sip);
            if (OnRemoteViewState != null) { try { OnRemoteViewState(sip, false); } catch { } }
            Log("[远程查看] 已停止 -> " + sip);
        }
    }
}
