using System.Drawing;
using System.Windows.Forms;

namespace PoolTournament.Forms
{
    partial class StatisticsForm
    {
        private System.ComponentModel.IContainer? components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            SuspendLayout();

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(6, 13, 36);
            ClientSize = new Size(1240, 760);
            ForeColor = Color.FromArgb(240, 246, 255);
            MinimumSize = new Size(1020, 640);
            Name = "StatisticsForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "THỐNG KÊ GIẢI ĐẤU & CƠ THỦ - POOL TOURNAMENT";

            ResumeLayout(false);
        }

        #endregion
    }
}
