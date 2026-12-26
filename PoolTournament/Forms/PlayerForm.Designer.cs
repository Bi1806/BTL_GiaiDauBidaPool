using System;
using System.Drawing;
using System.Windows.Forms;

namespace PoolTournament
{
    partial class PlayerForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        // Bảng màu Midnight Navy đồng bộ tuyệt đối với Trang chủ & Bốc thăm
        private static readonly Color BgMain = Color.FromArgb(6, 13, 36);
        private static readonly Color BgCard = Color.FromArgb(11, 26, 64);
        private static readonly Color BgHeader = Color.FromArgb(6, 13, 36);
        private static readonly Color BgGridHead = Color.FromArgb(16, 36, 86);
        private static readonly Color BgInput = Color.FromArgb(13, 27, 62);
        private static readonly Color BgInputFocus = Color.FromArgb(17, 36, 80);
        private static readonly Color BgSummaryBar = Color.FromArgb(19, 43, 99);
        private static readonly Color BorderCard = Color.FromArgb(30, 62, 128);
        private static readonly Color BorderInput = Color.FromArgb(36, 68, 134);
        private static readonly Color AccentGold = Color.FromArgb(244, 196, 72);
        private static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color AccentFocus = Color.FromArgb(64, 140, 255);
        private static readonly Color AccentAmber = Color.FromArgb(217, 119, 6);
        private static readonly Color AccentRed = Color.FromArgb(220, 38, 38);
        private static readonly Color BtnSecondary = Color.FromArgb(24, 46, 94);
        private static readonly Color TextMain = Color.FromArgb(240, 246, 255);
        private static readonly Color TextMuted = Color.FromArgb(138, 160, 204);
        private static readonly Color TextInfoBlue = Color.FromArgb(96, 165, 250);
        private static readonly Color RowAlt = Color.FromArgb(14, 31, 74);
        private static readonly Color RowSel = Color.FromArgb(37, 99, 235);
        private static readonly Color RowSelSoft = Color.FromArgb(26, 58, 126);

