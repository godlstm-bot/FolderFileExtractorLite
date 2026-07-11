using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace FolderFileExtractor
{
    /// <summary>
    /// 작업 완료 결과 다이얼로그.
    /// 총/성공/실패/이름변경/작업시간을 표시하고,
    /// [상세 보기]로 실패 목록과 [폴더 열기]를 제공한다.
    /// </summary>
    public sealed class ResultDialog : Form
    {
        private readonly MoveResult _result;
        private readonly ListView _failList;
        private readonly Button _detailButton;
        private readonly Button _openFolderButton;
        private bool _expanded;

        public ResultDialog(MoveResult result)
        {
            _result = result;

            Text = "작업 완료";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 240);
            Font = new Font("Segoe UI", 9F);

            Label summary = new Label();
            summary.SetBounds(20, 16, 440, 130);
            summary.Text = string.Format(
                "총 파일:        {0:N0}개\n" +
                "이동 성공:    {1:N0}개\n" +
                "이동 실패:    {2:N0}개\n" +
                "이름 변경:    {3:N0}개\n" +
                "작업 시간:    {4:hh\\:mm\\:ss}{5}",
                result.Total, result.Succeeded, result.Failures.Count,
                result.RenamedCount, result.Elapsed,
                result.Cancelled ? "\n\n(사용자가 취소하여 일부만 이동됨)" : "");

            _detailButton = new Button();
            _detailButton.Text = "상세 보기";
            _detailButton.SetBounds(20, 160, 100, 30);
            _detailButton.Enabled = result.Failures.Count > 0;
            _detailButton.Click += OnDetailClick;

            Button okButton = new Button();
            okButton.Text = "확인";
            okButton.DialogResult = DialogResult.OK;
            okButton.SetBounds(360, 160, 100, 30);
            AcceptButton = okButton;

            _failList = new ListView();
            _failList.View = View.Details;
            _failList.FullRowSelect = true;
            _failList.SetBounds(20, 200, 440, 160);
            _failList.Columns.Add("이동 실패 파일", 250);
            _failList.Columns.Add("사유", 180);
            _failList.Visible = false;

            _openFolderButton = new Button();
            _openFolderButton.Text = "폴더 열기";
            _openFolderButton.SetBounds(20, 368, 100, 28);
            _openFolderButton.Visible = false;
            _openFolderButton.Click += OnOpenFolderClick;

            foreach (MoveFailure f in result.Failures)
            {
                ListViewItem item = new ListViewItem("❌ " + f.SourcePath);
                item.SubItems.Add(f.Reason);
                item.Tag = f.SourcePath;
                _failList.Items.Add(item);
            }

            Controls.Add(summary);
            Controls.Add(_detailButton);
            Controls.Add(okButton);
            Controls.Add(_failList);
            Controls.Add(_openFolderButton);
        }

        private void OnDetailClick(object sender, EventArgs e)
        {
            if (_expanded)
            {
                return;
            }
            _expanded = true;
            ClientSize = new Size(480, 410);
            _failList.Visible = true;
            _openFolderButton.Visible = true;
            _detailButton.Enabled = false;
        }

        private void OnOpenFolderClick(object sender, EventArgs e)
        {
            if (_failList.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, "목록에서 파일을 먼저 선택하세요.", "알림");
                return;
            }
            string path = (string)_failList.SelectedItems[0].Tag;
            string dir = Path.GetDirectoryName(path);
            try
            {
                if (File.Exists(path))
                {
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
                }
                else if (dir != null && Directory.Exists(dir))
                {
                    Process.Start("explorer.exe", "\"" + dir + "\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "폴더를 열 수 없습니다:\n" + ex.Message, "오류");
            }
        }
    }
}
