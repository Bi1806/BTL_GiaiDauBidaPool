using System.Globalization;
using System.Text;
using PoolTournament.Models;

namespace PoolTournament.Forms
{
    internal sealed class AddPlayersDialog : Form
    {
        private sealed class PlayerChoice
        {
            public PlayerModel Player { get; }

            public PlayerChoice(PlayerModel player) => Player = player;

            public override string ToString() =>
                $"{Player.FullName}  -  {Player.RankLevel}";
        }

        private readonly List<PlayerModel> _players;
        private readonly int _emptySlots;
        private readonly HashSet<Guid> _selectedIds = new();
        private readonly TextBox _txtSearch;
        private readonly CheckedListBox _lstPlayers;
        private readonly Label _lblSelection;
        private readonly Button _btnAdd;
        private List<PlayerModel> _filteredPlayers = new();
        private bool _updatingList;

        public List<PlayerModel> SelectedPlayers => _players
            .Where(player => _selectedIds.Contains(player.Id))
            .ToList();

        public AddPlayersDialog(List<PlayerModel> availablePlayers, int emptySlots)
        {
            _players = availablePlayers
                .GroupBy(player => player.Id)
                .Select(group => group.First())
                .ToList();
            _emptySlots = Math.Max(0, emptySlots);

            Text = "Thêm cơ thủ vào giải";
            BackColor = PoolTableTheme.FeltBg;
            ForeColor = PoolTableTheme.TextLight;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(580, 620);
            PoolTableTheme.ApplyDialogChrome(this);

            var header = new Label
            {
                Text = "THÊM CƠ THỦ VÀO GIẢI",
                ForeColor = PoolTableTheme.Gold,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 16)
            };
            Controls.Add(header);

            Controls.Add(new Label
            {
                Text = "Tìm theo họ tên hoặc hạng:",
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 54)
            });

            _txtSearch = new TextBox
            {
                Location = new Point(20, 78),
                Size = new Size(540, 30),
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.TextLight,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f),
                PlaceholderText = "Nhập tên hoặc hạng cơ thủ..."
            };
            _txtSearch.TextChanged += (s, e) => RefreshResults();
            Controls.Add(_txtSearch);

            _lstPlayers = new CheckedListBox
            {
                Location = new Point(20, 120),
                Size = new Size(540, 370),
                BackColor = PoolTableTheme.InputBg,
                ForeColor = PoolTableTheme.TextLight,
                BorderStyle = BorderStyle.FixedSingle,
                CheckOnClick = true,
                IntegralHeight = false,
                Font = new Font("Segoe UI", 9.5f)
            };
            _lstPlayers.ItemCheck += Player_ItemCheck;
            Controls.Add(_lstPlayers);

            _lblSelection = new Label
            {
                Location = new Point(20, 500),
                Size = new Size(540, 24),
                ForeColor = PoolTableTheme.TextMuted,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(_lblSelection);

            var btnSelectFiltered = PoolTableTheme.MakeBtn(
                "Chọn tất cả kết quả đang lọc", 250, 34, PoolTableTheme.CardBg, PoolTableTheme.TextLight);
            btnSelectFiltered.Location = new Point(20, 534);
            btnSelectFiltered.Click += (s, e) =>
            {
                foreach (var player in _filteredPlayers)
                    _selectedIds.Add(player.Id);
                RefreshResults();
            };
            Controls.Add(btnSelectFiltered);

            var btnClearSelection = PoolTableTheme.MakeBtn(
                "Bỏ chọn tất cả", 140, 34, PoolTableTheme.CardBg, PoolTableTheme.TextLight);
            btnClearSelection.Location = new Point(280, 534);
            btnClearSelection.Click += (s, e) =>
            {
                _selectedIds.Clear();
                RefreshResults();
            };
            Controls.Add(btnClearSelection);

            _btnAdd = PoolTableTheme.MakeBtn(
                "THÊM", 120, 36, PoolTableTheme.Gold, Color.Black);
            _btnAdd.Location = new Point(300, 574);
            _btnAdd.Enabled = false;
            _btnAdd.Click += (s, e) => DialogResult = DialogResult.OK;
            Controls.Add(_btnAdd);

            var btnCancel = PoolTableTheme.MakeBtn(
                "HỦY", 110, 36, PoolTableTheme.CardBg, PoolTableTheme.TextLight);
            btnCancel.Location = new Point(430, 574);
            btnCancel.DialogResult = DialogResult.Cancel;
            Controls.Add(btnCancel);

            AcceptButton = _btnAdd;
            CancelButton = btnCancel;

            RefreshResults();
        }

        private void Player_ItemCheck(object? sender, ItemCheckEventArgs e)
        {
            if (_updatingList || _lstPlayers.Items[e.Index] is not PlayerChoice choice) return;

            if (e.NewValue == CheckState.Checked)
                _selectedIds.Add(choice.Player.Id);
            else
                _selectedIds.Remove(choice.Player.Id);

            UpdateSelectionLabel();
        }

        private void RefreshResults()
        {
            string keyword = NormalizeForSearch(_txtSearch.Text.Trim());
            _filteredPlayers = _players
                .Where(player => keyword.Length == 0 ||
                    NormalizeForSearch(player.FullName).Contains(keyword, StringComparison.Ordinal) ||
                    NormalizeForSearch(player.RankLevel).Contains(keyword, StringComparison.Ordinal))
                .ToList();

            _updatingList = true;
            _lstPlayers.BeginUpdate();
            try
            {
                _lstPlayers.Items.Clear();
                foreach (var player in _filteredPlayers)
                {
                    _lstPlayers.Items.Add(
                        new PlayerChoice(player), _selectedIds.Contains(player.Id));
                }
            }
            finally
            {
                _lstPlayers.EndUpdate();
                _updatingList = false;
            }

            UpdateSelectionLabel();
        }

        private void UpdateSelectionLabel()
        {
            int remaining = Math.Max(0, _emptySlots - _selectedIds.Count);
            _lblSelection.Text = $"Đã chọn: {_selectedIds.Count} — còn trống {remaining} chỗ";
            _btnAdd.Enabled = _selectedIds.Count > 0;
        }

        private static string NormalizeForSearch(string value)
        {
            // Chuẩn hóa dấu tiếng Việt để tìm kiếm không phân biệt dấu.
            string normalized = value
                .Replace('đ', 'd')
                .Replace('Đ', 'D')
                .Normalize(NormalizationForm.FormD);

            return string.Concat(normalized.Where(character =>
                    CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
                .ToLowerInvariant();
        }
    }
}
