using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PoolTournament.Models;
using PoolTournament.Services;

namespace PoolTournament.Forms
{
    public class TableCameraForm : Form
    {
        private class Canvas : Panel
        {
            public Canvas() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        private readonly Canvas canvas = new Canvas { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 18, 22) };
        private readonly System.Windows.Forms.Timer frameTimer = new System.Windows.Forms.Timer { Interval = 33 };
        private readonly System.Windows.Forms.Timer syncTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        private readonly TableAnimation animation = new TableAnimation();

        private readonly Button btnScore = new Button();
        private readonly Label lblMode = new Label();

        private TableOverview overview;
        private readonly Guid tableId;
        private readonly string tableName;
        private readonly int raceTo;
        private bool _readOnly;
        private string player1 = "", player2 = "";
        private int score1, score2;
        private bool loading, updating, ended;

        public TableCameraForm(TableOverview overview, int raceTo = 0, bool readOnly = false)
        {
            this.overview = overview;
            this.raceTo = raceTo;
            tableId = overview.Table.Id;
            tableName = overview.Table.TableName ?? "";

            bool canEverEdit = AuthSession.IsAdmin || IsCurrentUserReferee();
            _readOnly = readOnly || !canEverEdit;

            Apply(overview);

            ClientSize = new Size(1000, 650);
            MinimumSize = new Size(800, 550);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(18, 18, 22);

            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                Padding = new Padding(10, 7, 10, 7),
                BackColor = Color.FromArgb(14, 29, 59),
                WrapContents = false
            };

            btnScore.Text = "Cập nhật tỷ số";
            btnScore.AutoSize = true;
            btnScore.Height = 30;
            btnScore.Padding = new Padding(10, 2, 10, 2);
            btnScore.Margin = new Padding(0, 0, 12, 0);
            btnScore.FlatStyle = FlatStyle.Flat;
            btnScore.FlatAppearance.BorderSize = 0;
            btnScore.BackColor = Color.FromArgb(59, 130, 246);
            btnScore.ForeColor = Color.White;
            btnScore.Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
            btnScore.Cursor = Cursors.Hand;
            btnScore.Click += async (s, e) => await UpdateScoreAsync();

            lblMode.AutoSize = true;
            lblMode.Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold);
            lblMode.Margin = new Padding(0, 6, 0, 0);

            bar.Controls.Add(btnScore);
            bar.Controls.Add(lblMode);

            Controls.Add(canvas); // Fill phải được Add trước
            Controls.Add(bar);

            UpdateModeUi();

