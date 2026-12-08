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
        void HandleLogin(string sip, uint peerId = 0)
        {
            bool already = false;
            lock (studentsLock)
            {
                already = Students.ContainsKey(sip);

                if (peerId != 0 && already) Students[sip].LinkId = peerId;
            }
            if (!already)
            {
                Log("[登录] 发现学生端 " + sip);
            }

            try
            {
                sock2.SendTo(BuildSessionReply(sip, 0x1000), new IPEndPoint(IPAddress.Parse(sip), SPORT));
                Thread.Sleep(50);
                sock2.SendTo(BuildSessionReply(sip, 0x8000), new IPEndPoint(IPAddress.Parse(sip), SPORT));
                Thread.Sleep(50);
            }
            catch { return; }
            if (already) return;

            if (UseV6)
            {
                try
                {
                    var ep = new IPEndPoint(IPAddress.Parse(sip), PORT);
                    lpntVersion++;
                    sock.SendTo(BuildLpnt(lpntVersion, true, 80, 60, 5), ep);
                    Thread.Sleep(30);
                    sock.SendTo(BuildDmoc(), ep);
                    Thread.Sleep(600);
                    sock.SendTo(BuildLpntNext(false), ep);
                }
                catch { }
            }
            else
            {

                try
                {
                    var ep = new IPEndPoint(IPAddress.Parse(sip), PORT);
                    sock.SendTo(BuildLpnt(2, false, 80, 60, 5), ep);
                    Thread.Sleep(30);
                    sock.SendTo(BuildLpnt(3, true, 80, 60, 5), ep);
                    Thread.Sleep(30);
                    sock.SendTo(BuildDmoc(), ep);
                }
                catch { }
            }

            if (SendExtended)
            {
                try
                {
                    if (UseV6)
                        sock.SendTo(BuildOonc(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                    if (protocolMode >= ProtocolMode.V2022)
                        sock.SendTo(BuildSinc(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                    Thread.Sleep(20);
                    sock.SendTo(BuildTqnc(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                    if (SendTrxt)
                    {
                        Thread.Sleep(10);
                        sock.SendTo(BuildTrxt(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                    }
                    if (SendNctc)
                    {
                        Thread.Sleep(10);
                        sock.SendTo(BuildNctc(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                    }
                    Thread.Sleep(20);
                    sock.SendTo(BuildWaca(sip), new IPEndPoint(IPAddress.Parse(sip), PORT));
                }
                catch { }
            }

            lock (studentsLock)
            {
                if (!Students.ContainsKey(sip))
                {
                    Students[sip] = new StudentInfo { Ip = sip, LoggedIn = true, LinkId = peerId != 0 ? peerId : 1 };
                    if (OnStudentChanged != null) OnStudentChanged(Students[sip]);
                }
            }

            SendUnlock(sip);
            Log("[登录] " + sip + " 登录成功  链路ID=0x" + LinkIdFor(sip).ToString("X8"));

            bool monitoring;
            lock (monitorLock) monitoring = Monitoring;
            if (monitoring) StartPreviewFor(sip, 320, 240, 3);
            Thread.Sleep(200);
            RequestInfo(sip);
            Thread.Sleep(50);

        }

        void HandleDent(byte[] d, string sip)
        {
            if (d.Length < 40) return;
            uint frameSeq = R32(d, 36);
            PreviewState st;
            byte[] pkt;
            if (previews.TryGetValue(sip, out st) && st.FrameSeq == frameSeq)
            {
                int partCount = (st.Total + 1023) / 1024;
                var missing = new List<ushort>();
                for (int i = 0; i < partCount; i++)
                    if (!st.Received.ContainsKey(i * 1024)) missing.Add((ushort)i);
                pkt = BuildSrnt(frameSeq, missing.Count == 0, missing);
                bool monitoring;
                lock (monitorLock) monitoring = Monitoring;
                if (!monitoring)
                    Log("[缩略图] DENT " + sip + " frame=" + frameSeq + (missing.Count == 0 ? " 完整" : " 请求重传 " + missing.Count + " 片"));
            }
            else if (completedFrames.ContainsKey(sip) && completedFrames[sip] == frameSeq)
                pkt = BuildSrnt(frameSeq, true, new List<ushort>());
            else
                pkt = BuildSrnt(frameSeq, false, null);
            try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
        }

        void HandleLant(byte[] d, string sip)
        {
            if (d.Length < 48) return;
            uint frameSeq = R32(d, 32);
            uint total = R32(d, 36);
            uint offset = R32(d, 40);
            uint fragLen = R32(d, 44);
            if (fragLen > d.Length - 48) fragLen = (uint)(d.Length - 48);
            byte[] frag = new byte[fragLen];
            Array.Copy(d, 48, frag, 0, fragLen);
            if (fragLen == 0 || total == 0 || offset >= total) return;

            PreviewState st;
            if (!previews.TryGetValue(sip, out st) || st.FrameSeq != frameSeq || st.Total != total)
            {
                st = new PreviewState { FrameSeq = frameSeq, Total = (int)total, Buf = new byte[total] };
                previews[sip] = st;
            }
            long end = Math.Min((long)offset + fragLen, total);
            int written = (int)(end - offset);
            if (written <= 0) return;
            Array.Copy(frag, 0, st.Buf, (int)offset, written);
            int prev = st.Received.ContainsKey((int)offset) ? st.Received[(int)offset] : 0;
            st.Received[(int)offset] = Math.Max(prev, written);
            st.Got += Math.Max(0, written - prev);

            if (st.Got >= total)
            {
                completedFrames[sip] = frameSeq;
                previews.Remove(sip);

                bool monitoring, live;
                lock (monitorLock) monitoring = Monitoring;
                lock (liveLock) live = livePreview.Contains(sip);
                if (monitoring || live)
                {
                    byte[] fixedBytes = FixJpegBytes(st.Buf);
                    if (fixedBytes != null && OnMonitorFrame != null) OnMonitorFrame(sip, fixedBytes);
                    return;
                }

                string shotDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "极域工具箱缩略图");
                try { Directory.CreateDirectory(shotDir); } catch { }
                string fn = "";
                int idx = 0;
                while (true)
                {
                    string cand = Path.Combine(shotDir, "preview_" + sip.Replace(".", "_") + "_" + idx + ".jpg");
                    if (!File.Exists(cand)) { fn = cand; break; }
                    idx++;
                }
                string fixedFn = null;
                try
                {
                    File.WriteAllBytes(fn, st.Buf);
                    Log("[缩略图] " + sip + " 已保存原图 " + Path.GetFileName(fn) + " (" + total + " 字节)");
                    fixedFn = FixJpeg(fn, st.Buf);
                    if (fixedFn != null)
                        Log("[缩略图] " + sip + " 已保存修复图 " + Path.GetFileName(fixedFn));
                }
                catch (Exception e) { Log("[缩略图] 保存失败：" + e.Message); }

                try
                {
                    sock.SendTo(BuildLpntNext(false), new IPEndPoint(IPAddress.Parse(sip), PORT));
                    Log("[缩略图] " + sip + " 已停止预览");
                }
                catch { }

                bool fire = false;
                lock (previewRequested) fire = previewRequested.Remove(sip);
                if (fire && fixedFn != null && OnPreviewSaved != null) OnPreviewSaved(sip, fixedFn);
            }
        }

        byte[] FixJpegBytes(byte[] raw)
        {
            try
            {
                using (var ms = new MemoryStream(raw))
                using (var bmp = new Bitmap(ms))
                using (var fixedBmp = FixYcbcrInvert(bmp))
                using (var outMs = new MemoryStream())
                {
                    fixedBmp.Save(outMs, ImageFormat.Jpeg);
                    return outMs.ToArray();
                }
            }
            catch { return null; }
        }
        string FixJpeg(string fn, byte[] raw)
        {
            try
            {
                byte[] fixedBytes = FixJpegBytes(raw);
                if (fixedBytes == null) return null;
                string fixedFn = fn.Replace(".jpg", "_fixed.jpg");
                File.WriteAllBytes(fixedFn, fixedBytes);
                return fixedFn;
            }
            catch { return null; }
        }

        Bitmap FixYcbcrInvert(Bitmap src)
        {
            int w = src.Width, h = src.Height;
            var dst = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            var srcData = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            var dstData = dst.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            int stride = srcData.Stride;
            byte[] buf = new byte[stride * h];
            System.Runtime.InteropServices.Marshal.Copy(srcData.Scan0, buf, 0, buf.Length);
            byte[] outBuf = new byte[dstData.Stride * h];

            for (int y = 0; y < h; y++)
            {
                int srcRow = (h - 1 - y) * stride;
                int dstRow = y * dstData.Stride;
                for (int x = 0; x < w; x++)
                {
                    int si = srcRow + x * 3;
                    int di = dstRow + x * 3;
                    double R = buf[si + 2], G = buf[si + 1], B = buf[si];
                    double Y = 0.299 * R + 0.587 * G + 0.114 * B;
                    double Cb = 128 - 0.168736 * R - 0.331264 * G + 0.5 * B;
                    double Cr = 128 + 0.5 * R - 0.418688 * G - 0.081312 * B;
                    Cb = 255 - Cb; Cr = 255 - Cr;
                    double r2 = Y + 1.402 * (Cr - 128);
                    double g2 = Y - 0.344136 * (Cb - 128) - 0.714136 * (Cr - 128);
                    double b2 = Y + 1.772 * (Cb - 128);
                    outBuf[di + 2] = Clamp(r2); outBuf[di + 1] = Clamp(g2); outBuf[di] = Clamp(b2);
                }
            }
            System.Runtime.InteropServices.Marshal.Copy(outBuf, 0, dstData.Scan0, outBuf.Length);
            src.UnlockBits(srcData);
            dst.UnlockBits(dstData);
            return dst;
        }

        static byte Clamp(double v) { if (v < 0) return 0; if (v > 255) return 255; return (byte)v; }

        void HandleMess(byte[] d, string sip)
        {
            if (d.Length < 12) return;
            uint senderId = R32(d, 4);

            if (senderId != 0)
            {
                lock (studentsLock)
                {
                    StudentInfo si;
                    if (Students.TryGetValue(sip, out si)) si.LinkId = senderId;
                }
            }
            uint rcptCount = R32(d, 8);
            int headerLen = 12 + (int)(rcptCount * 4);
            if (d.Length < headerLen) return;
            byte[] payload = new byte[d.Length - headerLen];
            Array.Copy(d, headerLen, payload, 0, payload.Length);
            if (payload.Length < 16) return;

            uint msgType = R32(payload, 4);
            uint category = R32(payload, 8);
            uint subtype = R32(payload, 12);

            if (msgType == 0x800)
            {
                string text = DecodeUtf16(payload, 16);
                Log("[聊天] " + sip + "：" + text);
            }
            else if (msgType == 0)
            {
                if (category == 0x800000)
                {
                    if (subtype == 5)
                    {
                        var info = ParseStudentInfo(payload, sip);
                        Log("[信息] " + sip + " 计算机名=" + info.ComputerName + " 用户=" + info.UserName +
                            " MAC=" + info.Mac + " OS=" + info.Os + " " + info.OsVer + " CPU=" + info.CpuVendor +
                            "/" + info.CpuModel + " 内存=" + info.Mem);

                        bool known;
                        lock (studentsLock) known = Students.ContainsKey(sip);
                        if (!known) HandleLogin(sip);
                    }
                    else if (subtype == 6 || subtype == 7)
                    {
                        uint chunkFlag = R32(payload, 16);
                        var entries = ParseIdNamePairs(payload, 20);
                        bool isWin = subtype == 6;
                        lock (studentsLock)
                        {
                            StudentInfo si;
                            if (Students.TryGetValue(sip, out si))
                            {
                                var list = isWin ? si.Windows : si.Processes;
                                if (chunkFlag == 1 || list.Count == 0) list.Clear();
                                foreach (var e in entries)
                                    if (!list.ContainsKey(e.Key)) list[e.Key] = e.Value;
                            }
                        }
                        string kind = isWin ? "窗口" : "进程";
                        Log("[信息] " + sip + " " + kind + "列表：本片 " + entries.Count + " 个");
                        NotifyStudentChanged(sip);
                    }
                }
                else
                {

                    if (subtype == 6 && payload.Length >= 24)
                    {
                        string s = DecodeUtf16(payload, 24);
                        if (!string.IsNullOrEmpty(s))
                        {
                            Log("[状态] " + sip + "：" + s);
                            lock (studentsLock)
                            {
                                StudentInfo si;
                                if (Students.TryGetValue(sip, out si)) { si.StatusText = s; }
                            }
                        }
                    }
                }
            }
        }

        void NotifyStudentChanged(string sip)
        {
            lock (studentsLock)
            {
                StudentInfo si;
                if (Students.TryGetValue(sip, out si) && OnStudentChanged != null) OnStudentChanged(si);
            }
        }

        static string DecodeUtf16(byte[] payload, int off)
        {
            int len = payload.Length - off;
            if (len <= 0) return "";
            if (len % 2 == 1) len--;
            if (len <= 0) return "";
            try { return Encoding.Unicode.GetString(payload, off, len).TrimEnd('\0'); }
            catch { return ""; }
        }

        static List<KeyValuePair<uint, string>> ParseIdNamePairs(byte[] buf, int start)
        {
            var list = new List<KeyValuePair<uint, string>>();
            int pos = start, end = buf.Length;
            while (pos + 6 <= end)
            {
                uint id = R32(buf, pos);
                int p = pos + 4;
                var chars = new List<byte>();
                while (p + 2 <= end && !(buf[p] == 0 && buf[p + 1] == 0))
                {
                    chars.Add(buf[p]); chars.Add(buf[p + 1]);
                    p += 2;
                }
                string name = "";
                try { name = Encoding.Unicode.GetString(chars.ToArray()).TrimEnd('\0'); } catch { }
                list.Add(new KeyValuePair<uint, string>(id, name));
                pos = p + 2;
            }
            return list;
        }

        StudentInfo ParseStudentInfo(byte[] payload, string sip)
        {
            var info = new StudentInfo { Ip = sip };
            try
            {
                info.ComputerName = Wstr(payload, 0x10, 32);
                info.StuId = R32(payload, 0x50);
                var macBytes = new byte[6];
                Array.Copy(payload, 0x54, macBytes, 0, 6);
                info.Mac = BitConverter.ToString(macBytes);
                info.UserName = Wstr(payload, 0x5A, 32);
                info.Os = Wstr(payload, 0x9A, 32);
                info.OsVer = Wstr(payload, 0xDA, 64);
                info.CpuVendor = Wstr(payload, 0x21A, 32);
                info.CpuModel = Wstr(payload, 0x25A, 64);
                info.Mem = Wstr(payload, 0x2DA, 16);
            }
            catch { }
            lock (studentsLock)
            {
                StudentInfo si;
                if (Students.TryGetValue(sip, out si))
                {
                    si.ComputerName = info.ComputerName; si.UserName = info.UserName; si.Mac = info.Mac;
                    si.Os = info.Os; si.OsVer = info.OsVer; si.CpuVendor = info.CpuVendor;
                    si.CpuModel = info.CpuModel; si.Mem = info.Mem; si.StuId = info.StuId;
                    info = si;
                }
            }
            if (OnStudentChanged != null) OnStudentChanged(info);
            return info;
        }

        static string Wstr(byte[] b, int off, int maxChars)
        {
            int max = maxChars * 2;
            if (off + max > b.Length) max = b.Length - off;
            if (max <= 0) return "";
            string s = "";
            try { s = Encoding.Unicode.GetString(b, off, max).TrimEnd('\0'); } catch { }
            return s;
        }
    }
}
