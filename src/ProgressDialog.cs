using System;
using System.Drawing;
using System.Windows.Forms;

namespace FolderFileExtractor
{
    /// <summary>
    /// 파일 이동 진행률 다이얼로그. 진행 바 + 현재 파일명 + 취소 버튼.
    /// </summary>
    public sealed class ProgressDialog : Form
    {
        private readonly ProgressBar _bar;
        private readonly Label _percentLabel;
        private readonly Label _fileLabel;
        private readonly Button _cancelButton;

        /// <summary>취소 버튼을 눌렀을 때 발생.</summary>
        public event Action CancelRequested;

        public ProgressDialog()
        {
            Text = "파일 이동 중";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ControlBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 140);
            Font = new Font("Segoe UI", 9F);

            _bar = new ProgressBar();
            _bar.SetBounds(16, 16, 388, 22);
            _bar.Minimum = 0;
            _bar.Maximum = 100;

            _percentLabel = new Label();
            _percentLabel.SetBounds(16, 44, 388, 18);
            _percentLabel.Text = "0%";

            _fileLabel = new Label();
            _fileLabel.SetBounds(16, 66, 388, 18);
            _fileLabel.AutoEllipsis = true;
            _fileLabel.Text = "";

            _cancelButton = new Button();
            _cancelButton.Text = "취소";
            _cancelButton.SetBounds(324, 96, 80, 28);
            _cancelButton.Click += OnCancelClick;

            Controls.Add(_bar);
            Controls.Add(_percentLabel);
            Controls.Add(_fileLabel);
            Controls.Add(_cancelButton);
        }

        private void OnCancelClick(object sender, EventArgs e)
        {
            _cancelButton.Enabled = false;
            _fileLabel.Text = "취소 중...";
            Action handler = CancelRequested;
            if (handler != null)
            {
                handler();
            }
        }

        /// <summary>UI 스레드에서 호출해야 한다.</summary>
        public void UpdateProgress(int done, int total, string currentFile)
        {
            int percent = total > 0 ? (int)((long)done * 100 / total) : 0;
            if (percent > 100)
            {
                percent = 100;
            }
            _bar.Value = percent;
            _percentLabel.Text = string.Format(
                "{0}% ({1:N0} / {2:N0})", percent, done, total);
            _fileLabel.Text = "현재 이동: " + currentFile;
        }
    }
}
