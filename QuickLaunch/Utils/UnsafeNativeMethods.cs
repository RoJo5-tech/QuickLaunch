using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace QuickLaunch.Utils
{
    public static class UnsafeNativeMethods
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
        public static extern bool SetForegroundWindow(HandleRef hWnd);

        // SHAppBarMessage: 작업표시줄 위치 조회 (ABM_GETTASKBARPOS)
        private const uint ABM_GETTASKBARPOS = 0x00000005;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        /// <summary>
        /// 주 작업표시줄의 화면 영역과 위치(ABE_LEFT=0, TOP=1, RIGHT=2, BOTTOM=3)를 조회한다.
        /// </summary>
        public static bool TryGetTaskbarPosition(out System.Drawing.Rectangle bounds, out int edge)
        {
            bounds = System.Drawing.Rectangle.Empty;
            edge = -1;

            APPBARDATA data = new APPBARDATA();
            data.cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA));

            if (SHAppBarMessage(ABM_GETTASKBARPOS, ref data) == UIntPtr.Zero)
            {
                return false;
            }

            bounds = System.Drawing.Rectangle.FromLTRB(data.rc.Left, data.rc.Top, data.rc.Right, data.rc.Bottom);
            edge = (int)data.uEdge;
            return !bounds.IsEmpty;
        }
    }
}
