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

        // Bảng màu Modern Pool Club (Flat)
        private static readonly Color BgFeltDark = Color.FromArgb(10, 28, 22);
        private static readonly Color BgCard = Color.FromArgb(17, 43, 34);
        private static readonly Color BgWoodHeader = Color.FromArgb(28, 19, 14);
        private static readonly Color BgGridHead = Color.FromArgb(12, 34, 26);
        private static readonly Color BgInput = Color.FromArgb(8, 22, 17);
        private static readonly Color BorderFelt = Color.FromArgb(34, 76, 60);
        private static readonly Color AccentGold = Color.FromArgb(234, 179, 8);
        private static readonly Color AccentEmerald = Color.FromArgb(16, 185, 129);
        private static readonly Color AccentAmber = Color.FromArgb(217, 119, 6);
        private static readonly Color AccentRed = Color.FromArgb(220, 38, 38);
        private static readonly Color TextIvory = Color.FromArgb(241, 245, 242);
        private static readonly Color TextMuted = Color.FromArgb(148, 179, 166);
        private static readonly Color RowAlt = Color.FromArgb(14, 36, 28);
        private static readonly Color RowSel = Color.FromArgb(22, 92, 66);

        private void InitializeComponent()
        {
            DataGridViewCellStyle altRowStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle headerStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle cellStyle = new DataGridViewCellStyle();

            pnlHeader = new Panel();
            pnlHeaderAccent = new Panel();
            lblHeaderTitle = new Label();
            lblHeaderSub = new Label();
            pnlContent = new Panel();
            splitContainer = new SplitContainer();
            pnlPlayersCard = new Panel();
            pnlPlayersHeader = new Panel();
            pnlPlayersDivider = new Panel();
            lblPlayersTitle = new Label();
            txtSearch = new TextBox();
            dgvPlayers = new DataGridView();
            gbPlayerInfo = new Panel();
            pnlInfoDivider = new Panel();
            lblInfoTitle = new Label();
            tlpInfo = new TableLayoutPanel();
            lblName = new Label();
            txtFullName = new TextBox();
            lblRank = new Label();
            cbRankLevel = new ComboBox();
            picAvatar = new PictureBox();
            lblPhone = new Label();
            txtPhone = new TextBox();
            lblStatus = new Label();
            cbStatus = new ComboBox();
            lblEmail = new Label();
            txtEmail = new TextBox();
            lblAvatar = new Label();
            tlpAvatarPick = new TableLayoutPanel();
            btnChooseAvatar = new Button();
            txtAvatarUrl = new TextBox();
            flpButtons = new FlowLayoutPanel();
            btnAdd = new Button();
            btnUpdate = new Button();
            btnDelete = new Button();
            btnClear = new Button();
            gbTournaments = new Panel();
            pnlTourDivider = new Panel();
            lblTournamentsTitle = new Label();
            lblTotalTournaments = new Label();
            dgvTournaments = new DataGridView();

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
            ((System.ComponentModel.ISupportInitialize)dgvTournaments).BeginInit();
            SuspendLayout();

            // Shared DataGridView Styles
            altRowStyle.BackColor = RowAlt;
            altRowStyle.ForeColor = TextIvory;
            altRowStyle.Padding = new Padding(8, 0, 8, 0);
            altRowStyle.SelectionBackColor = RowSel;
            altRowStyle.SelectionForeColor = Color.White;

            headerStyle.BackColor = BgGridHead;
            headerStyle.ForeColor = AccentGold;
            headerStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            headerStyle.Padding = new Padding(8, 0, 8, 0);
            headerStyle.SelectionBackColor = BgGridHead;
            headerStyle.SelectionForeColor = AccentGold;

            cellStyle.BackColor = BgCard;
            cellStyle.ForeColor = TextIvory;
            cellStyle.Font = new Font("Segoe UI", 9.5F);
            cellStyle.Padding = new Padding(8, 0, 8, 0);
            cellStyle.SelectionBackColor = RowSel;
            cellStyle.SelectionForeColor = Color.White;

            // pnlHeader
            pnlHeader.BackColor = BgWoodHeader;
            pnlHeader.Dock = DockStyle.Top;
            pnlHeader.Height = 64;
            pnlHeader.Padding = new Padding(18, 10, 18, 0);
            pnlHeader.Controls.Add(lblHeaderSub);
            pnlHeader.Controls.Add(lblHeaderTitle);
            pnlHeader.Controls.Add(pnlHeaderAccent);

            pnlHeaderAccent.BackColor = AccentGold;
            pnlHeaderAccent.Dock = DockStyle.Bottom;
            pnlHeaderAccent.Height = 2;

            lblHeaderTitle.AutoSize = true;
            lblHeaderTitle.Dock = DockStyle.Top;
            lblHeaderTitle.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            lblHeaderTitle.ForeColor = TextIvory;
            lblHeaderTitle.Text = "🎱  QUẢN LÝ CƠ THỦ & GIẢI ĐẤU";

            lblHeaderSub.AutoSize = true;
            lblHeaderSub.Dock = DockStyle.Top;
            lblHeaderSub.Font = new Font("Segoe UI", 8.5F);
            lblHeaderSub.ForeColor = Color.FromArgb(204, 174, 128);
            lblHeaderSub.Text = "POOL BILLIARDS CLUB  •  HỒ SƠ CƠ THỦ & LỊCH SỬ THI ĐẤU";

            // pnlContent
            pnlContent.BackColor = BgFeltDark;
            pnlContent.Dock = DockStyle.Fill;
            pnlContent.Padding = new Padding(12);
            pnlContent.Controls.Add(splitContainer);

            // splitContainer
            splitContainer.BackColor = BgFeltDark;
            splitContainer.Dock = DockStyle.Fill;
            splitContainer.Size = new Size(1096, 536);
            splitContainer.SplitterWidth = 10;
            splitContainer.Panel1.BackColor = BgFeltDark;
            splitContainer.Panel2.BackColor = BgFeltDark;
            splitContainer.Panel1.Controls.Add(pnlPlayersCard);
            splitContainer.Panel1.Controls.Add(gbPlayerInfo);
            splitContainer.Panel2.Controls.Add(gbTournaments);

            // gbPlayerInfo
            gbPlayerInfo.BackColor = BgCard;
            gbPlayerInfo.Dock = DockStyle.Top;
            gbPlayerInfo.AutoSize = true;
            gbPlayerInfo.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            gbPlayerInfo.Padding = new Padding(14, 10, 14, 12);
            gbPlayerInfo.Controls.Add(tlpInfo);
            gbPlayerInfo.Controls.Add(pnlInfoDivider);
            gbPlayerInfo.Controls.Add(lblInfoTitle);

            lblInfoTitle.Dock = DockStyle.Top;
            lblInfoTitle.Height = 26;
            lblInfoTitle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lblInfoTitle.ForeColor = AccentGold;
            lblInfoTitle.Text = "●  THÔNG TIN CHI TIẾT CƠ THỦ";
            lblInfoTitle.TextAlign = ContentAlignment.MiddleLeft;

            pnlInfoDivider.BackColor = BorderFelt;
            pnlInfoDivider.Dock = DockStyle.Top;
            pnlInfoDivider.Height = 1;

            // tlpInfo
            tlpInfo.AutoSize = true;
            tlpInfo.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tlpInfo.BackColor = BgCard;
            tlpInfo.Dock = DockStyle.Top;
            tlpInfo.Padding = new Padding(0, 8, 0, 0);
            tlpInfo.ColumnCount = 5;
            tlpInfo.RowCount = 4;
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpInfo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140F));
            for (int i = 0; i < 4; i++) tlpInfo.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            tlpInfo.Controls.Add(lblName, 0, 0);
            tlpInfo.Controls.Add(txtFullName, 1, 0);
            tlpInfo.Controls.Add(lblRank, 2, 0);
            tlpInfo.Controls.Add(cbRankLevel, 3, 0);
            tlpInfo.Controls.Add(picAvatar, 4, 0);
            tlpInfo.Controls.Add(lblPhone, 0, 1);
            tlpInfo.Controls.Add(txtPhone, 1, 1);
            tlpInfo.Controls.Add(lblStatus, 2, 1);
            tlpInfo.Controls.Add(cbStatus, 3, 1);
            tlpInfo.Controls.Add(lblEmail, 0, 2);
            tlpInfo.Controls.Add(txtEmail, 1, 2);
            tlpInfo.Controls.Add(lblAvatar, 2, 2);
            tlpInfo.Controls.Add(tlpAvatarPick, 3, 2);
            tlpInfo.Controls.Add(flpButtons, 0, 3);
            tlpInfo.SetRowSpan(picAvatar, 4);
            tlpInfo.SetColumnSpan(flpButtons, 4);

            ConfigureLabel(lblName, "Họ và tên:");
            ConfigureTextBox(txtFullName, "Nhập tên cơ thủ...");
            ConfigureLabel(lblRank, "Hạng:");
            ConfigureComboBox(cbRankLevel, new object[] { "A", "B", "C", "D", "E", "F", "Chuyên nghiệp", "Nghiệp dư" });
            ConfigureLabel(lblPhone, "Điện thoại:");
            ConfigureTextBox(txtPhone, "0xxxxxxxxx (10 số)");
            txtPhone.MaxLength = 10;
            ConfigureLabel(lblStatus, "Trạng thái:");
            ConfigureComboBox(cbStatus, new object[] { "active", "suspended", "inactive" });
            cbStatus.SelectedIndex = 0;
            ConfigureLabel(lblEmail, "Email:");
            ConfigureTextBox(txtEmail, "ten@gmail.com");
            ConfigureLabel(lblAvatar, "Ảnh:");

            // picAvatar
            picAvatar.BackColor = BgInput;
            picAvatar.BorderStyle = BorderStyle.FixedSingle;
            picAvatar.Size = new Size(124, 124);
            picAvatar.Margin = new Padding(12, 4, 0, 4);
            picAvatar.SizeMode = PictureBoxSizeMode.Zoom;
            picAvatar.Anchor = AnchorStyles.Top;

            // tlpAvatarPick
            tlpAvatarPick.AutoSize = true;
            tlpAvatarPick.Dock = DockStyle.Fill;
            tlpAvatarPick.ColumnCount = 2;
            tlpAvatarPick.RowCount = 1;
            tlpAvatarPick.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpAvatarPick.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpAvatarPick.Margin = new Padding(3, 4, 3, 4);
            tlpAvatarPick.Controls.Add(btnChooseAvatar, 0, 0);
            tlpAvatarPick.Controls.Add(txtAvatarUrl, 1, 0);

            ConfigureButton(btnChooseAvatar, "Chọn...", BorderFelt, TextIvory, 72, 28);
            btnChooseAvatar.Margin = new Padding(0, 0, 6, 0);
            btnChooseAvatar.Click += BtnChooseAvatar_Click;

            ConfigureTextBox(txtAvatarUrl, "Chưa chọn ảnh");
            txtAvatarUrl.ReadOnly = true;
            txtAvatarUrl.ForeColor = TextMuted;
            txtAvatarUrl.Margin = new Padding(0, 2, 0, 2);

            // flpButtons (Thêm / Cập nhật / Xóa / Làm mới)
            flpButtons.AutoSize = true;
            flpButtons.WrapContents = false;
            flpButtons.Margin = new Padding(3, 10, 0, 0);
            flpButtons.Controls.Add(btnAdd);
            flpButtons.Controls.Add(btnUpdate);
            flpButtons.Controls.Add(btnDelete);
            flpButtons.Controls.Add(btnClear);

            ConfigureButton(btnAdd, "Thêm mới", AccentEmerald, Color.White, 96, 34);
            btnAdd.Click += BtnAdd_Click;
            ConfigureButton(btnUpdate, "Cập nhật", AccentAmber, Color.White, 96, 34);
            btnUpdate.Click += BtnUpdate_Click;
            ConfigureButton(btnDelete, "Xóa", AccentRed, Color.White, 78, 34);
            btnDelete.Click += BtnDelete_Click;
            ConfigureButton(btnClear, "Làm mới", BorderFelt, TextIvory, 90, 34);
            btnClear.Click += BtnClear_Click;

            // pnlPlayersCard
            pnlPlayersCard.BackColor = BgCard;
            pnlPlayersCard.Dock = DockStyle.Fill;
            pnlPlayersCard.Padding = new Padding(14, 10, 14, 14);
            pnlPlayersCard.Controls.Add(dgvPlayers);
            pnlPlayersCard.Controls.Add(pnlPlayersDivider);
            pnlPlayersCard.Controls.Add(pnlPlayersHeader);

            pnlPlayersHeader.BackColor = BgCard;
            pnlPlayersHeader.Dock = DockStyle.Top;
            pnlPlayersHeader.Height = 34;
            pnlPlayersHeader.Padding = new Padding(0, 0, 0, 6);
            pnlPlayersHeader.Controls.Add(lblPlayersTitle);
            pnlPlayersHeader.Controls.Add(txtSearch);

            lblPlayersTitle.Dock = DockStyle.Fill;
            lblPlayersTitle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lblPlayersTitle.ForeColor = AccentGold;
            lblPlayersTitle.Text = "●  DANH SÁCH CƠ THỦ";
            lblPlayersTitle.TextAlign = ContentAlignment.MiddleLeft;

            txtSearch.Dock = DockStyle.Right;
            txtSearch.Width = 230;
            txtSearch.BackColor = BgInput;
            txtSearch.ForeColor = TextIvory;
            txtSearch.BorderStyle = BorderStyle.FixedSingle;
            txtSearch.PlaceholderText = "Tìm tên, SĐT, email...";
            txtSearch.TextChanged += TxtSearch_TextChanged;

            pnlPlayersDivider.BackColor = BorderFelt;
            pnlPlayersDivider.Dock = DockStyle.Top;
            pnlPlayersDivider.Height = 1;

            // dgvPlayers
            ConfigureGrid(dgvPlayers, altRowStyle, headerStyle, cellStyle);
            dgvPlayers.SelectionChanged += DgvPlayers_SelectionChanged;

            // gbTournaments
            gbTournaments.BackColor = BgCard;
            gbTournaments.Dock = DockStyle.Fill;
            gbTournaments.Padding = new Padding(14, 10, 14, 14);
            gbTournaments.Controls.Add(dgvTournaments);
            gbTournaments.Controls.Add(lblTotalTournaments);
            gbTournaments.Controls.Add(pnlTourDivider);
            gbTournaments.Controls.Add(lblTournamentsTitle);

            lblTournamentsTitle.Dock = DockStyle.Top;
            lblTournamentsTitle.Height = 28;
            lblTournamentsTitle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lblTournamentsTitle.ForeColor = AccentGold;
            lblTournamentsTitle.Text = "●  GIẢI ĐẤU ĐÃ & ĐANG THAM GIA";
            lblTournamentsTitle.TextAlign = ContentAlignment.MiddleLeft;

            pnlTourDivider.BackColor = BorderFelt;
            pnlTourDivider.Dock = DockStyle.Top;
            pnlTourDivider.Height = 1;

            lblTotalTournaments.BackColor = BgGridHead;
            lblTotalTournaments.Dock = DockStyle.Top;
            lblTotalTournaments.Height = 36;
            lblTotalTournaments.ForeColor = AccentGold;
            lblTotalTournaments.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblTotalTournaments.Padding = new Padding(10, 0, 10, 0);
            lblTotalTournaments.Text = "Tổng số giải đã tham gia: 0";
            lblTotalTournaments.TextAlign = ContentAlignment.MiddleLeft;

            // dgvTournaments
            ConfigureGrid(dgvTournaments, altRowStyle, headerStyle, cellStyle);

            // PlayerForm
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = BgFeltDark;
            ClientSize = new Size(1120, 620);
            MinimumSize = new Size(960, 520);
            Font = new Font("Segoe UI", 9.5F);
            ForeColor = TextIvory;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Pool Club • Quản lý Cơ thủ";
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
            pnlPlayersHeader.PerformLayout();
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
            ((System.ComponentModel.ISupportInitialize)dgvTournaments).EndInit();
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

        private static void ConfigureTextBox(TextBox txt, string placeholder)
        {
            txt.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txt.BackColor = BgInput;
            txt.ForeColor = TextIvory;
            txt.BorderStyle = BorderStyle.FixedSingle;
            txt.Margin = new Padding(3, 5, 16, 5);
            txt.PlaceholderText = placeholder;
        }

        private static void ConfigureComboBox(ComboBox cb, object[] items)
        {
            cb.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cb.BackColor = BgInput;
            cb.ForeColor = TextIvory;
            cb.FlatStyle = FlatStyle.Flat;
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.Margin = new Padding(3, 5, 3, 5);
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
            btn.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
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
            dgv.GridColor = BorderFelt;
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
        private Panel pnlPlayersCard;
        private Panel pnlPlayersHeader;
        private Panel pnlPlayersDivider;
        private Label lblPlayersTitle;
        private TextBox txtSearch;
        private DataGridView dgvPlayers;
        private Panel gbPlayerInfo;
        private Panel pnlInfoDivider;
        private Label lblInfoTitle;
        private TableLayoutPanel tlpInfo;
        private Label lblName;
        private TextBox txtFullName;
        private Label lblRank;
        private ComboBox cbRankLevel;
        private PictureBox picAvatar;
        private Label lblPhone;
        private TextBox txtPhone;
        private Label lblStatus;
        private ComboBox cbStatus;
        private Label lblEmail;
        private TextBox txtEmail;
        private Label lblAvatar;
        private TableLayoutPanel tlpAvatarPick;
        private Button btnChooseAvatar;
        private TextBox txtAvatarUrl;
        private FlowLayoutPanel flpButtons;
        private Button btnAdd;
        private Button btnUpdate;
        private Button btnDelete;
        private Button btnClear;
        private Panel gbTournaments;
        private Panel pnlTourDivider;
        private Label lblTournamentsTitle;
        private Label lblTotalTournaments;
        private DataGridView dgvTournaments;
    }
}