            Load += async (s, e) => await CheckInitialPermissionAsync();
            canvas.Paint += (s, e) => Render(e.Graphics);
            frameTimer.Tick += (s, e) => { animation.Step(); canvas.Invalidate(); };
            syncTimer.Tick += async (s, e) => await ReloadAsync();
            frameTimer.Start();
            syncTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            frameTimer.Dispose();
            syncTimer.Dispose();
            base.OnFormClosed(e);
        }

        private static bool IsCurrentUserReferee() =>
            AuthSession.CurrentUser != null &&
            UserRole.Normalize(AuthSession.CurrentUser.Role) == UserRole.Referee;

        private static Guid? TryParseCurrentUserId() =>
            Guid.TryParse(AuthSession.CurrentUser?.Id, out Guid id) ? id : null;

        private void UpdateTitle(string? syncError = null)
        {
            string title = "Camera - " + tableName + (_readOnly ? " (Chỉ xem)" : "");
            if (!string.IsNullOrWhiteSpace(syncError))
                title += " (mất đồng bộ: " + syncError + ")";
            Text = title;
        }

        private void UpdateModeUi()
        {
            btnScore.Visible = !_readOnly;
            btnScore.Enabled = !_readOnly && !updating && !ended && overview.CurrentMatch != null;

            if (_readOnly)
            {
                lblMode.Text = "👁 Chế độ chỉ xem — Bạn không được phân công trực bàn này";
                lblMode.ForeColor = Color.FromArgb(251, 191, 36);
            }
            else if (ended)
            {
                lblMode.Text = "Trận đã kết thúc — Không thể chỉnh sửa tỷ số";
                lblMode.ForeColor = Color.FromArgb(148, 163, 184);
            }
            else
            {
                lblMode.Text = "⚖ Bạn có quyền cập nhật tỷ số bàn này";
                lblMode.ForeColor = Color.FromArgb(110, 231, 183);
            }

            UpdateTitle();
        }

        // Phòng trường hợp form được mở trực tiếp từ chỗ khác mà chưa truyền readOnly
        private async Task CheckInitialPermissionAsync()
        {
            if (_readOnly || AuthSession.IsAdmin || ended) return;

            Guid? myId = TryParseCurrentUserId();
            try
            {
                Guid? latestRefId = await TableRefereeService.GetAssignedRefereeIdAsync(tableId);
                if (!myId.HasValue || latestRefId != myId.Value)
                {
                    if (!IsDisposed) { _readOnly = true; UpdateModeUi(); }
                    return;
                }

                var conflict = await TableRefereeService.GetTournamentConflictAsync(tableId, myId.Value);
                if (conflict != null && !IsDisposed)
                {
                    _readOnly = true;
                    UpdateModeUi();
                }
            }
            catch
            {
                // Vẫn kiểm tra chặt lại khi bấm Cập nhật tỷ số
            }
        }

        private async Task<bool> VerifyStillCanEditAsync()
        {
            if (_readOnly) return false;
            if (AuthSession.IsAdmin) return true;

            Guid? myId = TryParseCurrentUserId();
            if (!IsCurrentUserReferee() || !myId.HasValue)
            {
                _readOnly = true;
                UpdateModeUi();
                MessageBox.Show(
                    "Bạn không có quyền chỉnh sửa tỷ số bàn này.",
                    "Chế độ chỉ xem", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            try
            {
                Guid? latestRefId = await TableRefereeService.GetAssignedRefereeIdAsync(tableId);
                if (IsDisposed) return false;

                if (latestRefId != myId.Value)
                {
                    _readOnly = true;
                    UpdateModeUi();
                    MessageBox.Show(
                        $"Bạn không còn được phân công trực \"{tableName}\". Camera đã chuyển sang chế độ chỉ xem.",
                        "Đã thu hồi quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                var conflict = await TableRefereeService.GetTournamentConflictAsync(tableId, myId.Value);
                if (IsDisposed) return false;

                if (conflict != null)
                {
                    _readOnly = true;
                    UpdateModeUi();
                    MessageBox.Show(
                        $"Bạn đang có tên trong giải \"{conflict.TournamentTitle}\" nên không được sửa tỷ số bàn \"{tableName}\".\n" +
                        "Camera đã chuyển sang chế độ chỉ xem.",
                        "Xung đột trọng tài - giải đấu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    MessageBox.Show(
                        $"Không kiểm tra được quyền phân công / giải đấu hiện tại: {ex.Message}",
                        "Không thể cập nhật", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return false;
            }
        }

        private void Apply(TableOverview latest)
        {
            var match = latest.CurrentMatch;
            ended = match == null; // giữ lại tên và tỷ số cuối cùng
            if (match == null) return;
            overview = latest;
            player1 = match.Player1Name ?? "";
            player2 = match.Player2Name ?? "";
            score1 = match.Score1;
            score2 = match.Score2;
        }

        private async Task ReloadAsync()
        {
            if (loading || updating) return;
            loading = true;
            try
            {
                var all = await TableService.GetTablesOverviewAsync();
                var latest = all.FirstOrDefault(o => o.Table.Id == tableId || o.Table.TableName == tableName);
                if (latest != null && !IsDisposed)
                    Apply(latest);

                // Nếu Admin gỡ/đổi trọng tài khi camera đang mở -> tự hạ xuống chỉ xem
                if (!_readOnly && !AuthSession.IsAdmin && !ended && !IsDisposed)
                {
                    Guid? myId = TryParseCurrentUserId();
                    try
                    {
                        Guid? latestRefId = await TableRefereeService.GetAssignedRefereeIdAsync(tableId);
                        if (!myId.HasValue || latestRefId != myId.Value)
                        {
                            _readOnly = true;
                        }
                        else if (await TableRefereeService.GetTournamentConflictAsync(tableId, myId.Value) != null)
                        {
                            _readOnly = true;
                        }
                    }
                    catch { }
                }

                if (!IsDisposed)
                    UpdateModeUi();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    UpdateTitle(ex.Message);
            }
            finally
            {
                loading = false;
            }
        }

        private async Task UpdateScoreAsync()
        {
            if (_readOnly || updating || ended || overview.CurrentMatch == null) return;
            updating = true;
            btnScore.Enabled = false;
            try
            {
                if (!await VerifyStillCanEditAsync() || IsDisposed)
                    return;

                using var dlg = new UpdateScoreDialog(tableName, overview.CurrentMatch);
                dlg.ShowDialog(this);
                if (dlg.Changed)
                {
                    score1 = dlg.FinalScore1;
                    score2 = dlg.FinalScore2;
                    ended = dlg.Finished;

                    if (dlg.Finished)
                    {
                        try { await TableRefereeService.ClearRefereeAsync(tableId); } catch { }
                    }
                }
            }
            finally
            {
                updating = false;
                if (!IsDisposed) UpdateModeUi();
            }

            if (!IsDisposed)
                await ReloadAsync();
        }

        private void Render(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cw = canvas.Width, ch = canvas.Height;
            const float W = TableAnimation.W, H = TableAnimation.H;
            float scale = Math.Min((cw - 80) / W, (ch - 180) / H);
            if (scale <= 0) return;

            var state = g.Save();
            g.TranslateTransform((cw - W * scale) / 2, 50 + (ch - 150 - H * scale) / 2);
            g.ScaleTransform(scale, scale);

            using (var wood = new SolidBrush(Color.FromArgb(100, 60, 30)))
                g.FillRectangle(wood, -30, -30, W + 60, H + 60);
            using (var cloth = new LinearGradientBrush(new RectangleF(0, 0, W, H),
                       Color.FromArgb(20, 130, 90), Color.FromArgb(8, 80, 60), 45f))
                g.FillRectangle(cloth, 0, 0, W, H);

            foreach (float x in new[] { 0f, W / 2, W })
                foreach (float y in new[] { 0f, H })
                    g.FillEllipse(Brushes.Black, x - 22, y - 22, 44, 44);

            animation.Draw(g);
            g.Restore(state);

            using (var big = new Font("Segoe UI", 22, FontStyle.Bold))
            using (var mid = new Font("Segoe UI", 12, FontStyle.Bold))
            using (var center = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                if (DateTime.Now.Millisecond < 600) g.FillEllipse(Brushes.Red, 16, 17, 12, 12);
                string liveText = "LIVE  |  " + tableName + (_readOnly ? "  •  CHỈ XEM" : "");
                g.DrawString(liveText, mid, Brushes.White, 34, 12);
                g.DrawString(DateTime.Now.ToString("HH:mm:ss"), mid, Brushes.White, cw - 100, 12);

                // Bảng điểm kiểu truyền hình
                float top = ch - 90, side = (cw - 200) / 2f;
                var left = new RectangleF(20, top, side - 20, 56);
                var score = new RectangleF(side, top, 200, 56);
                var right = new RectangleF(side + 200, top, side - 20, 56);

                using (var dark = new SolidBrush(Color.FromArgb(225, 15, 30, 60)))
                {
                    g.FillRectangle(dark, left);
                    g.FillRectangle(dark, right);
                }
                g.FillRectangle(Brushes.Gold, score);
                g.DrawString(player1, mid, Brushes.White, left, center);
                g.DrawString(player2, mid, Brushes.White, right, center);
                g.DrawString(score1 + " - " + score2, big, Brushes.Black, score, center);

                string status = ended ? "TRẬN ĐÃ KẾT THÚC"
                    : raceTo <= 0 ? "ĐANG THI ĐẤU"
                    : score1 >= raceTo ? player1 + " THẮNG"
                    : score2 >= raceTo ? player2 + " THẮNG"
                    : "RACE TO " + raceTo;
                g.DrawString(status, mid, Brushes.Gold, new RectangleF(0, top + 60, cw, 26), center);
            }
        }
    }
}