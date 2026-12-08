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
        byte[] BuildAnnoFull()
        {
            return Concat(LE(M_ANNO), LE(teacherNodeId), LE(1), new byte[8], IpBytes(LocalIp),
                LE(0x0D5AD030), new byte[4], LE(0x0D5AD030), LE(1), new byte[32]);
        }

        byte[] BuildOonc()
        {
            byte[] pkt = Concat(LE(M_OONC), LE(0x10000), LE(16), TGUID.ToByteArray(),
                IpBytes(LocalIp), LE(1), LE(1), LE(ooncSeq));
            ooncSeq++;
            return pkt;
        }

        uint ChannelMask()
        {
            int ch = ChannelId;
            if (ch < 1) ch = 1;
            if (ch > 32) ch = 32;
            return 1u << (ch - 1);
        }

        string TeacherName
        {
            get
            {
                string n = Environment.MachineName;
                return string.IsNullOrEmpty(n) ? "Teacher" : n;
            }
        }

        byte[] BuildTqnc()
        {
            return Concat(LE(M_TQNC), LE(0x10000), LE(4), TGUID.ToByteArray(), LE((uint)ChannelId));
        }

        byte[] BuildLogout()
        {
            return Concat(LE(M_LOGO), LE(1));
        }

        static byte[] BuildFnxt(string tip, List<byte[]> macs)
        {
            if (string.IsNullOrEmpty(tip) || macs == null) return null;
            int bodyLen = 8 + macs.Count * 6 + 6;
            byte[] body = new byte[bodyLen];
            Array.Copy(IpBytes(tip), 0, body, 0, 4);
            W32(body, 4, (uint)macs.Count);
            int off = 8;
            for (int i = 0; i < macs.Count; i++) { Array.Copy(macs[i], 0, body, off, 6); off += 6; }

            W32(body, bodyLen - 6, 0x77);
            body[bodyLen - 2] = 0x23;
            return Concat(LE(M_FNXT), LE(0x10000), LE((uint)bodyLen), TGUID.ToByteArray(), body);
        }

        byte[] BuildTfnc(byte[] req)
        {
            return Concat(LE(M_TFNC), LE(0x10000), LE(4), TGUID.ToByteArray(), LE(teacherNodeId));
        }

        byte[] BuildTfncProbe()
        {
            return BuildTfnc(null);
        }

        byte[] BuildNctc()
        {
            int nodeCount;
            lock (studentsLock) nodeCount = Students.Count;
            return Concat(LE(M_NCTC), LE(0x10000), LE(8), TGUID.ToByteArray(), LE((uint)ChannelId), LE((uint)nodeCount));
        }

        byte[] BuildTrxt()
        {
            return Concat(LE(M_TRXT), LE(0x10000), LE(4), TGUID.ToByteArray(), LE((uint)ChannelId));
        }

        byte[] BuildNanc()
        {
            return BuildNancPacket(ChannelId, LocalIp, TeacherName);
        }

        byte[] BuildSinc()
        {
            return BuildNancPacket(M_SINC, ChannelId, LocalIp, TeacherName);
        }

        static byte[] BuildNancPacket(int channel, string ip, string name)
        {
            return BuildNancPacket(M_NANC, channel, ip, name);
        }

        static byte[] BuildNancPacket(uint magic, int channel, string ip, string name)
        {
            byte[] nw = Encoding.Unicode.GetBytes(name + "\0");
            int nameChars = nw.Length / 2 - 1;
            int declared = 0xB + nameChars * 2;
            byte[] body = new byte[declared];
            W32(body, 0, (uint)(channel & 0xFF) | ((uint)nameChars << 17));
            Array.Copy(IpBytes(ip), 0, body, 4, 4);
            Array.Copy(nw, 0, body, 8, Math.Min(nw.Length, declared - 8));
            return Concat(LE(magic), LE(0x10000), LE(declared), TGUID.ToByteArray(), body);
        }

        byte[] BuildCanc()
        {
            byte[] nw = Encoding.Unicode.GetBytes(TeacherName + "\0");
            int nameChars = nw.Length / 2 - 1;
            byte[] body = new byte[84];
            W32(body, 0x00, (uint)(ChannelId & 0xFF) | ((uint)nameChars << 17));
            Array.Copy(IpBytes(LocalIp), 0, body, 0x04, 4);
            W32(body, 0x08, ChannelMask());
            W32(body, 0x0C, 1);
            Array.Copy(nw, 0, body, 0x10, Math.Min(nw.Length, 84 - 0x10));
            return Concat(LE(M_CANC), LE(0x10000), LE(84), TGUID.ToByteArray(), body);
        }

        byte[] BuildWaca(string sip)
        {
            return Concat(LE(M_WACA), LE(0x10000), LE(8), TGUID.ToByteArray(), IpBytes(LocalIp), LE((uint)ChannelId));
        }

        byte[] BuildLpnt(uint version, bool enabled, int w = 640, int h = 480, int refresh = 5)
        {
            byte[] policy = Concat(LE(version), LE(enabled ? 1 : 0), LE(w), LE(h), LE(refresh));
            return Concat(LE(M_LPNT), LE(0x10000), LE(policy.Length), GUID_LPNT, policy);
        }

        byte[] BuildLpntNext(bool enabled, int w = 640, int h = 480, int refresh = 5)
        {
            lpntVersion++;
            return BuildLpnt(lpntVersion, enabled, w, h, refresh);
        }

        byte[] BuildDmoc()
        {
            byte[] dd = Concat(
                new byte[] { 0x20, 0x4E, 0x00, 0x00 }, IpBytes(LocalIp),
                new byte[] { 0x35, 0x00, 0x00, 0x00, 0x35, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x80 },
                new byte[] { 0xE1, 0x02, 0x02, 0x33, 0x1E, 0x16, 0xE1, 0x02, 0x02, 0x34, 0x21, 0x16, 0x00, 0x00, 0xA0, 0x46,
                             0x00, 0x00, 0x20, 0x41, 0x9A, 0x99, 0x99, 0x3F, 0xA0, 0x05, 0x20, 0x00 },
                new byte[] { 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3D, 0x00 });
            return Concat(LE(M_DMOC), LE(0x10000), LE(dd.Length), GUID_DMOC, dd);
        }

        byte[] BuildSrnt(uint frameSeq, bool complete, List<ushort> missing)
        {
            byte[] payload;
            if (missing == null)
                payload = Concat(LE(frameSeq), LE(0), LE(0xFFFFFFFF));
            else
            {
                payload = Concat(LE(frameSeq), LE(complete ? 1 : 0), LE(missing.Count));
                foreach (ushort m in missing) payload = Concat(payload, LE(m));
            }
            payload = Concat(payload, new byte[] { 0, 0 });
            return Concat(LE(M_SRNT), LE(0x10000), LE(payload.Length), GUID_LPNT, payload);
        }

        byte[] BuildMess(string sip, byte[] payload)
        {

            return Concat(LE(M_MESS), LE(LinkIdFor(sip)), LE(1), IpBytes(sip), payload);
        }

        void SendMessToStudent(string sip, byte[] payload)
        {
            byte[] mess = BuildMess(sip, payload);
            try { sock2.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
            try { sock.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
            try { sock.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
            try { sock.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), DISC_PORT)); } catch { }

            try { sock2.SendTo(mess, new IPEndPoint(IPAddress.Parse(SMCAST), SPORT)); } catch { }
            SendSpoof(mess, sip);
        }

        byte[] BuildSessionReply(string sip, uint msgType)
        {
            byte[] payload;
            if (msgType == 0x1000)
                payload = Concat(LE(0x0D), LE(0x1000), LE(0), new byte[] { 0 });
            else
                payload = Concat(LE(0x1B), LE(0x8000), LE(0), LE(1), LE((ushort)4806), new byte[4], LE(0x270034B0), new byte[] { 0 });
            return Concat(LE(M_MESS), LE(LinkIdFor(sip)), LE(1), IpBytes(sip), payload);
        }

        byte[] BuildComdPacket(byte[] data, uint typeFlag = 0x800u)
        {

            if (protocolMode == ProtocolMode.V6) return BuildComdPacketV6(data, typeFlag);

            int cmdLen = data.Length < 902 ? 902 : data.Length;
            byte[] cmd = new byte[cmdLen];
            Buffer.BlockCopy(data, 0, cmd, 0, data.Length);
            uint total = (uint)(0x34 + cmdLen);
            byte[] pkt = Concat(
                LE(M_DMOC), LE(0x10000), LE(total - 28),
                Guid.NewGuid().ToByteArray(),
                LE(20000u), LE(teacherNodeId), LE(total - 41), LE(total - 41),
                LE(typeFlag), LE(0u), cmd);

            lastCmdData = data;
            return pkt;
        }

        byte[] BuildComdPacketV6(byte[] data, uint typeFlag)
        {
            int cmdLen = data.Length < 902 ? 902 : data.Length;
            byte[] cmd = new byte[cmdLen];
            Buffer.BlockCopy(data, 0, cmd, 0, data.Length);
            int total = 0x28 + cmdLen + 1;
            byte[] pkt = Concat(
                LE(M_DMOC), LE(0x10000), LE((uint)(total - 0x1c)),
                Guid.NewGuid().ToByteArray(),
                LE(20000u), LE(teacherNodeId), LE((uint)cmdLen),
                cmd, new byte[1]);
            lastCmdData = data;
            return pkt;
        }

        byte[] BuildComdPacketLegacy(uint cmdCode, byte[] payload, byte[] guid)
        {
            lastCmdData = null;
            byte[] inner = Concat(LE(cmdCode), LE(cmdSeq), LE(payload.Length), LE(0), payload);
            cmdSeq++;
            return Concat(LE(M_DMOC), LE(0x10000), LE(inner.Length), guid, inner);
        }

        byte[] BuildBlackscreenMessPayload(bool lockInput, int timeout, string text, uint textColor = 0x0000FFFF)
        {
            bool hasText = !string.IsNullOrEmpty(text);
            byte[] textUtf16 = hasText ? Encoding.Unicode.GetBytes(text + "\0") : new byte[0];
            int totalLen = 39 + textUtf16.Length;
            byte[] payload = Concat(
                LE(totalLen), LE(0x20), LE(0x80000000), LE(lockInput ? 1 : 0),
                LE(1), LE(timeout), LE(hasText ? 1 : 0), LE(textColor), LE(0));
            if (hasText) payload = Concat(payload, textUtf16);
            else payload = Concat(payload, new byte[] { 0xA0, 0x05, 0x20 });
            return payload;
        }

        public List<StudentInfo> SnapshotStudents()
        {
            lock (studentsLock)
            {
                var list = new List<StudentInfo>(Students.Values);

                foreach (string ip in seenPeers)
                    if (!Students.ContainsKey(ip))
                        list.Add(new StudentInfo { Ip = ip, LoggedIn = false });
                return list;
            }
        }

        public int StudentCount()
        {
            lock (studentsLock) return Students.Count;
        }

        public bool EnsureStudent(string sip)
        {
            lock (studentsLock)
                if (Students.ContainsKey(sip)) return true;

            if (RealTeacherIp.Length > 0 && RealTeacherIp != LocalIp)
            {
                Log("[反打] " + sip + " 未登录本机，按真实教师身份下发（不断开教师）");
                return true;
            }
            Log("[命令] 学生 " + sip + " 未登录");
            return false;
        }

        public void SendBlackscreen(string sip, bool lockInput, int timeout, string text)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                byte[] payload = BuildBlackscreenMessPayload(lockInput, timeout, text);
                SendMessToStudent(sip, payload);

                if (lockInput) SendComdBlackscreenLock(sip, timeout);

                CancelBsTimer(sip);
                if (timeout > 0)
                {
                    var timer = new System.Threading.Timer(_ => AutoUnlock(sip), null, timeout * 1000, Timeout.Infinite);
                    lock (bsTimers) bsTimers[sip] = timer;
                    Log("[命令] 黑屏安静 -> " + sip + " lock=" + (lockInput ? 1 : 0) + " " + timeout + "秒后自动解锁");
                }
                else
                {
                    Log("[命令] 永久黑屏 -> " + sip + "（需手动解锁）");
                }
            }
            catch (Exception e) { Log("[命令] 黑屏发送失败：" + e.Message); }
        }

        void SendComdBlackscreenLock(string sip, int timeout)
        {
            byte[] payload = Concat(
                LE(0x200), LE(0), LE(6), LE(1), LE(1), LE(timeout), LE(0), new byte[8]);
            byte[] pkt = BuildComdPacketLegacy(0x80000010, payload, GUID_CMD);
            SendComdPacket(pkt, sip);
        }

        public void SendUnlock(string sip)
        {
            if (!EnsureStudent(sip)) return;
            CancelBsTimer(sip);
            try
            {
                byte[] payload = Concat(LE(0x0D), LE(0x20), LE(0x90000000), new byte[] { 0x01 });
                SendMessToStudent(sip, payload);
                Log("[命令] 解锁 -> " + sip);
            }
            catch (Exception e) { Log("[命令] 解锁发送失败：" + e.Message); }
        }

        void AutoUnlock(string sip)
        {
            lock (bsTimers) bsTimers.Remove(sip);
            lock (studentsLock)
                if (!Students.ContainsKey(sip)) { Log("[自动] " + sip + " 已下线，跳过自动解锁"); return; }
            Log("[自动] " + sip + " 黑屏超时，正在解锁...");
            try
            {
                byte[] payload = Concat(LE(0x0D), LE(0x20), LE(0x90000000), new byte[] { 0x01 });
                SendMessToStudent(sip, payload);
            }
            catch { }
        }

        void CancelBsTimer(string sip)
        {
            lock (bsTimers)
            {
                System.Threading.Timer t;
                if (bsTimers.TryGetValue(sip, out t)) { try { t.Dispose(); } catch { } bsTimers.Remove(sip); }
            }
        }

        public void SendShutdown(string sip, bool reboot, int delay, bool force, string text)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                uint cmd = (reboot ? 0x13u : 0x14u) | (force ? 0x10000000u : 0u);

                byte[] data = Concat(LE(cmd), LE((uint)delay), LE(0u), LE(0u));
                if (!string.IsNullOrEmpty(text))
                    data = Concat(data, Encoding.Unicode.GetBytes(text + "\0"));
                SendComdPacket(BuildComdPacket(data), sip);
                Log("[命令] " + (reboot ? "重启" : "关机") + " -> " + sip + " force=" + (force ? 1 : 0) + " delay=" + delay);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        public void SendCloseAllPrograms(string sip)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                SendComdPacket(BuildComdPacket(LE(0x02u)), sip);
                Log("[命令] 关闭所有程序 -> " + sip);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        public void SendExitStudent(string sip)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                SendComdPacket(BuildComdPacket(LE(0x15u)), sip);
                Log("[命令] 退出学生端 -> " + sip);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }
    }
}
