using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Forms;
using PoolTournament.Services;

namespace PoolTournament.Models
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            try
            {
                // Khởi tạo Supabase ngầm trước khi mở Form để tránh khóa luồng UI (Deadlock)
                Task.Run(async () =>
                {
                    await SupabaseClient.InitializeAsync();
                }).Wait();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Không thể kết nối ban đầu đến Supabase!\n\nLỗi: {ex.Message}",
                    "Cảnh báo kết nối",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
            }

            try
            {
                while (true)
                {
                    using (var login = new LoginForm())
                    {
                        var result = login.ShowDialog();
                        if (result != DialogResult.OK || AuthSession.CurrentUser == null)
                            break;

                        bool logoutRequested = false;
                        using (var main = new MainForm(AuthSession.CurrentUser))
                        {
                            Application.Run(main);
                            logoutRequested = main.LoggedOut;
                        }

                        // Chỉ quay lại màn hình đăng nhập khi người dùng chủ động chọn "Đăng xuất"
                        if (!logoutRequested)
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Lỗi khởi động ứng dụng:\n\n" + ex.ToString(),
                    "Lỗi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
