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
        public void SendOpenUrl(string sip, string url)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                byte[] data = Concat(LE(0x18u), LE(0u), Encoding.Unicode.GetBytes(url + "\0"));
                SendComdPacket(BuildComdPacket(data, 0x200u), sip);
                Log("[命令] 打开网页/文件 -> " + sip + "：" + url);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        public void SendRunProgram(string sip, string path, string args, int show, int fallback = 1)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                byte[] pathB = Encoding.Unicode.GetBytes(path);
                if (pathB.Length > 508) Array.Resize(ref pathB, 508);
                byte[] path512 = new byte[512]; Array.Copy(pathB, path512, pathB.Length);
                byte[] argsB = Encoding.Unicode.GetBytes(args);
                if (argsB.Length > 318) Array.Resize(ref argsB, 318);
                byte[] args320 = new byte[320]; Array.Copy(argsB, args320, argsB.Length);
                byte[] data = Concat(LE(0x0Fu), path512, args320, LE(show));
                SendComdPacket(BuildComdPacket(data), sip);
                Log("[命令] 远程运行 -> " + sip + "：" + path + " " + args);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        void StartPreviewFor(string sip, int w, int h, int refresh)
        {
            lock (previewRequested) previewRequested.Add(sip);
            try
            {
                var ep = new IPEndPoint(IPAddress.Parse(sip), PORT);
                byte[] pStop = BuildLpntNext(false);
                byte[] pStart = BuildLpntNext(true, w, h, refresh);
                byte[] pDmoc = BuildDmoc();
                try { sock.SendTo(pStop, ep); } catch { }
                Thread.Sleep(30);
                try { sock.SendTo(pStart, ep); } catch { }
                Thread.Sleep(30);

                try { sock.SendTo(pDmoc, ep); } catch { }

                if (silentMode)
                    Log("[静默] 屏幕监视/远程查看需要占用教师会话；如无画面请临时关闭静默模式");
            }
            catch { }
        }

        public void RequestPreview(string sip)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                StartPreviewFor(sip, 640, 480, 5);
                Log("[预览] 请求缩略图 -> " + sip);
            }
            catch (Exception e) { Log("[预览] 请求失败：" + e.Message); }
        }

        readonly HashSet<string> livePreview = new HashSet<string>();
        readonly object liveLock = new object();

        public void StartLivePreview(string sip, int w = 640, int h = 480, int refresh = 5)
        {
            lock (liveLock) livePreview.Add(sip);
            StartPreviewFor(sip, w, h, refresh);
            Log("[远程查看] " + sip + " 启用缩略图通道回退");
        }

        public void StopLivePreview(string sip)
        {
            bool had;
            lock (liveLock) had = livePreview.Remove(sip);
            if (!had) return;

            lock (previewRequested) previewRequested.Remove(sip);
            try { sock.SendTo(BuildLpntNext(false), new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
            Log("[远程查看] " + sip + " 已关闭缩略图通道回退");
        }

        public void StartMonitoring(int w = 320, int h = 240, int refresh = 3)
        {
            List<string> ips;
            lock (studentsLock) ips = new List<string>(Students.Keys);
            lock (monitorLock) Monitoring = true;
            foreach (var sip in ips) StartPreviewFor(sip, w, h, refresh);
            Log("[监视] 已启动，监视 " + ips.Count + " 台学生（" + w + "x" + h + "，" + refresh + " 秒/帧）");
        }

        public void StopMonitoring()
        {
            List<string> ips;
            lock (studentsLock) ips = new List<string>(Students.Keys);
            lock (monitorLock) Monitoring = false;
            lock (previewRequested) previewRequested.Clear();
            foreach (var sip in ips)
            {
                try { sock.SendTo(BuildLpntNext(false), new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
                SendUnlock(sip);
            }
            Log("[监视] 已停止");
        }

        public void StopPreview(string sip)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                lock (previewRequested) previewRequested.Remove(sip);
                sock.SendTo(BuildLpntNext(false), new IPEndPoint(IPAddress.Parse(sip), PORT));

                SendUnlock(sip);
                Log("[预览] 停止缩略图 -> " + sip);
            }
            catch (Exception e) { Log("[预览] 停止失败：" + e.Message); }
        }

        public void KillProcess(string sip, uint pid, int force)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                byte[] payload = Concat(LE(24), LE(0x100000), LE(0), LE(4), LE(0), LE(pid), LE(force));
                SendMessToStudent(sip, payload);
                Log("[命令] 结束进程 pid=" + pid + " -> " + sip + " force=" + force);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        public void CloseApp(string sip, uint hwnd, int force)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                byte[] payload = Concat(LE(24), LE(0x100000), LE(0), LE(3), LE(hwnd), LE(0), LE(force));
                SendMessToStudent(sip, payload);
                Log("[命令] 结束应用窗口 hwnd=0x" + hwnd.ToString("X8") + " -> " + sip);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        void BroadcastLoop()
        {
            bool first = true;
            while (runningFlag)
            {
                try
                {

                    if (silentMode)
                    {
                        if (first) { Log("[静默] 广播循环挂起（不发任何教师宣告）"); first = false; }
                        Thread.Sleep(1000);
                        continue;
                    }
                    var targets = BuildTargets(MCAST, PORT);
                    targets.AddRange(BuildTargets(TEACHER_GROUP, TEACHER_PORT));
                    List<IPEndPoint> activeTargets = SelectTargets(targets);

                    List<IPEndPoint> sessTargets = SelectTargets(BuildTargets(SMCAST, SPORT));

                    List<IPEndPoint> discTargets = SelectTargets(BuildTargets(MCAST, DISC_PORT));

                    List<IPEndPoint> anno2Targets = SelectTargets(BuildTargets(MCAST2, PORT));
                    anno2Targets.AddRange(SelectTargets(BuildTargets(MCAST2, DISC_PORT)));

                    if (hijackActive)
                    {
                        if (DateTime.Now >= hijackUntil)
                        {
                            hijackActive = false;
                            Log("[接管] 高频抢占结束，转回常规宣告");
                        }
                        else
                        {
                            byte[] ho = BuildOonc(), hn = BuildNanc(), hc = BuildCanc();
                            SendToTargets(sock, ho, discTargets, null);
                            SendToTargets(sock, hn, discTargets, null);
                            SendToTargets(sock, hc, discTargets, null);
                            SendToTargets(sock, ho, activeTargets, null);
                            SendToTargets(sock, hn, sessTargets, null);
                            SendToTargets(sock, ho, sessTargets, null);

                            if (UseAnno)
                            {
                                byte[] ha = BuildAnnoMin();
                                SendToTargets(sock, ha, activeTargets, null);
                                SendToTargets(sock, ha, discTargets, null);
                                SendToTargets(sock, ha, anno2Targets, null);
                            }
                            List<string> ips;
                            lock (studentsLock) ips = new List<string>(Students.Keys);
                            foreach (string s in ips)
                            {
                                try
                                {
                                    IPEndPoint ea = new IPEndPoint(IPAddress.Parse(s), PORT);
                                    IPEndPoint eb = new IPEndPoint(IPAddress.Parse(s), DISC_PORT);
                                    sock.SendTo(ho, ea); sock.SendTo(hn, ea); sock.SendTo(hc, ea);
                                    sock.SendTo(hn, eb); sock.SendTo(hc, eb);
                                }
                                catch { }
                            }

                            if (DateTime.Now < fnxtUntil && ((hijackTick++) & 7) == 0)
                            {
                                string ktip; int kdp, ksp, kch;
                                lock (realLock)
                                {
                                    ktip = realTeacherFound ? realTeacherIp : "";
                                    kdp = realDiscPort > 0 ? realDiscPort : DISC_PORT;
                                    ksp = realSessPort > 0 ? realSessPort : SPORT;
                                    kch = realChannel > 0 ? realChannel : ChannelId;
                                }
                                if (ktip.Length > 0) KickRound(ktip, kdp, ksp, kch, GetRaw(), false);
                            }
                            Thread.Sleep(80);
                            continue;
                        }
                    }

                    if (UseV6)
                    {
                        SendToTargets(sock, BuildOonc(), discTargets, "OONC(disc)");
                        SendToTargets(sock, BuildNanc(), discTargets, "NANC(disc)");
                        SendToTargets(sock, BuildCanc(), discTargets, "CANC(disc)");
                    }

                    if (broadcastMode == BroadcastMode.Stealth)
                    {
                        if (first) { Log("[广播] 隐身模式启动（低频保活）"); first = false; }
                        if (UseV6) SendToTargets(sock, BuildOonc(), activeTargets, "OONC");
                        if (UseAnno)
                        {
                            byte[] an = BuildAnnoMin(), af = BuildAnnoFull();
                            SendToTargets(sock, an, activeTargets, null);
                            SendToTargets(sock, an, discTargets, null);
                            SendToTargets(sock, an, anno2Targets, null);
                            SendToTargets(sock, af, anno2Targets, null);
                        }
                        if (SendExtended) SendToTargets(sock, BuildTqnc(), activeTargets, "TQNC");
                        if (UseV6) {
                            SendToTargets(sock, BuildNanc(), sessTargets, "NANC(session)");
                            SendToTargets(sock, BuildOonc(), sessTargets, "OONC(session)");
                        }
                        if (HighFreqProbe) {
                            SendToTargets(sock, BuildTfncProbe(), activeTargets, "TFNC");
                        }
                        Thread.Sleep(HighFreqProbe ? 8000 : (15000 + (int)(DateTime.Now.Ticks % 15000)));
                    }
                    else if (broadcastMode == BroadcastMode.LowTraffic)
                    {
                        if (first) { Log("[广播] 低流量模式启动"); first = false; }
                        if (UseV6) SendToTargets(sock, BuildOonc(), activeTargets, "OONC");
                        if (UseAnno)
                        {
                            byte[] an = BuildAnnoMin(), af = BuildAnnoFull();
                            SendToTargets(sock, an, activeTargets, null);
                            SendToTargets(sock, an, discTargets, null);
                            SendToTargets(sock, an, anno2Targets, null);
                            SendToTargets(sock, af, anno2Targets, null);
                        }
                        if (SendExtended) SendToTargets(sock, BuildTqnc(), activeTargets, "TQNC");
                        if (UseV6) {
                            SendToTargets(sock, BuildNanc(), sessTargets, "NANC(session)");
                            SendToTargets(sock, BuildOonc(), sessTargets, "OONC(session)");
                        }
                        Thread.Sleep(3000 + (int)(DateTime.Now.Ticks % 3000));
                        if (UseV6) {
                            SendToTargets(sock, BuildNanc(), activeTargets, "NANC");
                            SendToTargets(sock, BuildCanc(), activeTargets, "CANC");
                        }
                        if (SendTrxt) SendToTargets(sock, BuildTfncProbe(), activeTargets, "TFNC");
                        if (SendNctc) SendToTargets(sock, BuildNctc(), activeTargets, "NCTC");
                        Thread.Sleep(3000 + (int)(DateTime.Now.Ticks % 3000));
                    }
                    else
                    {
                        if (first)
                        {
                            string desc = UseAnno ? "ANNO/OONC/NANC/CANC" : "OONC/NANC/CANC";
                            if (SendExtended) desc += "/TQNC";
                            if (SendTrxt) desc += "/TFNC";
                            if (SendNctc) desc += "/NCTC";
                            Log("[广播] 教师宣告已发送（" + desc + "）");
                            first = false;
                        }
                        if (UseAnno)
                        {
                            byte[] an = BuildAnnoMin(), af = BuildAnnoFull();
                            SendToTargets(sock, an, targets, null);
                            SendToTargets(sock, an, discTargets, null);
                            SendToTargets(sock, an, anno2Targets, null);
                            SendToTargets(sock, af, anno2Targets, null);
                        }
                        if (UseV6) SendToTargets(sock, BuildOonc(), targets, "OONC");
                        if (SendExtended) SendToTargets(sock, BuildTqnc(), targets, "TQNC");
                        if (UseV6) {
                            SendToTargets(sock, BuildNanc(), sessTargets, "NANC(session)");
                            SendToTargets(sock, BuildOonc(), sessTargets, "OONC(session)");
                        }
                        Thread.Sleep(HighFreqProbe ? 200 : 500);
                        if (UseV6) {
                            SendToTargets(sock, BuildNanc(), targets, "NANC");
                            SendToTargets(sock, BuildCanc(), targets, "CANC");
                        }
                        if (SendTrxt) SendToTargets(sock, BuildTfncProbe(), targets, "TFNC");
                        if (SendNctc) SendToTargets(sock, BuildNctc(), targets, "NCTC");
                        Thread.Sleep(HighFreqProbe ? 200 : 500);
                    }
                }
                catch { }
            }
        }

        List<IPEndPoint> SelectTargets(List<IPEndPoint> allTargets)
        {
            if (broadcastMode == BroadcastMode.Stealth)
                return new List<IPEndPoint> { allTargets[0] };
            if (broadcastMode == BroadcastMode.LowTraffic)
            {
                broadcastCycle = (broadcastCycle + 1) % 2;
                return new List<IPEndPoint> { allTargets[broadcastCycle] };
            }
            return allTargets;
        }

        void SessionAnnoLoop()
        {
            var targets = BuildTargets(SMCAST, SPORT);
            targets.AddRange(BuildTargets(TEACHER_GROUP, TEACHER_PORT));
            bool first = true;
            while (runningFlag)
            {
                try
                {
                    if (silentMode) { Thread.Sleep(1000); continue; }
                    List<IPEndPoint> activeTargets = SelectTargets(targets);
                    byte[] pkt1 = Concat(LE(M_ANNO), LE(1));
                    SendToTargets(sock2, pkt1, activeTargets, "ANNO(type1)");
                    if (broadcastMode != BroadcastMode.Stealth)
                    {
                        Thread.Sleep(300);
                        byte[] pkt2 = BuildAnnoFull();
                        SendToTargets(sock2, pkt2, activeTargets, "ANNO(type2)");
                    }
                    if (first) { Log("[广播] 会话宣告已发送（ANNO）"); first = false; }
                }
                catch { break; }

                if (broadcastMode == BroadcastMode.Stealth)
                    Thread.Sleep(10000 + (int)(DateTime.Now.Ticks % 10000));
                else if (broadcastMode == BroadcastMode.LowTraffic)
                    Thread.Sleep(5000 + (int)(DateTime.Now.Ticks % 5000));
                else
                    Thread.Sleep(700);
            }
        }

        public void SetBroadcastMode(BroadcastMode mode)
        {
            broadcastMode = mode;
            Log("[伪装] 广播模式切换为：" + mode);
        }

        public BroadcastMode GetBroadcastMode() { return broadcastMode; }

        void SniffLoop()
        {
            byte[] buf = new byte[2048];
            while (runningFlag && sockSniff != null)
            {
                try
                {
                    EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    int n = sockSniff.ReceiveFrom(buf, ref ep);
                    if (n < 8) continue;
                    var from = (IPEndPoint)ep;
                    if (from.Address.ToString() == LocalIp) continue;
                    uint mag = R32(buf, 0);
                    byte[] d = new byte[n];
                    Array.Copy(buf, 0, d, 0, n);
                    Trace("4808", from.Address.ToString(), from.Port, d, n);
                    CaptureForReplay(d, from);
                    RegisterFromTraffic(from.Address.ToString(), mag);
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { break; }
                catch (Exception e) { if (runningFlag) Log("[4808] 异常：" + e.Message); }
            }
        }
    }
}
