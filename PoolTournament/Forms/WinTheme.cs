using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PoolTournament
{
    // Tô tối thanh tiêu đề cửa sổ và thanh cuộn cho hợp tông navy.
    // Windows cũ không hỗ trợ thì tự bỏ qua, không gây lỗi.
    internal static class WinTheme
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

        private const int DwmUseImmersiveDarkModeOld = 19; // Windows 10 cũ
        private const int DwmUseImmersiveDarkMode = 20;    // Windows 10 mới / 11
        private const int DwmBorderColor = 34;             // Windows 11
        private const int DwmCaptionColor = 35;            // Windows 11
        private const int DwmTextColor = 36;               // Windows 11

        public static void ApplyDarkTitleBar(Form form, Color caption, Color text, Color border)
        {
            try
            {
                var handle = form.Handle;

                int on = 1;
                if (DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, DwmUseImmersiveDarkModeOld, ref on, sizeof(int));

                int cap = ToColorRef(caption);
                DwmSetWindowAttribute(handle, DwmCaptionColor, ref cap, sizeof(int));
                int txt = ToColorRef(text);
                DwmSetWindowAttribute(handle, DwmTextColor, ref txt, sizeof(int));
                int bor = ToColorRef(border);
                DwmSetWindowAttribute(handle, DwmBorderColor, ref bor, sizeof(int));
            }
            catch
            {
                // hệ điều hành không hỗ trợ: giữ giao diện mặc định
            }
        }

        public static void ApplyDarkScrollbars(Control control)
        {
            try
            {
                SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            }
            catch
            {
                // bỏ qua
            }
        }

        private static int ToColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);
    }
}