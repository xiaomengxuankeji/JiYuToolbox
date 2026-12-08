using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;

namespace JiYuToolbox
{
    internal static class Bundle
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateDirectoryW(string lpPathName, IntPtr lpSecurityAttributes);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite, out uint lpNumberOfBytesWritten, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const uint GENERIC_WRITE = 0x40000000;
        private const uint CREATE_ALWAYS = 2;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x80;

        private static readonly byte[] KEY = new byte[] { 0xA5, 0x3C, 0x7F, 0x91, 0x4D, 0x0E, 0x62, 0xB8 };
        private const string BuiltinDirName = "内置工具";

        public static bool HasBundle()
        {
            foreach (string n in typeof(Bundle).Assembly.GetManifestResourceNames())
                if (n == "bundle.bin" || n.EndsWith("bundle.bin")) return true;
            return false;
        }

        private class XorStream : Stream
        {
            private readonly Stream inner;
            private readonly byte[] key;
            private long pos;

            public XorStream(Stream s, byte[] k)
            {
                inner = s;
                key = k;
                pos = 0;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int n = inner.Read(buffer, offset, count);
                for (int i = 0; i < n; i++)
                    buffer[offset + i] ^= key[(int)((pos + i) % key.Length)];
                pos += n;
                return n;
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                long np;
                if (origin == SeekOrigin.Begin) np = offset;
                else if (origin == SeekOrigin.Current) np = pos + offset;
                else np = inner.Length + offset;
                inner.Seek(np, SeekOrigin.Begin);
                pos = np;
                return pos;
            }

