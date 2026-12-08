using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace JiYuToolbox
{
    internal sealed class HttpFileShare : IDisposable
    {
        private TcpListener listener;
        private Thread acceptThread;
        private volatile bool running;
        private string filePath;
        private string fileName;
        private string token;

        public string Url { get; private set; }
        public bool Running { get { return running; } }

        public string Start(string path, int port)
        {
            Stop();
            filePath = path;
            fileName = Path.GetFileName(path);
            token = Guid.NewGuid().ToString("N").Substring(0, 8);
            string ip = TeacherSimCore.GetLocalIp();
            Url = "http://" + ip + ":" + port + "/" + token + "/" +
                  Uri.EscapeDataString(fileName);

            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            running = true;
            acceptThread = new Thread(AcceptLoop);
            acceptThread.IsBackground = true;
            acceptThread.Start();
            return Url;
        }

        private void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    TcpClient c = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(delegate(object o) { Serve((TcpClient)o); }, c);
                }
                catch
                {
                    if (!running) break;
                    Thread.Sleep(50);
                }
            }
        }

        private void Serve(TcpClient client)
        {
            try
            {
                using (client)
                using (NetworkStream ns = client.GetStream())
                {
                    ns.ReadTimeout = 8000;
                    ns.WriteTimeout = 30000;

                    byte[] buf = new byte[4096];
                    int total = 0;
                    while (total < buf.Length)
                    {
                        int n = ns.Read(buf, total, buf.Length - total);
                        if (n <= 0) break;
                        total += n;
                        if (Encoding.ASCII.GetString(buf, 0, total).IndexOf("\r\n\r\n") >= 0) break;
                    }
                    string req = Encoding.ASCII.GetString(buf, 0, total);
                    if (!req.StartsWith("GET "))
                    {
                        Reply(ns, "404 Not Found", "Not Found");
                        return;
                    }

                    long len = new FileInfo(filePath).Length;
                    string header =
                        "HTTP/1.1 200 OK\r\n" +
                        "Content-Type: application/octet-stream\r\n" +
                        "Content-Length: " + len + "\r\n" +
                        "Cache-Control: no-store\r\n" +
                        "Connection: close\r\n\r\n";
                    byte[] hb = Encoding.ASCII.GetBytes(header);
                    ns.Write(hb, 0, hb.Length);

                    using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        byte[] chunk = new byte[64 * 1024];
                        int n;
                        while ((n = fs.Read(chunk, 0, chunk.Length)) > 0)
                        {
                            ns.Write(chunk, 0, n);
                            if (!running) break;
                        }
                    }
                }
            }
            catch { }
        }

        private static void Reply(NetworkStream ns, string status, string body)
        {
            byte[] b = Encoding.UTF8.GetBytes(body);
            string h = "HTTP/1.1 " + status + "\r\nContent-Type: text/plain; charset=utf-8\r\n" +
                       "Content-Length: " + b.Length + "\r\nConnection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(h);
            ns.Write(hb, 0, hb.Length);
            ns.Write(b, 0, b.Length);
        }

        public void Stop()
        {
            running = false;
            try { if (listener != null) listener.Stop(); } catch { }
            listener = null;
        }

        public void Dispose() { Stop(); }
    }
}
