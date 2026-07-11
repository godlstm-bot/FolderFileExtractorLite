using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FolderFileExtractor
{
    /// <summary>
    /// Windows 셸(SHGetFileInfo)에서 파일/폴더 아이콘을 가져와
    /// ImageList에 캐시한다. Windows 탐색기와 동일한 아이콘이 표시된다.
    /// </summary>
    public sealed class ShellIcons : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        private const uint SHGFI_ICON = 0x100;
        private const uint SHGFI_SMALLICON = 0x1;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x10;
        private const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x80;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(
            string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi,
            uint cbFileInfo, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private readonly ImageList _imageList;
        private readonly Dictionary<string, int> _cache;

        public ShellIcons()
        {
            _imageList = new ImageList();
            _imageList.ColorDepth = ColorDepth.Depth32Bit;
            _imageList.ImageSize = new Size(16, 16);
            _cache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        public ImageList ImageList
        {
            get { return _imageList; }
        }

        /// <summary>폴더 아이콘 인덱스 (모든 폴더 공용).</summary>
        public int GetFolderIconIndex()
        {
            return GetCachedIcon("<folder>", "folder", true);
        }

        /// <summary>실제 경로 기준 아이콘 (드라이브 등). 경로별로 캐시.</summary>
        public int GetPathIconIndex(string path)
        {
            int index;
            string key = "path:" + path;
            if (_cache.TryGetValue(key, out index))
            {
                return index;
            }

            SHFILEINFO info = new SHFILEINFO();
            IntPtr result = SHGetFileInfo(
                path, 0, ref info, (uint)Marshal.SizeOf(info),
                SHGFI_ICON | SHGFI_SMALLICON);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return GetFolderIconIndex();
            }
            try
            {
                using (Icon icon = Icon.FromHandle(info.hIcon))
                {
                    _imageList.Images.Add(icon.ToBitmap());
                }
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }
            index = _imageList.Images.Count - 1;
            _cache[key] = index;
            return index;
        }

        /// <summary>확장자 기준으로 캐시되는 파일 아이콘 인덱스.</summary>
        public int GetFileIconIndex(string filePath)
        {
            string ext = Path.GetExtension(filePath);
            if (string.IsNullOrEmpty(ext))
            {
                ext = "<none>";
            }
            // exe 등은 파일마다 아이콘이 다르지만, 경량화를 위해 확장자 캐시로 통일
            return GetCachedIcon(ext, "file" + ext, false);
        }

        private int GetCachedIcon(string cacheKey, string dummyName, bool isDirectory)
        {
            int index;
            if (_cache.TryGetValue(cacheKey, out index))
            {
                return index;
            }

            SHFILEINFO info = new SHFILEINFO();
            uint attrs = isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
            IntPtr result = SHGetFileInfo(
                dummyName, attrs, ref info, (uint)Marshal.SizeOf(info),
                SHGFI_ICON | SHGFI_SMALLICON | SHGFI_USEFILEATTRIBUTES);

            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return -1;
            }

            try
            {
                using (Icon icon = Icon.FromHandle(info.hIcon))
                {
                    _imageList.Images.Add(icon.ToBitmap());
                }
            }
            finally
            {
                DestroyIcon(info.hIcon);
            }

            index = _imageList.Images.Count - 1;
            _cache[cacheKey] = index;
            return index;
        }

        public void Dispose()
        {
            _imageList.Dispose();
        }
    }
}
