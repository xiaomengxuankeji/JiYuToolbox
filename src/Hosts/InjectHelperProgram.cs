using System;
using System.Text;

namespace JiYuToolbox
{
    internal static class InjectHelperProgram
    {
        static void Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            string r;
            try { r = InjectCore.Execute(args); }
            catch (Exception ex) { r = "失败：" + ex.GetType().Name + "：" + ex.Message; }
            try { Console.Out.Write(r); } catch { }
            Environment.Exit(r.StartsWith("成功") ? 0 : 1);
        }
    }
}