            public override long Position
            {
                get { return pos; }
                set { Seek(value, SeekOrigin.Begin); }
            }
            public override long Length { get { return inner.Length; } }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return true; } }
            public override bool CanWrite { get { return false; } }
            public override void Flush() { }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }

        private static string GetDirOf(string path)
        {
            int idx = path.LastIndexOf('\\');
            if (idx < 0) idx = path.LastIndexOf('/');
            if (idx < 0) return "";
            return path.Substring(0, idx);
        }

        private static void EnsureDirLong(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            string[] parts = dir.Split(Path.DirectorySeparatorChar);
            string cur = "";
            foreach (string p in parts)
            {
                if (p.Length == 0) continue;
                if (cur.Length == 0)
                {
                    cur = p;
                    continue;
                }
                cur += Path.DirectorySeparatorChar + p;
                CreateDirectoryW("\\\\?\\" + cur, IntPtr.Zero);
            }
        }

        private static void WriteAllBytesLong(string path, byte[] data)
        {
            EnsureDirLong(GetDirOf(path));
            IntPtr h = CreateFileW("\\\\?\\" + path, GENERIC_WRITE, 0, IntPtr.Zero, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
            if (h == IntPtr.Zero || h.ToInt64() == -1)
                throw new IOException("创建文件失败: " + path + " (错误码 " + Marshal.GetLastWin32Error() + ")");
            try
            {
                uint written;
                if (!WriteFile(h, data, (uint)data.Length, out written, IntPtr.Zero))
                    throw new IOException("写入文件失败: " + path + " (错误码 " + Marshal.GetLastWin32Error() + ")");
            }
            finally
            {
                CloseHandle(h);
            }
        }

        private static XorStream OpenStream()
        {
            Assembly asm = typeof(Bundle).Assembly;
            string resName = null;
            foreach (string n in asm.GetManifestResourceNames())
                if (n == "bundle.bin" || n.EndsWith("bundle.bin")) { resName = n; break; }
            if (resName == null) return null;
            try
            {
                Stream raw = asm.GetManifestResourceStream(resName);
                if (raw == null) return null;
                XorStream xs = new XorStream(raw, KEY);
                byte[] magic = new byte[8];
                if (xs.Read(magic, 0, 8) != 8 ||
                    magic[0] != (byte)'J' || magic[1] != (byte)'Y' || magic[2] != (byte)'T' || magic[3] != (byte)'B')
                {
                    raw.Dispose();
                    return null;
                }
                return xs;
            }
            catch { return null; }
        }

        public static List<string> ListEntries()
        {
            List<string> entries = new List<string>();
            XorStream xs = OpenStream();
            if (xs == null) return entries;
            try
            {
                using (BinaryReader r = new BinaryReader(xs))
                {
                    int fileCount = r.ReadInt32();
                    for (int i = 0; i < fileCount; i++)
                    {
                        int nlen = r.ReadInt32();
                        string name = Encoding.UTF8.GetString(r.ReadBytes(nlen));
                        r.ReadByte();
                        r.ReadInt64();
                        long packLen = r.ReadInt64();
                        entries.Add(name);
                        r.BaseStream.Seek(packLen, SeekOrigin.Current);
                    }
                }
            }
            catch { }
            return entries;
        }

        public static int Extract(string targetDir, Action<string> log)
        {
            if (log != null) log("开始释放内置资源…");
            XorStream xs = OpenStream();
            if (xs == null) throw new Exception("当前程序未内置资源包（可能为非打包版本）");

            string baseDir = targetDir.TrimEnd('\\', '/') + "\\";
            EnsureDirLong(targetDir);

            int count = 0;
            using (BinaryReader r = new BinaryReader(xs))
            {
                int fileCount = r.ReadInt32();
                for (int i = 0; i < fileCount; i++)
                {
                    int nlen = r.ReadInt32();
                    string name = Encoding.UTF8.GetString(r.ReadBytes(nlen));
                    byte flag = r.ReadByte();
                    long rawLen = r.ReadInt64();
                    long packLen = r.ReadInt64();
                    byte[] payload = r.ReadBytes((int)packLen);
                    byte[] data = flag == 1 ? Decompress(payload) : payload;

                    string rel = name.Replace('/', '\\').TrimStart('\\');

                    if (rel.StartsWith(BuiltinDirName + "\\", StringComparison.OrdinalIgnoreCase))
                        rel = rel.Substring(BuiltinDirName.Length + 1);
                    WriteAllBytesLong(baseDir + rel, data);
                    count++;
                    if (log != null && (count % 20 == 0 || count == fileCount))
                        log("已释放 " + count + " / " + fileCount + " 个文件");
                }
            }
            if (log != null) log("全部释放完成，共 " + count + " 个文件");
            return count;
        }

        public static bool ExtractEntry(string rel, string targetDir, Action<string> log)
        {
            XorStream xs = OpenStream();
            if (xs == null) return false;
            string want = rel.Replace('\\', '/').TrimStart('/');
            if (want.StartsWith(BuiltinDirName + "/", StringComparison.OrdinalIgnoreCase))
                want = want.Substring(BuiltinDirName.Length + 1);
            try
            {
                using (BinaryReader r = new BinaryReader(xs))
                {
                    int fileCount = r.ReadInt32();
                    for (int i = 0; i < fileCount; i++)
                    {
                        int nlen = r.ReadInt32();
                        string name = Encoding.UTF8.GetString(r.ReadBytes(nlen));
                        byte flag = r.ReadByte();
                        r.ReadInt64();
                        long packLen = r.ReadInt64();
                        string norm = name.Replace('\\', '/');
                        if (norm.StartsWith(BuiltinDirName + "/", StringComparison.OrdinalIgnoreCase))
                            norm = norm.Substring(BuiltinDirName.Length + 1);
                        if (string.Equals(norm, want, StringComparison.OrdinalIgnoreCase))
                        {
                            byte[] payload = r.ReadBytes((int)packLen);
                            byte[] data = flag == 1 ? Decompress(payload) : payload;
                            string baseDir = targetDir.TrimEnd('\\', '/') + "\\";
                            string relWin = want.Replace('/', '\\').TrimStart('\\');
                            WriteAllBytesLong(baseDir + relWin, data);
                            if (log != null) log("已释放 " + relWin);
                            return true;
                        }
                        r.BaseStream.Seek(packLen, SeekOrigin.Current);
                    }
                }
            }
            catch { }
            return false;
        }

        private static byte[] Decompress(byte[] src)
        {
            using (MemoryStream ms = new MemoryStream(src))
            using (DeflateStream ds = new DeflateStream(ms, CompressionMode.Decompress))
            using (MemoryStream outMs = new MemoryStream())
            {
                ds.CopyTo(outMs);
                return outMs.ToArray();
            }
        }
    }
}
