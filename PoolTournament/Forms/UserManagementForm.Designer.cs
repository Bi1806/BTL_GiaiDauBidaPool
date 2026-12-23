using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace PoolTournament.Forms
{
    public partial class UserManagementForm
    {
        private IContainer? components = null;

        // Layout chính
        private TableLayoutPanel tlpRoot = null!;

        // Header
        private TableLayoutPanel tlpHeader = null!;
        private Panel pnlHeaderIcon = null!;
        private TableLayoutPanel tlpHeaderText = null!;
        private Label lblTitle = null!;
        private Label lblSubTitle = null!;
        private Button btnReload = null!;

        // Hàng KPI
        private TableLayoutPanel tlpKpi = null!;
        private Panel pnlKpiTotal = null!;
        private Panel pnlKpiPending = null!;
        private Panel pnlKpiActive = null!;
        private Panel pnlKpiLocked = null!;

        // Thanh tìm kiếm & bộ lọc
        private Panel pnlFilterCard = null!;
        private FlowLayoutPanel flpFilters = null!;
        private Panel pnlSearchBox = null!;
        private TextBox txtSearch = null!;
        private Label lblRoleFilter = null!;
        private ComboBox cboRoleFilter = null!;
        private Label lblStatusFilter = null!;
        private ComboBox cboStatusFilter = null!;

        // Bảng dữ liệu
        private Panel pnlGridCard = null!;
        private DataGridView dgvUsers = null!;
        private DataGridViewTextBoxColumn colFullName = null!;
        private DataGridViewTextBoxColumn colUsername = null!;
        private DataGridViewTextBoxColumn colEmail = null!;
        private DataGridViewTextBoxColumn colRole = null!;
        private DataGridViewTextBoxColumn colStatus = null!;
        private DataGridViewTextBoxColumn colMustChange = null!;
        private DataGridViewTextBoxColumn colCreated = null!;

        // Thanh thao tác đáy
        private Panel pnlBottomCard = null!;
        private TableLayoutPanel tlpBottom = null!;
        private Label lblSelectionInfo = null!;
        private FlowLayoutPanel flpActions = null!;
        private Button btnApprove = null!;
        private Button btnReject = null!;
        private Button btnToggleLock = null!;
        private Panel pnlDivider = null!;
        private ComboBox cboAssignRole = null!;
        private Button btnChangeRole = null!;
        private Button btnResetPassword = null!;
        private Label lblStatusFooter = null!;

        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null)
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            DataGridViewCellStyle headerStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle cellStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle altCellStyle = new DataGridViewCellStyle();
            DataGridViewCellStyle centerStyle = new DataGridViewCellStyle();

            tlpRoot = new TableLayoutPanel();
            tlpHeader = new TableLayoutPanel();
            pnlHeaderIcon = new Panel();
            tlpHeaderText = new TableLayoutPanel();
            lblTitle = new Label();
            lblSubTitle = new Label();
            btnReload = new Button();

            tlpKpi = new TableLayoutPanel();
            pnlKpiTotal = new Panel();
            pnlKpiPending = new Panel();
            pnlKpiActive = new Panel();
            pnlKpiLocked = new Panel();

            pnlFilterCard = new Panel();
            flpFilters = new FlowLayoutPanel();
            pnlSearchBox = new Panel();
            txtSearch = new TextBox();
            lblRoleFilter = new Label();
            cboRoleFilter = new ComboBox();
            lblStatusFilter = new Label();
            cboStatusFilter = new ComboBox();

            pnlGridCard = new Panel();
            dgvUsers = new DataGridView();
            colFullName = new DataGridViewTextBoxColumn();
            colUsername = new DataGridViewTextBoxColumn();
            colEmail = new DataGridViewTextBoxColumn();
            colRole = new DataGridViewTextBoxColumn();
            colStatus = new DataGridViewTextBoxColumn();
            colMustChange = new DataGridViewTextBoxColumn();
            colCreated = new DataGridViewTextBoxColumn();

            pnlBottomCard = new Panel();
            tlpBottom = new TableLayoutPanel();
            lblSelectionInfo = new Label();
            flpActions = new FlowLayoutPanel();
            btnApprove = new Button();
            btnReject = new Button();
            btnToggleLock = new Button();
            pnlDivider = new Panel();
            cboAssignRole = new ComboBox();
            btnChangeRole = new Button();
            btnResetPassword = new Button();
            lblStatusFooter = new Label();

            tlpRoot.SuspendLayout();
            tlpHeader.SuspendLayout();
            tlpHeaderText.SuspendLayout();
            tlpKpi.SuspendLayout();
            pnlFilterCard.SuspendLayout();
            flpFilters.SuspendLayout();
            pnlSearchBox.SuspendLayout();
            pnlGridCard.SuspendLayout();
            ((ISupportInitialize)dgvUsers).BeginInit();
            pnlBottomCard.SuspendLayout();
            tlpBottom.SuspendLayout();
            flpActions.SuspendLayout();
            SuspendLayout();

            // 
            // tlpRoot
            // 
            tlpRoot.BackColor = Color.FromArgb(8, 16, 36);
            tlpRoot.ColumnCount = 1;
            tlpRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpRoot.Controls.Add(tlpHeader, 0, 0);
            tlpRoot.Controls.Add(tlpKpi, 0, 1);
            tlpRoot.Controls.Add(pnlFilterCard, 0, 2);
            tlpRoot.Controls.Add(pnlGridCard, 0, 3);
            tlpRoot.Controls.Add(pnlBottomCard, 0, 4);
            tlpRoot.Dock = DockStyle.Fill;
            tlpRoot.Location = new Point(0, 0);
            tlpRoot.Name = "tlpRoot";
            tlpRoot.Padding = new Padding(20, 14, 20, 12);
            tlpRoot.RowCount = 5;
            tlpRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 118F));
            tlpRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpRoot.Size = new Size(1280, 720);
            tlpRoot.TabIndex = 0;

            // 
            // tlpHeader
            // 
            tlpHeader.AutoSize = true;
            tlpHeader.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tlpHeader.BackColor = Color.FromArgb(8, 16, 36);
            tlpHeader.ColumnCount = 3;
            tlpHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48F));
            tlpHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpHeader.Controls.Add(pnlHeaderIcon, 0, 0);
            tlpHeader.Controls.Add(tlpHeaderText, 1, 0);
            tlpHeader.Controls.Add(btnReload, 2, 0);
            tlpHeader.Dock = DockStyle.Fill;
            tlpHeader.Location = new Point(20, 14);
            tlpHeader.Margin = new Padding(0, 0, 0, 12);
            tlpHeader.Name = "tlpHeader";
            tlpHeader.RowCount = 1;
            tlpHeader.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpHeader.Size = new Size(1240, 52);
            tlpHeader.TabIndex = 0;

            // 
            // pnlHeaderIcon
            // 
            pnlHeaderIcon.BackColor = Color.FromArgb(8, 16, 36);
            pnlHeaderIcon.Dock = DockStyle.Fill;
            pnlHeaderIcon.Location = new Point(0, 0);
            pnlHeaderIcon.Margin = new Padding(0, 0, 8, 0);
            pnlHeaderIcon.MinimumSize = new Size(40, 42);
            pnlHeaderIcon.Name = "pnlHeaderIcon";
            pnlHeaderIcon.Size = new Size(40, 52);
            pnlHeaderIcon.TabIndex = 0;

            // 
            // tlpHeaderText
            // 
            tlpHeaderText.AutoSize = true;
            tlpHeaderText.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tlpHeaderText.BackColor = Color.FromArgb(8, 16, 36);
            tlpHeaderText.ColumnCount = 1;
            tlpHeaderText.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpHeaderText.Controls.Add(lblTitle, 0, 0);
            tlpHeaderText.Controls.Add(lblSubTitle, 0, 1);
            tlpHeaderText.Dock = DockStyle.Fill;
            tlpHeaderText.Location = new Point(48, 0);
            tlpHeaderText.Margin = new Padding(0);
            tlpHeaderText.Name = "tlpHeaderText";
            tlpHeaderText.RowCount = 2;
            tlpHeaderText.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpHeaderText.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpHeaderText.Size = new Size(1068, 52);
            tlpHeaderText.TabIndex = 1;

            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Segoe UI", 14.5F, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(245, 194, 66);
            lblTitle.Location = new Point(0, 0);
            lblTitle.Margin = new Padding(0, 0, 0, 2);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(390, 28);
            lblTitle.TabIndex = 0;
            lblTitle.Text = "QUẢN LÝ NGƯỜI DÙNG & PHÂN QUYỀN";
            lblTitle.UseMnemonic = false;

            // 
            // lblSubTitle
            // 
            lblSubTitle.AutoSize = true;
            lblSubTitle.Font = new Font("Segoe UI", 9.2F);
            lblSubTitle.ForeColor = Color.FromArgb(148, 163, 184);
            lblSubTitle.Location = new Point(0, 30);
            lblSubTitle.Margin = new Padding(0);
            lblSubTitle.Name = "lblSubTitle";
            lblSubTitle.Size = new Size(540, 17);
            lblSubTitle.TabIndex = 1;
            lblSubTitle.Text = "Duyệt tài khoản Trọng tài, khóa/mở khóa tài khoản, phân quyền vai trò và đặt lại mật khẩu";
            lblSubTitle.UseMnemonic = false;

            // 
            // btnReload
            // 
            btnReload.Anchor = AnchorStyles.Right;
            btnReload.BackColor = Color.FromArgb(26, 48, 92);
            btnReload.Cursor = Cursors.Hand;
            btnReload.FlatAppearance.BorderSize = 0;
            btnReload.FlatStyle = FlatStyle.Flat;
            btnReload.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            btnReload.ForeColor = Color.White;
            btnReload.Location = new Point(1126, 8);
            btnReload.Margin = new Padding(10, 4, 0, 4);
            btnReload.Name = "btnReload";
            btnReload.Size = new Size(114, 36);
            btnReload.TabIndex = 2;
            btnReload.Text = "↻  Tải lại";
            btnReload.UseMnemonic = false;
            btnReload.UseVisualStyleBackColor = false;

            // 
            // tlpKpi
            // 
            tlpKpi.BackColor = Color.FromArgb(8, 16, 36);
            tlpKpi.ColumnCount = 4;
            tlpKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tlpKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tlpKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tlpKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tlpKpi.Controls.Add(pnlKpiTotal, 0, 0);
            tlpKpi.Controls.Add(pnlKpiPending, 1, 0);
            tlpKpi.Controls.Add(pnlKpiActive, 2, 0);
            tlpKpi.Controls.Add(pnlKpiLocked, 3, 0);
            tlpKpi.Dock = DockStyle.Fill;
            tlpKpi.Location = new Point(20, 78);
            tlpKpi.Margin = new Padding(0, 0, 0, 12);
            tlpKpi.Name = "tlpKpi";
            tlpKpi.RowCount = 1;
            tlpKpi.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpKpi.Size = new Size(1240, 106);
            tlpKpi.TabIndex = 1;

            // 
            // pnlKpiTotal
            // 
            pnlKpiTotal.BackColor = Color.FromArgb(14, 29, 59);
            pnlKpiTotal.Cursor = Cursors.Hand;
            pnlKpiTotal.Dock = DockStyle.Fill;
            pnlKpiTotal.Location = new Point(0, 0);
            pnlKpiTotal.Margin = new Padding(0, 0, 10, 0);
            pnlKpiTotal.Name = "pnlKpiTotal";
            pnlKpiTotal.Size = new Size(300, 106);
            pnlKpiTotal.TabIndex = 0;

            // 
            // pnlKpiPending
            // 
            pnlKpiPending.BackColor = Color.FromArgb(14, 29, 59);
            pnlKpiPending.Cursor = Cursors.Hand;
            pnlKpiPending.Dock = DockStyle.Fill;
            pnlKpiPending.Location = new Point(310, 0);
            pnlKpiPending.Margin = new Padding(0, 0, 10, 0);
            pnlKpiPending.Name = "pnlKpiPending";
            pnlKpiPending.Size = new Size(300, 106);
            pnlKpiPending.TabIndex = 1;

            // 
            // pnlKpiActive
            // 
            pnlKpiActive.BackColor = Color.FromArgb(14, 29, 59);
            pnlKpiActive.Cursor = Cursors.Hand;
            pnlKpiActive.Dock = DockStyle.Fill;
            pnlKpiActive.Location = new Point(620, 0);
            pnlKpiActive.Margin = new Padding(0, 0, 10, 0);
            pnlKpiActive.Name = "pnlKpiActive";
            pnlKpiActive.Size = new Size(300, 106);
            pnlKpiActive.TabIndex = 2;

            // 
            // pnlKpiLocked
            // 
            pnlKpiLocked.BackColor = Color.FromArgb(14, 29, 59);
            pnlKpiLocked.Cursor = Cursors.Hand;
            pnlKpiLocked.Dock = DockStyle.Fill;
            pnlKpiLocked.Location = new Point(930, 0);
            pnlKpiLocked.Margin = new Padding(0);
            pnlKpiLocked.Name = "pnlKpiLocked";
            pnlKpiLocked.Size = new Size(310, 106);
            pnlKpiLocked.TabIndex = 3;

            // 
            // pnlFilterCard
            // 
            pnlFilterCard.AutoSize = true;
            pnlFilterCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            pnlFilterCard.BackColor = Color.FromArgb(14, 29, 59);
            pnlFilterCard.Controls.Add(flpFilters);
            pnlFilterCard.Dock = DockStyle.Fill;
            pnlFilterCard.Location = new Point(20, 196);
            pnlFilterCard.Margin = new Padding(0, 0, 0, 12);
            pnlFilterCard.Name = "pnlFilterCard";
            pnlFilterCard.Padding = new Padding(14, 10, 14, 10);
            pnlFilterCard.Size = new Size(1240, 56);
            pnlFilterCard.TabIndex = 2;

            // 
            // flpFilters
            // 
            flpFilters.AutoSize = true;
            flpFilters.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flpFilters.BackColor = Color.FromArgb(14, 29, 59);
            flpFilters.Controls.Add(pnlSearchBox);
            flpFilters.Controls.Add(lblRoleFilter);
            flpFilters.Controls.Add(cboRoleFilter);
            flpFilters.Controls.Add(lblStatusFilter);
            flpFilters.Controls.Add(cboStatusFilter);
            flpFilters.Dock = DockStyle.Fill;
            flpFilters.Location = new Point(14, 10);
            flpFilters.Margin = new Padding(0);
            flpFilters.Name = "flpFilters";
            flpFilters.Size = new Size(1212, 36);
            flpFilters.TabIndex = 0;

            // 
            // pnlSearchBox
            // 
            pnlSearchBox.BackColor = Color.FromArgb(10, 21, 44);
            pnlSearchBox.Controls.Add(txtSearch);
            pnlSearchBox.Cursor = Cursors.IBeam;
            pnlSearchBox.Location = new Point(0, 0);
            pnlSearchBox.Margin = new Padding(0, 0, 18, 0);
            pnlSearchBox.Name = "pnlSearchBox";
            pnlSearchBox.Size = new Size(350, 36);
            pnlSearchBox.TabIndex = 0;

            // 
            // txtSearch
            // 
            txtSearch.BackColor = Color.FromArgb(10, 21, 44);
            txtSearch.BorderStyle = BorderStyle.None;
            txtSearch.Font = new Font("Segoe UI", 9.5F);
            txtSearch.ForeColor = Color.FromArgb(241, 245, 249);
            txtSearch.Location = new Point(30, 9);
            txtSearch.Name = "txtSearch";
            txtSearch.PlaceholderText = "Tìm họ tên, username hoặc Gmail...";
            txtSearch.Size = new Size(308, 17);
            txtSearch.TabIndex = 0;

            // 
            // lblRoleFilter
            // 
            lblRoleFilter.AutoSize = true;
            lblRoleFilter.BackColor = Color.FromArgb(14, 29, 59);
            lblRoleFilter.Font = new Font("Segoe UI Semibold", 9F);
            lblRoleFilter.ForeColor = Color.FromArgb(148, 163, 184);
            lblRoleFilter.Location = new Point(368, 9);
            lblRoleFilter.Margin = new Padding(0, 9, 8, 0);
            lblRoleFilter.Name = "lblRoleFilter";
            lblRoleFilter.Size = new Size(47, 15);
            lblRoleFilter.TabIndex = 1;
            lblRoleFilter.Text = "Vai trò:";

            // 
            // cboRoleFilter
            // 
            cboRoleFilter.BackColor = Color.FromArgb(10, 21, 44);
            cboRoleFilter.Cursor = Cursors.Hand;
            cboRoleFilter.DrawMode = DrawMode.OwnerDrawFixed;
            cboRoleFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cboRoleFilter.FlatStyle = FlatStyle.Flat;
            cboRoleFilter.Font = new Font("Segoe UI", 9.3F);
            cboRoleFilter.ForeColor = Color.FromArgb(241, 245, 249);
            cboRoleFilter.ItemHeight = 30;
            cboRoleFilter.Location = new Point(423, 0);
            cboRoleFilter.Margin = new Padding(0, 0, 18, 0);
            cboRoleFilter.Name = "cboRoleFilter";
            cboRoleFilter.Size = new Size(165, 36);
            cboRoleFilter.TabIndex = 2;

            // 
            // lblStatusFilter
            // 
            lblStatusFilter.AutoSize = true;
            lblStatusFilter.BackColor = Color.FromArgb(14, 29, 59);
            lblStatusFilter.Font = new Font("Segoe UI Semibold", 9F);
            lblStatusFilter.ForeColor = Color.FromArgb(148, 163, 184);
            lblStatusFilter.Location = new Point(606, 9);
            lblStatusFilter.Margin = new Padding(0, 9, 8, 0);
            lblStatusFilter.Name = "lblStatusFilter";
            lblStatusFilter.Size = new Size(68, 15);
            lblStatusFilter.TabIndex = 3;
            lblStatusFilter.Text = "Trạng thái:";

            // 
            // cboStatusFilter
            // 
            cboStatusFilter.BackColor = Color.FromArgb(10, 21, 44);
            cboStatusFilter.Cursor = Cursors.Hand;
            cboStatusFilter.DrawMode = DrawMode.OwnerDrawFixed;
            cboStatusFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cboStatusFilter.FlatStyle = FlatStyle.Flat;
            cboStatusFilter.Font = new Font("Segoe UI", 9.3F);
            cboStatusFilter.ForeColor = Color.FromArgb(241, 245, 249);
            cboStatusFilter.ItemHeight = 30;
            cboStatusFilter.Location = new Point(682, 0);
            cboStatusFilter.Margin = new Padding(0);
            cboStatusFilter.Name = "cboStatusFilter";
            cboStatusFilter.Size = new Size(172, 36);
            cboStatusFilter.TabIndex = 4;

            // 
            // pnlGridCard
            // 
            pnlGridCard.BackColor = Color.FromArgb(14, 29, 59);
            pnlGridCard.Controls.Add(dgvUsers);
            pnlGridCard.Dock = DockStyle.Fill;
            pnlGridCard.Location = new Point(20, 264);
            pnlGridCard.Margin = new Padding(0, 0, 0, 12);
            pnlGridCard.Name = "pnlGridCard";
            pnlGridCard.Padding = new Padding(2);
            pnlGridCard.Size = new Size(1240, 316);
            pnlGridCard.TabIndex = 3;

            // 
            // dgvUsers
            // 
            dgvUsers.AllowUserToAddRows = false;
            dgvUsers.AllowUserToDeleteRows = false;
            dgvUsers.AllowUserToResizeRows = false;
            altCellStyle.BackColor = Color.FromArgb(11, 24, 50);
            altCellStyle.Font = new Font("Segoe UI", 9.2F);
            altCellStyle.ForeColor = Color.FromArgb(241, 245, 249);
            altCellStyle.Padding = new Padding(10, 0, 8, 0);
            altCellStyle.SelectionBackColor = Color.FromArgb(30, 64, 130);
            altCellStyle.SelectionForeColor = Color.White;
            dgvUsers.AlternatingRowsDefaultCellStyle = altCellStyle;
            dgvUsers.AutoGenerateColumns = false;
            dgvUsers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvUsers.BackgroundColor = Color.FromArgb(14, 29, 59);
            dgvUsers.BorderStyle = BorderStyle.None;
            dgvUsers.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgvUsers.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            headerStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            headerStyle.BackColor = Color.FromArgb(18, 36, 72);
            headerStyle.Font = new Font("Segoe UI Semibold", 9.2F, FontStyle.Bold);
            headerStyle.ForeColor = Color.FromArgb(203, 213, 225);
            headerStyle.Padding = new Padding(10, 0, 8, 0);
            headerStyle.SelectionBackColor = Color.FromArgb(18, 36, 72);
            headerStyle.SelectionForeColor = Color.FromArgb(203, 213, 225);
            dgvUsers.ColumnHeadersDefaultCellStyle = headerStyle;
            dgvUsers.ColumnHeadersHeight = 42;
            dgvUsers.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgvUsers.Columns.AddRange(new DataGridViewColumn[]
            {
                colFullName,
                colUsername,
                colEmail,
                colRole,
                colStatus,
                colMustChange,
                colCreated
            });
            cellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            cellStyle.BackColor = Color.FromArgb(14, 29, 59);
            cellStyle.Font = new Font("Segoe UI", 9.2F);
            cellStyle.ForeColor = Color.FromArgb(241, 245, 249);
            cellStyle.Padding = new Padding(10, 0, 8, 0);
            cellStyle.SelectionBackColor = Color.FromArgb(30, 64, 130);
            cellStyle.SelectionForeColor = Color.White;
            dgvUsers.DefaultCellStyle = cellStyle;
            dgvUsers.Dock = DockStyle.Fill;
            dgvUsers.EnableHeadersVisualStyles = false;
            dgvUsers.GridColor = Color.FromArgb(24, 44, 84);
            dgvUsers.Location = new Point(2, 2);
            dgvUsers.MultiSelect = false;
            dgvUsers.Name = "dgvUsers";
            dgvUsers.ReadOnly = true;
            dgvUsers.RowHeadersVisible = false;
            dgvUsers.RowTemplate.Height = 38;
            dgvUsers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvUsers.Size = new Size(1236, 312);
            dgvUsers.TabIndex = 0;

            centerStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            // 
            // colFullName
            // 
            colFullName.DataPropertyName = "FullName";
            colFullName.FillWeight = 145F;
            colFullName.HeaderText = "Họ và tên";
            colFullName.Name = "FullName";
            colFullName.ReadOnly = true;

            // 
            // colUsername
            // 
            colUsername.DataPropertyName = "Username";
            colUsername.FillWeight = 135F;
            colUsername.HeaderText = "Tên đăng nhập";
            colUsername.Name = "Username";
            colUsername.ReadOnly = true;

            // 
            // colEmail
            // 
            colEmail.DataPropertyName = "Email";
            colEmail.FillWeight = 165F;
            colEmail.HeaderText = "Email";
            colEmail.Name = "Email";
            colEmail.ReadOnly = true;

            // 
            // colRole
            // 
            colRole.DataPropertyName = "RoleDisplay";
            colRole.DefaultCellStyle = centerStyle;
            colRole.FillWeight = 85F;
            colRole.HeaderText = "Vai trò";
            colRole.Name = "RoleDisplay";
            colRole.ReadOnly = true;

            // 
            // colStatus
            // 
            colStatus.DataPropertyName = "StatusDisplay";
            colStatus.DefaultCellStyle = centerStyle;
            colStatus.FillWeight = 90F;
            colStatus.HeaderText = "Trạng thái";
            colStatus.Name = "StatusDisplay";
            colStatus.ReadOnly = true;

            // 
            // colMustChange
            // 
            colMustChange.DataPropertyName = "MustChangeText";
            colMustChange.DefaultCellStyle = centerStyle;
            colMustChange.FillWeight = 82F;
            colMustChange.HeaderText = "Đổi MK lần đầu";
            colMustChange.Name = "MustChangeText";
            colMustChange.ReadOnly = true;

            // 
            // colCreated
            // 
            colCreated.DataPropertyName = "CreatedText";
            colCreated.DefaultCellStyle = centerStyle;
            colCreated.FillWeight = 100F;
            colCreated.HeaderText = "Ngày tạo";
            colCreated.Name = "CreatedText";
            colCreated.ReadOnly = true;

            // 
            // pnlBottomCard
            // 
            pnlBottomCard.AutoSize = true;
            pnlBottomCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            pnlBottomCard.BackColor = Color.FromArgb(14, 29, 59);
            pnlBottomCard.Controls.Add(tlpBottom);
            pnlBottomCard.Dock = DockStyle.Fill;
            pnlBottomCard.Location = new Point(20, 592);
            pnlBottomCard.Margin = new Padding(0);
            pnlBottomCard.Name = "pnlBottomCard";
            pnlBottomCard.Padding = new Padding(16, 12, 16, 12);
            pnlBottomCard.Size = new Size(1240, 116);
            pnlBottomCard.TabIndex = 4;

            // 
            // tlpBottom
            // 
            tlpBottom.AutoSize = true;
            tlpBottom.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tlpBottom.BackColor = Color.FromArgb(14, 29, 59);
            tlpBottom.ColumnCount = 1;
            tlpBottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpBottom.Controls.Add(lblSelectionInfo, 0, 0);
            tlpBottom.Controls.Add(flpActions, 0, 1);
            tlpBottom.Controls.Add(lblStatusFooter, 0, 2);
            tlpBottom.Dock = DockStyle.Fill;
            tlpBottom.Location = new Point(16, 12);
            tlpBottom.Margin = new Padding(0);
            tlpBottom.Name = "tlpBottom";
            tlpBottom.RowCount = 3;
            tlpBottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpBottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpBottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpBottom.Size = new Size(1208, 92);
            tlpBottom.TabIndex = 0;

            // 
            // lblSelectionInfo
            // 
            lblSelectionInfo.AutoSize = true;
            lblSelectionInfo.BackColor = Color.FromArgb(14, 29, 59);
            lblSelectionInfo.Font = new Font("Segoe UI Semibold", 9.5F);
            lblSelectionInfo.ForeColor = Color.FromArgb(245, 194, 66);
            lblSelectionInfo.Location = new Point(0, 0);
            lblSelectionInfo.Margin = new Padding(0, 0, 0, 10);
            lblSelectionInfo.Name = "lblSelectionInfo";
            lblSelectionInfo.Size = new Size(375, 17);
            lblSelectionInfo.TabIndex = 0;
            lblSelectionInfo.Text = "Chọn một tài khoản trong bảng để thực hiện thao tác quản trị.";
            lblSelectionInfo.UseMnemonic = false;

            // 
            // flpActions
            // 
            flpActions.AutoSize = true;
            flpActions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flpActions.BackColor = Color.FromArgb(14, 29, 59);
            flpActions.Controls.Add(btnApprove);
            flpActions.Controls.Add(btnReject);
            flpActions.Controls.Add(btnToggleLock);
            flpActions.Controls.Add(pnlDivider);
            flpActions.Controls.Add(cboAssignRole);
            flpActions.Controls.Add(btnChangeRole);
            flpActions.Controls.Add(btnResetPassword);
            flpActions.Dock = DockStyle.Fill;
            flpActions.Location = new Point(0, 27);
            flpActions.Margin = new Padding(0, 0, 0, 8);
            flpActions.Name = "flpActions";
            flpActions.Size = new Size(1208, 40);
            flpActions.TabIndex = 1;

            // 
            // btnApprove
            // 
            btnApprove.BackColor = Color.FromArgb(16, 185, 129);
            btnApprove.Cursor = Cursors.Hand;
            btnApprove.FlatAppearance.BorderSize = 0;
            btnApprove.FlatStyle = FlatStyle.Flat;
            btnApprove.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            btnApprove.ForeColor = Color.White;
            btnApprove.Location = new Point(0, 0);
            btnApprove.Margin = new Padding(0, 0, 8, 2);
            btnApprove.Name = "btnApprove";
            btnApprove.Size = new Size(104, 36);
            btnApprove.TabIndex = 0;
            btnApprove.Text = "✓  Duyệt";
            btnApprove.UseMnemonic = false;
            btnApprove.UseVisualStyleBackColor = false;

            // 
            // btnReject
            // 
            btnReject.BackColor = Color.FromArgb(220, 53, 69);
            btnReject.Cursor = Cursors.Hand;
            btnReject.FlatAppearance.BorderSize = 0;
            btnReject.FlatStyle = FlatStyle.Flat;
            btnReject.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            btnReject.ForeColor = Color.White;
            btnReject.Location = new Point(112, 0);
            btnReject.Margin = new Padding(0, 0, 8, 2);
            btnReject.Name = "btnReject";
            btnReject.Size = new Size(112, 36);
            btnReject.TabIndex = 1;
            btnReject.Text = "✕  Từ chối";
            btnReject.UseMnemonic = false;
            btnReject.UseVisualStyleBackColor = false;

            // 
            // btnToggleLock
            // 
            btnToggleLock.BackColor = Color.FromArgb(245, 158, 11);
            btnToggleLock.Cursor = Cursors.Hand;
            btnToggleLock.FlatAppearance.BorderSize = 0;
            btnToggleLock.FlatStyle = FlatStyle.Flat;
            btnToggleLock.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            btnToggleLock.ForeColor = Color.FromArgb(15, 23, 42);
            btnToggleLock.Location = new Point(232, 0);
            btnToggleLock.Margin = new Padding(0, 0, 12, 2);
            btnToggleLock.Name = "btnToggleLock";
            btnToggleLock.Size = new Size(138, 36);
            btnToggleLock.TabIndex = 2;
            btnToggleLock.Text = "Khóa tài khoản";
            btnToggleLock.UseMnemonic = false;
            btnToggleLock.UseVisualStyleBackColor = false;

            // 
            // pnlDivider
            // 
            pnlDivider.BackColor = Color.FromArgb(31, 54, 100);
            pnlDivider.Location = new Point(382, 6);
            pnlDivider.Margin = new Padding(0, 6, 14, 2);
            pnlDivider.Name = "pnlDivider";
            pnlDivider.Size = new Size(1, 24);
            pnlDivider.TabIndex = 3;

            // 
            // cboAssignRole
            // 
            cboAssignRole.BackColor = Color.FromArgb(10, 21, 44);
            cboAssignRole.Cursor = Cursors.Hand;
            cboAssignRole.DrawMode = DrawMode.OwnerDrawFixed;
            cboAssignRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cboAssignRole.FlatStyle = FlatStyle.Flat;
            cboAssignRole.Font = new Font("Segoe UI", 9.3F);
            cboAssignRole.ForeColor = Color.FromArgb(241, 245, 249);
            cboAssignRole.ItemHeight = 30;
            cboAssignRole.Location = new Point(397, 0);
            cboAssignRole.Margin = new Padding(0, 0, 8, 2);
            cboAssignRole.Name = "cboAssignRole";
            cboAssignRole.Size = new Size(156, 36);
            cboAssignRole.TabIndex = 4;

            // 
            // btnChangeRole
            // 
            btnChangeRole.BackColor = Color.FromArgb(59, 130, 246);
            btnChangeRole.Cursor = Cursors.Hand;
            btnChangeRole.FlatAppearance.BorderSize = 0;
            btnChangeRole.FlatStyle = FlatStyle.Flat;
            btnChangeRole.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            btnChangeRole.ForeColor = Color.White;
            btnChangeRole.Location = new Point(561, 0);
            btnChangeRole.Margin = new Padding(0, 0, 8, 2);
            btnChangeRole.Name = "btnChangeRole";
            btnChangeRole.Size = new Size(118, 36);
            btnChangeRole.TabIndex = 5;
            btnChangeRole.Text = "Đổi vai trò";
            btnChangeRole.UseMnemonic = false;
            btnChangeRole.UseVisualStyleBackColor = false;

            // 
            // btnResetPassword
            // 
            btnResetPassword.BackColor = Color.FromArgb(26, 48, 92);
            btnResetPassword.Cursor = Cursors.Hand;
            btnResetPassword.FlatAppearance.BorderSize = 0;
            btnResetPassword.FlatStyle = FlatStyle.Flat;
            btnResetPassword.Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold);
            btnResetPassword.ForeColor = Color.White;
            btnResetPassword.Location = new Point(687, 0);
            btnResetPassword.Margin = new Padding(0, 0, 0, 2);
            btnResetPassword.Name = "btnResetPassword";
            btnResetPassword.Size = new Size(154, 36);
            btnResetPassword.TabIndex = 6;
            btnResetPassword.Text = "Đặt lại mật khẩu";
            btnResetPassword.UseMnemonic = false;
            btnResetPassword.UseVisualStyleBackColor = false;

            // 
            // lblStatusFooter
            // 
            lblStatusFooter.AutoSize = true;
            lblStatusFooter.BackColor = Color.FromArgb(14, 29, 59);
            lblStatusFooter.Font = new Font("Segoe UI", 8.8F);
            lblStatusFooter.ForeColor = Color.FromArgb(148, 163, 184);
            lblStatusFooter.Location = new Point(0, 75);
            lblStatusFooter.Margin = new Padding(0);
            lblStatusFooter.Name = "lblStatusFooter";
            lblStatusFooter.Padding = new Padding(0, 2, 0, 2);
            lblStatusFooter.Size = new Size(200, 17);
            lblStatusFooter.TabIndex = 2;
            lblStatusFooter.Text = "Đang tải danh sách tài khoản...";
            lblStatusFooter.UseMnemonic = false;

            // 
            // UserManagementForm
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Color.FromArgb(8, 16, 36);
            ClientSize = new Size(1280, 720);
            Controls.Add(tlpRoot);
            Font = new Font("Segoe UI", 9.5F);
            ForeColor = Color.FromArgb(241, 245, 249);
            MinimumSize = new Size(980, 620);
            Name = "UserManagementForm";
            Text = "Quản lý Người dùng & Phân quyền";

            tlpRoot.ResumeLayout(false);
            tlpRoot.PerformLayout();
            tlpHeader.ResumeLayout(false);
            tlpHeader.PerformLayout();
            tlpHeaderText.ResumeLayout(false);
            tlpHeaderText.PerformLayout();
            tlpKpi.ResumeLayout(false);
            pnlFilterCard.ResumeLayout(false);
            pnlFilterCard.PerformLayout();
            flpFilters.ResumeLayout(false);
            flpFilters.PerformLayout();
            pnlSearchBox.ResumeLayout(false);
            pnlSearchBox.PerformLayout();
            pnlGridCard.ResumeLayout(false);
            ((ISupportInitialize)dgvUsers).EndInit();
            pnlBottomCard.ResumeLayout(false);
            pnlBottomCard.PerformLayout();
            tlpBottom.ResumeLayout(false);
            tlpBottom.PerformLayout();
            flpActions.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion
    }
}