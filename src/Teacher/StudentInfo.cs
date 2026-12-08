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
    public class StudentInfo
    {
        public string Ip;
        public bool LoggedIn;
        public string ComputerName = "", UserName = "", Mac = "", Os = "", OsVer = "";
        public string CpuVendor = "", CpuModel = "", Mem = "", StatusText = "";
        public uint StuId;

        public uint LinkId = 1;
        public Dictionary<uint, string> Processes = new Dictionary<uint, string>();
        public Dictionary<uint, string> Windows = new Dictionary<uint, string>();

        public string Display
        {
            get
            {
                string name = string.IsNullOrEmpty(ComputerName) ? "?" : ComputerName;
                string st = LoggedIn ? "" : "  [未登录]";
                return Ip + "  " + name + st;
            }
        }
    }
}
