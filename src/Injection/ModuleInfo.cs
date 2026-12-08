using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace JiYuToolbox
{
    internal class ModuleInfo
    {
        public string Name;
        public IntPtr Base;
        public int Size;
        public string Path;
    }
}
