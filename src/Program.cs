using System;
using System.Windows.Forms;

namespace FolderFileExtractor
{
    /// <summary>프로그램 진입점.</summary>
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 어떤 예외도 프로그램을 종료시키지 않는다.
            Application.ThreadException += delegate(
                object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                MessageBox.Show(
                    "오류가 발생했지만 프로그램은 계속 실행됩니다.\n\n"
                    + e.Exception.Message,
                    "오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            Application.Run(new MainForm());
        }
    }
}
