using System;
using System.Collections.Generic;
using System.IO;

namespace FolderFileExtractor
{
    /// <summary>스캔 결과: 발견한 파일 목록과 총 크기.</summary>
    public sealed class ScanResult
    {
        public readonly List<string> Files;
        public long TotalSize;

        public ScanResult()
        {
            Files = new List<string>();
            TotalSize = 0;
        }
    }

    /// <summary>
    /// 선택 폴더 이하의 모든 파일(숨김/시스템 포함)을 재귀적으로 수집한다.
    /// 접근 불가 폴더는 건너뛴다. 절대 예외로 중단되지 않는다.
    /// </summary>
    public sealed class FileScanner
    {
        private volatile bool _cancelled;

        public void Cancel()
        {
            _cancelled = true;
        }

        public bool IsCancelled
        {
            get { return _cancelled; }
        }

        public ScanResult Scan(string rootFolder)
        {
            ScanResult result = new ScanResult();
            Stack<string> pending = new Stack<string>();
            pending.Push(rootFolder);

            while (pending.Count > 0)
            {
                if (_cancelled)
                {
                    break;
                }
                string dir = pending.Pop();

                string[] files = null;
                try
                {
                    files = Directory.GetFiles(dir);
                }
                catch
                {
                    // 접근 불가 등으로 이 폴더는 건너뛴다
                }

                if (files != null)
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        result.Files.Add(files[i]);
                        try
                        {
                            result.TotalSize += new FileInfo(files[i]).Length;
                        }
                        catch
                        {
                            // 크기 조회 실패는 무시 (파일은 이동 대상 유지)
                        }
                    }
                }

                try
                {
                    string[] subDirs = Directory.GetDirectories(dir);
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        pending.Push(subDirs[i]);
                    }
                }
                catch
                {
                    // 접근 불가 등으로 이 폴더의 하위 폴더는 건너뛴다
                }
            }

            return result;
        }
    }
}
