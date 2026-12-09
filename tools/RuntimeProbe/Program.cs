using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace JiYuToolbox
{
    internal static class RuntimeProbe
    {
        static int Main(string[] args)
        {
            string mode = "auto";
            string ip = "";
            string outPath = "probe.json";
            int seconds = 45;
            int channel = 1;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--mode" && i + 1 < args.Length) mode = args[++i];
                else if (args[i] == "--ip" && i + 1 < args.Length) ip = args[++i];
                else if (args[i] == "--channel" && i + 1 < args.Length) channel = int.Parse(args[++i]);
                else if (args[i] == "--seconds" && i + 1 < args.Length) seconds = int.Parse(args[++i]);
                else if (args[i] == "--out" && i + 1 < args.Length) outPath = args[++i];
            }

            List<string> logs = new List<string>();
            TeacherSimCore core = null;
            string error = "";
            bool started = false;

            try
            {
                core = new TeacherSimCore();
                if (ip.Length > 0) core.SetLocalIp(ip);
                core.SetChannel(channel);
                core.SetProtocolMode(ParseMode(mode));
                core.OnLog += delegate(string s)
                {
                    lock (logs)
                    {
                        if (logs.Count < 400) logs.Add(s);
                    }
                };
                core.Start();
                started = true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
            }

            if (started) Thread.Sleep(Math.Max(5, seconds) * 1000);

            List<StudentInfo> students = new List<StudentInfo>();
            if (core != null)
            {
                try { students = core.SnapshotStudents(); }
                catch { }
                try { core.Stop(); }
                catch { }
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"mode\": \"").Append(Escape(mode)).Append("\",\n");
            sb.Append("  \"started\": ").Append(started ? "true" : "false").Append(",\n");
            sb.Append("  \"error\": \"").Append(Escape(error)).Append("\",\n");
            sb.Append("  \"localIp\": \"").Append(Escape(core != null ? core.LocalIp : "")).Append("\",\n");
            sb.Append("  \"channel\": ").Append(core != null ? core.ChannelId : 0).Append(",\n");
            sb.Append("  \"realTeacherIp\": \"").Append(Escape(core != null ? core.RealTeacherIp : "")).Append("\",\n");
            sb.Append("  \"studentCount\": ").Append(students.Count).Append(",\n");
            int loggedIn = 0;
            foreach (StudentInfo s in students)
                if (s.LoggedIn) loggedIn++;
            sb.Append("  \"loggedIn\": ").Append(loggedIn).Append(",\n");
            sb.Append("  \"students\": [");
            for (int i = 0; i < students.Count; i++)
            {
                StudentInfo s = students[i];
                if (i > 0) sb.Append(",");
                sb.Append("\n    {\"ip\": \"").Append(Escape(s.Ip))
                  .Append("\", \"loggedIn\": ").Append(s.LoggedIn ? "true" : "false")
                  .Append(", \"name\": \"").Append(Escape(s.ComputerName))
                  .Append("\", \"user\": \"").Append(Escape(s.UserName)).Append("\"}");
            }
            sb.Append(students.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"logs\": [");
            lock (logs)
            {
                for (int i = 0; i < logs.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append("\n    \"").Append(Escape(logs[i])).Append("\"");
                }
                if (logs.Count > 0) sb.Append("\n  ");
            }
            sb.Append("]\n}\n");

            string full = Path.GetFullPath(outPath);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine(full);
            return 0;
        }

        static TeacherSimCore.ProtocolMode ParseMode(string mode)
        {
            try
            {
                return (TeacherSimCore.ProtocolMode)Enum.Parse(typeof(TeacherSimCore.ProtocolMode), mode, true);
            }
            catch
            {
                return TeacherSimCore.ProtocolMode.Auto;
            }
        }

        static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\r': break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append(" ");
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
