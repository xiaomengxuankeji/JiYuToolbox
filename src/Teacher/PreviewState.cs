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
    class PreviewState
    {
        public uint FrameSeq;
        public int Total;
        public byte[] Buf;
        public int Got;
        public Dictionary<int, int> Received = new Dictionary<int, int>();
    }
}
