using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FolderFileExtractor
{
    /// <summary>
    /// Windows 셸 연동 파일 작업.
    /// 삭제는 탐색기와 동일하게 휴지통으로 보내고,
    /// 복사/잘라내기는 시스템 클립보드에 올려 실제 탐색기와 상호 운용된다.
    /// </summary>
    public static class ShellOps
    {
        private const uint FO_DELETE = 3;
        private const ushort FOF_ALLOWUNDO = 0x40;        // 휴지통 사용
        private const ushort FOF_NOCONFIRMATION = 0x10;   // 확인은 앱에서 처리

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

        /// <summary>선택 항목들을 휴지통으로 보낸다. 성공 여부를 돌려준다.</summary>
        public static bool DeleteToRecycleBin(IntPtr owner, List<string> paths)
        {
            if (paths.Count == 0)
            {
                return false;
            }
            SHFILEOPSTRUCT op = new SHFILEOPSTRUCT();
            op.hwnd = owner;
            op.wFunc = FO_DELETE;
            // 이중 널 종료 목록 (경로들 사이는 널 하나)
            op.pFrom = string.Join("\0", paths.ToArray()) + "\0\0";
            op.fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION);
            int result = SHFileOperation(ref op);
            return result == 0 && !op.fAnyOperationsAborted;
        }

        /// <summary>
        /// 파일/폴더를 시스템 클립보드에 올린다.
        /// cut=true면 잘라내기(붙여넣기 시 이동), false면 복사.
        /// Windows 탐색기에서 그대로 붙여넣을 수 있다.
        /// </summary>
        public static void SetClipboardFileDrop(List<string> paths, bool cut)
        {
            StringCollection collection = new StringCollection();
            for (int i = 0; i < paths.Count; i++)
            {
                collection.Add(paths[i]);
            }
            DataObject data = new DataObject();
            data.SetFileDropList(collection);
            byte[] effect = new byte[] { (byte)(cut ? 2 : 5), 0, 0, 0 };
            data.SetData("Preferred DropEffect", new MemoryStream(effect));
            Clipboard.SetDataObject(data, true);
        }
    }
}