        private void InitializeComponent()
        {
            DataGridViewCellStyle altRowStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle headerStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle cellStyle = new DataGridViewCellStyle();

            DataGridViewCellStyle softAltStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle softCellStyle = new DataGridViewCellStyle();

            pnlHeader = new Panel();
            pnlHeaderAccent = new Panel();
            lblHeaderTitle = new Label();
            lblHeaderSub = new Label();
            pnlContent = new Panel();
            splitContainer = new SplitContainer();
            pnlLeftSpacer = new Panel();
            pnlRightSpacer = new Panel();

            pnlPlayersCard = new Panel();
            pnlPlayersHeader = new Panel();
            pnlPlayersDivider = new Panel();
            lblPlayersTitle = new Label();
            txtSearch = new TextBox();
            boxSearch = new DarkInputPanel(txtSearch, true);
            dgvPlayers = new DataGridView();

            gbPlayerInfo = new Panel();
            pnlInfoDivider = new Panel();
            lblInfoTitle = new Label();
            tlpInfo = new TableLayoutPanel();
            lblName = new Label();
            txtFullName = new TextBox();
            boxFullName = new DarkInputPanel(txtFullName, false);
            lblRank = new Label();
            cbRankLevel = new DarkComboBox { Placeholder = "Chọn hạng..." };
            picAvatar = new RoundedAvatarBox();
            lblPhone = new Label();
            txtPhone = new TextBox();
            boxPhone = new DarkInputPanel(txtPhone, false);
            lblStatus = new Label();
            cbStatus = new DarkComboBox { Placeholder = "Trạng thái..." };
            lblEmail = new Label();
            txtEmail = new TextBox();
            boxEmail = new DarkInputPanel(txtEmail, false);
            lblAvatar = new Label();
            tlpAvatarPick = new TableLayoutPanel();
            btnChooseAvatar = new Button();
            txtAvatarUrl = new TextBox();
            boxAvatarUrl = new DarkInputPanel(txtAvatarUrl, false);
            flpButtons = new FlowLayoutPanel();
            btnAdd = new Button();
            btnUpdate = new Button();
            btnDelete = new Button();
            btnClear = new Button();

            gbTournaments = new Panel();
            pnlTourDivider = new Panel();
            lblTournamentsTitle = new Label();
            pnlTotalWrap = new Panel();
            lblTotalTournaments = new Label();
            dgvTournaments = new DataGridView();

            gbTourDetail = new Panel();
            pnlDetailHeader = new Panel();
            lblDetailTitle = new Label();
            lblDetailTourName = new Label();
            pnlDetailDivider = new Panel();
            tlpDetailStats = new TableLayoutPanel();
            statGroupRank = new DetailStatBox("BẢNG / THỨ HẠNG", AccentGold);
            statRecord = new DetailStatBox("THÀNH TÍCH", Color.FromArgb(52, 211, 153));
            statStage = new DetailStatBox("TRẠNG THÁI GIẢI", TextInfoBlue);
            dgvPlayerMatches = new DataGridView();
            lblDetailEmpty = new Label();

            pnlHeader.SuspendLayout();
            pnlContent.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer).BeginInit();
            splitContainer.Panel1.SuspendLayout();
            splitContainer.Panel2.SuspendLayout();
            splitContainer.SuspendLayout();
            pnlPlayersCard.SuspendLayout();
            pnlPlayersHeader.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvPlayers).BeginInit();
            gbPlayerInfo.SuspendLayout();
            tlpInfo.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picAvatar).BeginInit();
            tlpAvatarPick.SuspendLayout();
            flpButtons.SuspendLayout();
            gbTournaments.SuspendLayout();
            pnlTotalWrap.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvTournaments).BeginInit();
            gbTourDetail.SuspendLayout();
            pnlDetailHeader.SuspendLayout();
            tlpDetailStats.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvPlayerMatches).BeginInit();
            SuspendLayout();

            // Shared DataGridView Styles (Bảng chính Cơ thủ)
            altRowStyle.BackColor = RowAlt;
            altRowStyle.ForeColor = TextMain;
            altRowStyle.Padding = new Padding(10, 0, 10, 0);
            altRowStyle.SelectionBackColor = RowSel;
            altRowStyle.SelectionForeColor = Color.White;

            headerStyle.BackColor = BgGridHead;
            headerStyle.ForeColor = AccentGold;
            headerStyle.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            headerStyle.Padding = new Padding(10, 0, 10, 0);
            headerStyle.SelectionBackColor = BgGridHead;
            headerStyle.SelectionForeColor = AccentGold;

            cellStyle.BackColor = BgCard;
            cellStyle.ForeColor = TextMain;
            cellStyle.Font = new Font("Segoe UI", 9.5F);
            cellStyle.Padding = new Padding(10, 0, 10, 0);
            cellStyle.SelectionBackColor = RowSel;
            cellStyle.SelectionForeColor = Color.White;

            // Soft Selection Styles (Bảng Giải đấu & Trận đấu để giữ rõ màu trạng thái)
            softAltStyle.BackColor = RowAlt;
            softAltStyle.ForeColor = TextMain;
            softAltStyle.Padding = new Padding(8, 0, 8, 0);
            softAltStyle.SelectionBackColor = RowSelSoft;
            softAltStyle.SelectionForeColor = Color.White;

            softCellStyle.BackColor = BgCard;
            softCellStyle.ForeColor = TextMain;
            softCellStyle.Font = new Font("Segoe UI", 9F);
            softCellStyle.Padding = new Padding(8, 0, 8, 0);
            softCellStyle.SelectionBackColor = RowSelSoft;
            softCellStyle.SelectionForeColor = Color.White;

            // pnlHeader
            pnlHeader.BackColor = BgHeader;
            pnlHeader.Dock = DockStyle.Top;
            pnlHeader.Height = 66;
            pnlHeader.Padding = new Padding(54, 10, 20, 0);
            pnlHeader.Controls.Add(lblHeaderSub);
            pnlHeader.Controls.Add(lblHeaderTitle);
            pnlHeader.Controls.Add(pnlHeaderAccent);

            pnlHeaderAccent.BackColor = Color.FromArgb(196, 154, 48);
            pnlHeaderAccent.Dock = DockStyle.Bottom;
            pnlHeaderAccent.Height = 1;

            lblHeaderTitle.AutoSize = true;
            lblHeaderTitle.Dock = DockStyle.Top;
            lblHeaderTitle.Font = new Font("Segoe UI", 13.5F, FontStyle.Bold);
            lblHeaderTitle.ForeColor = AccentGold;
            lblHeaderTitle.UseMnemonic = false;
            lblHeaderTitle.Text = "QUẢN LÝ CƠ THỦ & GIẢI ĐẤU";

            lblHeaderSub.AutoSize = true;
            lblHeaderSub.Dock = DockStyle.Top;
            lblHeaderSub.Font = new Font("Segoe UI", 8.5F);
            lblHeaderSub.ForeColor = TextMuted;
            lblHeaderSub.UseMnemonic = false;
            lblHeaderSub.Text = "POOL BILLIARDS CLUB  •  HỒ SƠ CƠ THỦ & LỊCH SỬ THI ĐẤU";

            // pnlContent
            pnlContent.BackColor = BgMain;
            pnlContent.Dock = DockStyle.Fill;
            pnlContent.Padding = new Padding(16, 14, 16, 16);
            pnlContent.Controls.Add(splitContainer);

            // splitContainer
            splitContainer.BackColor = BgMain;
            splitContainer.Dock = DockStyle.Fill;
            splitContainer.Size = new Size(1168, 580);
            splitContainer.SplitterWidth = 12;
            splitContainer.Panel1.BackColor = BgMain;
            splitContainer.Panel2.BackColor = BgMain;
            splitContainer.Panel1.Controls.Add(pnlPlayersCard);
            splitContainer.Panel1.Controls.Add(pnlLeftSpacer);
            splitContainer.Panel1.Controls.Add(gbPlayerInfo);
            splitContainer.Panel2.Controls.Add(gbTourDetail);
            splitContainer.Panel2.Controls.Add(pnlRightSpacer);
            splitContainer.Panel2.Controls.Add(gbTournaments);
   
            pnlLeftSpacer.BackColor = BgMain;
            pnlLeftSpacer.Dock = DockStyle.Top;
            pnlLeftSpacer.Height = 12;

            pnlRightSpacer.BackColor = BgMain;
            pnlRightSpacer.Dock = DockStyle.Top;
            pnlRightSpacer.Height = 12;

            // =====================================================
            // CỘT TRÁI - TRÊN: THÔNG TIN CHI TIẾT CƠ THỦ
            // =====================================================
            gbPlayerInfo.BackColor = BgCard;
            gbPlayerInfo.Dock = DockStyle.Top;
            gbPlayerInfo.AutoSize = true;
            gbPlayerInfo.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            gbPlayerInfo.Padding = new Padding(16, 10, 16, 14);
            gbPlayerInfo.Controls.Add(tlpInfo);
            gbPlayerInfo.Controls.Add(pnlInfoDivider);
            gbPlayerInfo.Controls.Add(lblInfoTitle);

            lblInfoTitle.Dock = DockStyle.Top;
            lblInfoTitle.Height = 28;
            lblInfoTitle.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
            lblInfoTitle.ForeColor = AccentGold;
            lblInfoTitle.UseMnemonic = false;
            lblInfoTitle.Text = "●  THÔNG TIN CHI TIẾT CƠ THỦ";
            lblInfoTitle.TextAlign = ContentAlignment.MiddleLeft;

            pnlInfoDivider.BackColor = BorderCard;
            pnlInfoDivider.Dock = DockStyle.Top;
            pnlInfoDivider.Height = 1;

            tlpInfo.AutoSize = true;
            tlpInfo.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tlpInfo.BackColor = BgCard;
            tlpInfo.Dock = DockStyle.Top;
            tlpInfo.Padding = new Padding(0, 10, 0, 0);
            tlpInfo.ColumnCount = 5;
            tlpInfo.RowCount = 4;
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 144F));
            for (int i = 0; i < 4; i++) tlpInfo.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            tlpInfo.Controls.Add(lblName, 0, 0);
            tlpInfo.Controls.Add(boxFullName, 1, 0);
            tlpInfo.Controls.Add(lblRank, 2, 0);
            tlpInfo.Controls.Add(cbRankLevel, 3, 0);
            tlpInfo.Controls.Add(picAvatar, 4, 0);
            tlpInfo.Controls.Add(lblPhone, 0, 1);
            tlpInfo.Controls.Add(boxPhone, 1, 1);
            tlpInfo.Controls.Add(lblStatus, 2, 1);
            tlpInfo.Controls.Add(cbStatus, 3, 1);
            tlpInfo.Controls.Add(lblEmail, 0, 2);
            tlpInfo.Controls.Add(boxEmail, 1, 2);
            tlpInfo.Controls.Add(lblAvatar, 2, 2);
            tlpInfo.Controls.Add(tlpAvatarPick, 3, 2);
            tlpInfo.Controls.Add(flpButtons, 0, 3);
            tlpInfo.SetRowSpan(picAvatar, 4);
            tlpInfo.SetColumnSpan(flpButtons, 4);

            ConfigureLabel(lblName, "Họ và tên:");
            ConfigureInputBox(boxFullName, txtFullName, "Nhập tên cơ thủ...");
            ConfigureLabel(lblRank, "Hạng:");
            ConfigureComboBox(cbRankLevel, new object[] { "A", "B", "C", "D", "E", "F", "Chuyên nghiệp", "Nghiệp dư" });
            ConfigureLabel(lblPhone, "Điện thoại:");
            ConfigureInputBox(boxPhone, txtPhone, "0xxxxxxxxx (10 số)");
            txtPhone.MaxLength = 10;
            ConfigureLabel(lblStatus, "Trạng thái:");
            ConfigureComboBox(cbStatus, new object[] { "active", "suspended", "inactive" });
            cbStatus.SelectedIndex = 0;
            ConfigureLabel(lblEmail, "Email:");
            ConfigureInputBox(boxEmail, txtEmail, "ten@gmail.com");
            ConfigureLabel(lblAvatar, "Ảnh:");

            // picAvatar (Bo góc + Cover không viền đen thừa)
            picAvatar.BackColor = BgCard;
            picAvatar.BorderStyle = BorderStyle.None;
            picAvatar.Size = new Size(128, 128);
            picAvatar.Margin = new Padding(14, 4, 0, 4);
            picAvatar.Anchor = AnchorStyles.Top;

            // tlpAvatarPick
            tlpAvatarPick.AutoSize = true;
            tlpAvatarPick.Dock = DockStyle.Fill;
            tlpAvatarPick.BackColor = BgCard;
            tlpAvatarPick.ColumnCount = 2;
            tlpAvatarPick.RowCount = 1;
            tlpAvatarPick.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpAvatarPick.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpAvatarPick.Margin = new Padding(3, 4, 3, 4);
            tlpAvatarPick.Controls.Add(btnChooseAvatar, 0, 0);
            tlpAvatarPick.Controls.Add(boxAvatarUrl, 1, 0);

            ConfigureButton(btnChooseAvatar, "Chọn...", BtnSecondary, TextMain, 72, 30);
            btnChooseAvatar.Margin = new Padding(0, 0, 6, 0);
            btnChooseAvatar.Click += BtnChooseAvatar_Click;

            ConfigureInputBox(boxAvatarUrl, txtAvatarUrl, "Chưa chọn ảnh");
            txtAvatarUrl.ReadOnly = true;
            txtAvatarUrl.ForeColor = TextMuted;
            boxAvatarUrl.Margin = new Padding(0);

            // flpButtons
            flpButtons.AutoSize = true;
            flpButtons.WrapContents = false;
            flpButtons.BackColor = BgCard;
            flpButtons.Margin = new Padding(3, 12, 0, 0);
            flpButtons.Controls.Add(btnAdd);
            flpButtons.Controls.Add(btnUpdate);
            flpButtons.Controls.Add(btnDelete);
            flpButtons.Controls.Add(btnClear);

            ConfigureButton(btnAdd, "Thêm mới", AccentBlue, Color.White, 108, 34);
            btnAdd.Click += BtnAdd_Click;
            ConfigureButton(btnUpdate, "Cập nhật", AccentAmber, Color.White, 106, 34);
            btnUpdate.Click += BtnUpdate_Click;
            ConfigureButton(btnDelete, "Xóa", AccentRed, Color.White, 78, 34);
            btnDelete.Click += BtnDelete_Click;
            ConfigureButton(btnClear, "Làm mới", BtnSecondary, TextMain, 102, 34);
            btnClear.Click += BtnClear_Click;

            // =====================================================
            // CỘT TRÁI - DƯỚI: DANH SÁCH CƠ THỦ
            // =====================================================
            pnlPlayersCard.BackColor = BgCard;
            pnlPlayersCard.Dock = DockStyle.Fill;
            pnlPlayersCard.Padding = new Padding(16, 10, 16, 14);
            pnlPlayersCard.Controls.Add(dgvPlayers);
            pnlPlayersCard.Controls.Add(pnlPlayersDivider);
            pnlPlayersCard.Controls.Add(pnlPlayersHeader);

            pnlPlayersHeader.BackColor = BgCard;
            pnlPlayersHeader.Dock = DockStyle.Top;
            pnlPlayersHeader.Height = 38;
            pnlPlayersHeader.Padding = new Padding(0, 0, 0, 8);
            pnlPlayersHeader.Controls.Add(lblPlayersTitle);
            pnlPlayersHeader.Controls.Add(boxSearch);

            lblPlayersTitle.Dock = DockStyle.Fill;
            lblPlayersTitle.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
            lblPlayersTitle.ForeColor = AccentGold;
            lblPlayersTitle.UseMnemonic = false;
            lblPlayersTitle.Text = "●  DANH SÁCH CƠ THỦ";
            lblPlayersTitle.TextAlign = ContentAlignment.MiddleLeft;

            boxSearch.Dock = DockStyle.Right;
            boxSearch.Width = 248;
            boxSearch.Height = 30;
            boxSearch.Margin = new Padding(0);
            txtSearch.PlaceholderText = "Tìm tên, SĐT, email...";
            txtSearch.TextChanged += TxtSearch_TextChanged;

            pnlPlayersDivider.BackColor = BorderCard;
            pnlPlayersDivider.Dock = DockStyle.Top;
            pnlPlayersDivider.Height = 1;

            ConfigureGrid(dgvPlayers, altRowStyle, headerStyle, cellStyle);
            dgvPlayers.SelectionChanged += DgvPlayers_SelectionChanged;

            // =====================================================
            // CỘT PHẢI - TRÊN: GIẢI ĐẤU ĐÃ & ĐANG THAM GIA
            // =====================================================
            gbTournaments.BackColor = BgCard;
            gbTournaments.Dock = DockStyle.Top;
            gbTournaments.Height = 250;
            gbTournaments.Padding = new Padding(16, 10, 16, 12);
            gbTournaments.Controls.Add(dgvTournaments);
            gbTournaments.Controls.Add(pnlTotalWrap);
            gbTournaments.Controls.Add(pnlTourDivider);
            gbTournaments.Controls.Add(lblTournamentsTitle);

            lblTournamentsTitle.Dock = DockStyle.Top;
            lblTournamentsTitle.Height = 28;
            lblTournamentsTitle.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
            lblTournamentsTitle.ForeColor = AccentGold;
            lblTournamentsTitle.UseMnemonic = false;
            lblTournamentsTitle.Text = "●  GIẢI ĐẤU ĐÃ & ĐANG THAM GIA";
            lblTournamentsTitle.TextAlign = ContentAlignment.MiddleLeft;

            pnlTourDivider.BackColor = BorderCard;
            pnlTourDivider.Dock = DockStyle.Top;
            pnlTourDivider.Height = 1;

            pnlTotalWrap.BackColor = BgCard;
            pnlTotalWrap.Dock = DockStyle.Top;
            pnlTotalWrap.Height = 46;
            pnlTotalWrap.Padding = new Padding(0, 8, 0, 6);
            pnlTotalWrap.Controls.Add(lblTotalTournaments);

            lblTotalTournaments.BackColor = BgSummaryBar;
            lblTotalTournaments.Dock = DockStyle.Fill;
            lblTotalTournaments.ForeColor = TextInfoBlue;
            lblTotalTournaments.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            lblTotalTournaments.Padding = new Padding(12, 0, 12, 0);
            lblTotalTournaments.Text = "Tổng số giải đã tham gia: 0";
            lblTotalTournaments.TextAlign = ContentAlignment.MiddleLeft;

            ConfigureGrid(dgvTournaments, softAltStyle, headerStyle, softCellStyle);
            dgvTournaments.ColumnHeadersHeight = 34;
            dgvTournaments.RowTemplate.Height = 32;
            dgvTournaments.SelectionChanged += DgvTournaments_SelectionChanged;

            // =====================================================
            // CỘT PHẢI - DƯỚI: CHI TIẾT CƠ THỦ TẠI GIẢI (TỪ BỐC THĂM)
            // =====================================================
            gbTourDetail.BackColor = BgCard;
            gbTourDetail.Dock = DockStyle.Fill;
            gbTourDetail.Padding = new Padding(16, 10, 16, 14);
            gbTourDetail.Controls.Add(dgvPlayerMatches);
            gbTourDetail.Controls.Add(tlpDetailStats);
            gbTourDetail.Controls.Add(pnlDetailDivider);
            gbTourDetail.Controls.Add(pnlDetailHeader);

            pnlDetailHeader.BackColor = BgCard;
            pnlDetailHeader.Dock = DockStyle.Top;
            pnlDetailHeader.Height = 28;
            pnlDetailHeader.Controls.Add(lblDetailTourName);
            pnlDetailHeader.Controls.Add(lblDetailTitle);

            lblDetailTitle.Dock = DockStyle.Left;
            lblDetailTitle.AutoSize = true;
            lblDetailTitle.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
            lblDetailTitle.ForeColor = AccentGold;
            lblDetailTitle.UseMnemonic = false;
            lblDetailTitle.Text = "●  CHI TIẾT TẠI GIẢI ĐẤU";
            lblDetailTitle.TextAlign = ContentAlignment.MiddleLeft;

            lblDetailTourName.Dock = DockStyle.Fill;
            lblDetailTourName.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);
            lblDetailTourName.ForeColor = TextMuted;
            lblDetailTourName.UseMnemonic = false;
            lblDetailTourName.AutoEllipsis = true;
            lblDetailTourName.Text = "";
            lblDetailTourName.TextAlign = ContentAlignment.MiddleRight;

            pnlDetailDivider.BackColor = BorderCard;
            pnlDetailDivider.Dock = DockStyle.Top;
            pnlDetailDivider.Height = 1;

            tlpDetailStats.BackColor = BgCard;
            tlpDetailStats.Dock = DockStyle.Top;
            tlpDetailStats.Height = 76;
            tlpDetailStats.Padding = new Padding(0, 10, 0, 10);
            tlpDetailStats.ColumnCount = 3;
            tlpDetailStats.RowCount = 1;
            tlpDetailStats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            tlpDetailStats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
            tlpDetailStats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
            tlpDetailStats.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            statGroupRank.Margin = new Padding(0, 0, 6, 0);
            statRecord.Margin = new Padding(3, 0, 3, 0);
            statStage.Margin = new Padding(6, 0, 0, 0);
            tlpDetailStats.Controls.Add(statGroupRank, 0, 0);
            tlpDetailStats.Controls.Add(statRecord, 1, 0);
            tlpDetailStats.Controls.Add(statStage, 2, 0);

            ConfigureGrid(dgvPlayerMatches, softAltStyle, headerStyle, softCellStyle);
            dgvPlayerMatches.ColumnHeadersHeight = 34;
            dgvPlayerMatches.RowTemplate.Height = 32;
            dgvPlayerMatches.SelectionChanged += (s, e) => dgvPlayerMatches.ClearSelection();

            lblDetailEmpty.Dock = DockStyle.Fill;
            lblDetailEmpty.BackColor = BgCard;
            lblDetailEmpty.ForeColor = TextMuted;
            lblDetailEmpty.Font = new Font("Segoe UI", 9.5F);
            lblDetailEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblDetailEmpty.Text = "Chọn một cơ thủ và giải đấu để xem chi tiết kết quả bốc thăm & thi đấu.";
            lblDetailEmpty.Visible = true;
            dgvPlayerMatches.Controls.Add(lblDetailEmpty);

            // PlayerForm
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = BgMain;
            ClientSize = new Size(1200, 680);
            MinimumSize = new Size(1000, 560);
            Font = new Font("Segoe UI", 9.5F);
            ForeColor = TextMain;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Pool Tournament • Quản lý Cơ thủ";
            Controls.Add(pnlContent);
            Controls.Add(pnlHeader);

            pnlHeader.ResumeLayout(false);
            pnlHeader.PerformLayout();
            pnlContent.ResumeLayout(false);
            splitContainer.Panel1.ResumeLayout(false);
            splitContainer.Panel1.PerformLayout();
            splitContainer.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer).EndInit();
            splitContainer.ResumeLayout(false);
            pnlPlayersCard.ResumeLayout(false);
            pnlPlayersHeader.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvPlayers).EndInit();
            gbPlayerInfo.ResumeLayout(false);
            gbPlayerInfo.PerformLayout();
            tlpInfo.ResumeLayout(false);
            tlpInfo.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)picAvatar).EndInit();
            tlpAvatarPick.ResumeLayout(false);
            tlpAvatarPick.PerformLayout();
            flpButtons.ResumeLayout(false);
            flpButtons.PerformLayout();
            gbTournaments.ResumeLayout(false);
            pnlTotalWrap.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvTournaments).EndInit();
            gbTourDetail.ResumeLayout(false);
            pnlDetailHeader.ResumeLayout(false);
            pnlDetailHeader.PerformLayout();
            tlpDetailStats.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvPlayerMatches).EndInit();
            ResumeLayout(false);
        }

        private static void ConfigureLabel(Label lbl, string text)
        {
            lbl.AutoSize = true;
            lbl.Anchor = AnchorStyles.Left;
            lbl.ForeColor = TextMuted;
            lbl.Margin = new Padding(3, 6, 8, 6);
            lbl.Text = text;
        }

        private static void ConfigureInputBox(DarkInputPanel box, TextBox txt, string placeholder)
        {
            box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            box.Height = 30;
            box.Margin = new Padding(3, 4, 16, 4);
            txt.PlaceholderText = placeholder;
        }

        private static void ConfigureComboBox(DarkComboBox cb, object[] items)
        {
            cb.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cb.Height = 30;
            cb.Margin = new Padding(3, 4, 3, 4);
            cb.Items.AddRange(items);
        }

        private static void ConfigureButton(Button btn, string text, Color back, Color fore, int w, int h)
        {
            btn.Text = text;
            btn.BackColor = back;
            btn.ForeColor = fore;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.Size = new Size(w, h);
            btn.Cursor = Cursors.Hand;
            btn.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            btn.Margin = new Padding(0, 0, 8, 0);
            btn.UseVisualStyleBackColor = false;
        }

        private static void ConfigureGrid(DataGridView dgv, DataGridViewCellStyle alt, DataGridViewCellStyle header, DataGridViewCellStyle cell)
        {
            dgv.Dock = DockStyle.Fill;
            dgv.BackgroundColor = BgCard;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.GridColor = Color.FromArgb(22, 46, 100);
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = 36;
            dgv.RowTemplate.Height = 34;
            dgv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.MultiSelect = false;
            dgv.ReadOnly = true;
            dgv.RowHeadersVisible = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.AlternatingRowsDefaultCellStyle = alt;
            dgv.ColumnHeadersDefaultCellStyle = header;
            dgv.DefaultCellStyle = cell;
        }

        private Panel pnlHeader;
        private Panel pnlHeaderAccent;
        private Label lblHeaderTitle;
        private Label lblHeaderSub;
        private Panel pnlContent;
        private SplitContainer splitContainer;
        private Panel pnlLeftSpacer;
        private Panel pnlRightSpacer;
        private Panel pnlPlayersCard;
        private Panel pnlPlayersHeader;
        private Panel pnlPlayersDivider;
        private Label lblPlayersTitle;
        private TextBox txtSearch;
        private DarkInputPanel boxSearch;
        private DataGridView dgvPlayers;
        private Panel gbPlayerInfo;
        private Panel pnlInfoDivider;
        private Label lblInfoTitle;
        private TableLayoutPanel tlpInfo;
        private Label lblName;
        private TextBox txtFullName;
        private DarkInputPanel boxFullName;
        private Label lblRank;
        private DarkComboBox cbRankLevel;
        private RoundedAvatarBox picAvatar;
        private Label lblPhone;
        private TextBox txtPhone;
        private DarkInputPanel boxPhone;
        private Label lblStatus;
        private DarkComboBox cbStatus;
        private Label lblEmail;
        private TextBox txtEmail;
        private DarkInputPanel boxEmail;
        private Label lblAvatar;
        private TableLayoutPanel tlpAvatarPick;
        private Button btnChooseAvatar;
        private TextBox txtAvatarUrl;
        private DarkInputPanel boxAvatarUrl;
        private FlowLayoutPanel flpButtons;
        private Button btnAdd;
        private Button btnUpdate;
        private Button btnDelete;
        private Button btnClear;
        private Panel gbTournaments;
        private Panel pnlTourDivider;
        private Label lblTournamentsTitle;
        private Panel pnlTotalWrap;
        private Label lblTotalTournaments;
        private DataGridView dgvTournaments;
        private Panel gbTourDetail;
        private Panel pnlDetailHeader;
        private Label lblDetailTitle;
        private Label lblDetailTourName;
        private Panel pnlDetailDivider;
        private TableLayoutPanel tlpDetailStats;
        private DetailStatBox statGroupRank;
        private DetailStatBox statRecord;
        private DetailStatBox statStage;
        private DataGridView dgvPlayerMatches;
        private Label lblDetailEmpty;
    }
}