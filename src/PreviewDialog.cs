using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FolderFileExtractor
{
    /// <summary>
    /// 이동 전 미리보기 다이얼로그.
    /// 선택 폴더 / 발견 파일 / 충돌 예상 / 이동 위치를 보여주고
    /// [실행]을 눌러야만 실제 이동이 시작된다.
    /// </summary>
    public sealed class PreviewDialog : Form
    {
        private readonly CheckBox _deleteEmptyCheck;

        public bool DeleteEmptyFolders
        {
            get { return _deleteEmptyCheck.Checked; }
        }

        public PreviewDialog(
            List<string> sourceFolders, string targetFolder,
            int totalFiles, long totalSize, int renameCount)
        {
            Text = "파일 이동 미리보기";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 300 + sourceFolders.Count * 18);
            Font = new Font("Segoe UI", 9F);

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.Padding = new Padding(16);
            table.ColumnCount = 2;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            string folderText = string.Join(
                Environment.NewLine, sourceFolders.ToArray());
            AddRow(table, "선택 폴더", folderText);
            AddRow(table, "발견 파일", string.Format("{0:N0}개", totalFiles));
            AddRow(table, "총 크기", FormatSize(totalSize));
            AddRow(table, "충돌 예상", string.Format("{0:N0}건", renameCount));
            AddRow(table, "자동 이름 변경", string.Format("{0:N0}건", renameCount));
            AddRow(table, "이동 위치", targetFolder);

            _deleteEmptyCheck = new CheckBox();
            _deleteEmptyCheck.Text = "이동 후 빈 폴더 자동 삭제";
            _deleteEmptyCheck.Checked = false;   // 기본값 OFF
            _deleteEmptyCheck.AutoSize = true;
            table.Controls.Add(_deleteEmptyCheck);
            table.SetColumnSpan(_deleteEmptyCheck, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Bottom;
            buttons.Height = 48;
            buttons.Padding = new Padding(10);

            Button runButton = new Button();
            runButton.Text = "실행";
            runButton.DialogResult = DialogResult.OK;
            Button cancelButton = new Button();
            cancelButton.Text = "취소";
            cancelButton.DialogResult = DialogResult.Cancel;

            buttons.Controls.Add(runButton);
            buttons.Controls.Add(cancelButton);

            Controls.Add(table);
            Controls.Add(buttons);
            AcceptButton = runButton;
            CancelButton = cancelButton;
        }

        private static void AddRow(TableLayoutPanel table, string title, string value)
        {
            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.AutoSize = true;
            titleLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            titleLabel.Margin = new Padding(3, 6, 3, 6);

            Label valueLabel = new Label();
            valueLabel.Text = value;
            valueLabel.AutoSize = true;
            valueLabel.MaximumSize = new Size(310, 0);
            valueLabel.Margin = new Padding(3, 6, 3, 6);

            table.Controls.Add(titleLabel);
            table.Controls.Add(valueLabel);
        }

        public static string FormatSize(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            int unit = 0;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }
            return string.Format("{0:0.##} {1}", size, units[unit]);
        }
    }
}
