using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using ToolboxCommon;

namespace JiYuToolbox
{
    internal class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return UI.Panel; } }
        public override Color MenuBorder { get { return UI.Line; } }
        public override Color MenuItemBorder { get { return UI.Line; } }
        public override Color MenuItemSelected { get { return UI.PanelHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return UI.PanelHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return UI.PanelHover; } }
        public override Color ImageMarginGradientBegin { get { return UI.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return UI.Panel; } }
        public override Color ImageMarginGradientEnd { get { return UI.Panel; } }
        public override Color SeparatorDark { get { return UI.Line; } }
        public override Color SeparatorLight { get { return UI.Panel; } }
    }
}
