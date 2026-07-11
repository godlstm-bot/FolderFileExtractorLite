using System;
using System.Collections.Generic;
using System.IO;

namespace FolderFileExtractor
{
    /// <summary>실패한 이동 하나의 기록.</summary>
    public sealed class MoveFailure
    {
        public readonly string SourcePath;
        public readonly string Reason;

        public MoveFailure(string sourcePath, string reason)
        {
            SourcePath = sourcePath;
            Reason = reason;
        }
    }

    /// <summary>이동 작업 전체 결과.</summary>
    public sealed class MoveResult
    {
        public int Total;
        public int Succeeded;
        public int RenamedCount;
        public bool Cancelled;
        public TimeSpan Elapsed;
        public readonly List<MoveFailure> Failures;

        public MoveResult()
        {
            Failures = new List<MoveFailure>();
        }
    }

    /// <summary>
    /// 계획된 이동을 실행한다. 개별 파일 실패는 건너뛰며,
    /// 어떤 경우에도 전체 작업을 중단하지 않는다.
    /// </summary>
    public sealed class FileMover
    {
        private volatile bool _cancelled;

        /// <summary>(처리한 개수, 전체 개수, 현재 파일명) 진행 콜백.</summary>
        public event Action<int, int, string> Progress;

        public void Cancel()
        {
            _cancelled = true;
        }

        public MoveResult Move(
            List<PlannedMove> plans, string targetFolder,
            List<string> sourceRoots, bool deleteEmptyFolders)
        {
            MoveResult result = new MoveResult();
            result.Total = plans.Count;
            DateTime started = DateTime.Now;

            for (int i = 0; i < plans.Count; i++)
            {
                if (_cancelled)
                {
                    result.Cancelled = true;
                    break;
                }

                PlannedMove plan = plans[i];
                string dst = Path.Combine(targetFolder, plan.TargetName);

                Action<int, int, string> handler = Progress;
                if (handler != null)
                {
                    handler(i + 1, plans.Count, Path.GetFileName(plan.SourcePath));
                }

                try
                {
                    File.Move(plan.SourcePath, dst);
                    result.Succeeded++;
                    if (plan.Renamed)
                    {
                        result.RenamedCount++;
                    }
                }
                catch (UnauthorizedAccessException ex)
                {
                    result.Failures.Add(new MoveFailure(
                        plan.SourcePath, "권한 없음: " + ex.Message));
                }
                catch (PathTooLongException ex)
                {
                    result.Failures.Add(new MoveFailure(
                        plan.SourcePath, "경로가 너무 김: " + ex.Message));
                }
                catch (IOException ex)
                {
                    // 사용 중인 파일, 디스크 공간 부족, 읽기 전용 등
                    result.Failures.Add(new MoveFailure(
                        plan.SourcePath, ex.Message));
                }
                catch (Exception ex)
                {
                    result.Failures.Add(new MoveFailure(
                        plan.SourcePath, ex.Message));
                }
            }

            if (deleteEmptyFolders && !result.Cancelled)
            {
                for (int i = 0; i < sourceRoots.Count; i++)
                {
                    DeleteEmptyFolders(sourceRoots[i]);
                }
            }

            result.Elapsed = DateTime.Now - started;
            return result;
        }

        /// <summary>
        /// root 이하의 빈 폴더를 하위부터 삭제한다 (root 자신 포함).
        /// 비어있지 않은 폴더는 건드리지 않으며, 삭제 실패는 조용히 건너뛴다.
        /// </summary>
        private static void DeleteEmptyFolders(string root)
        {
            try
            {
                string[] subDirs = Directory.GetDirectories(root);
                for (int i = 0; i < subDirs.Length; i++)
                {
                    DeleteEmptyFolders(subDirs[i]);
                }
                if (Directory.GetFileSystemEntries(root).Length == 0)
                {
                    Directory.Delete(root);
                }
            }
            catch
            {
                // 삭제 실패는 무시 - 파일은 이미 이동되었으므로 전체 작업엔 영향 없음
            }
        }
    }
}
