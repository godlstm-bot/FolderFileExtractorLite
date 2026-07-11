using System;
using System.Collections.Generic;
using System.IO;

namespace FolderFileExtractor
{
    /// <summary>계획된 하나의 이동: 원본 경로와 대상 파일명.</summary>
    public sealed class PlannedMove
    {
        public readonly string SourcePath;
        public readonly string TargetName;
        public readonly bool Renamed;

        public PlannedMove(string sourcePath, string targetName, bool renamed)
        {
            SourcePath = sourcePath;
            TargetName = targetName;
            Renamed = renamed;
        }
    }

    /// <summary>
    /// 파일명 충돌 규칙에 따라 각 파일의 대상 이름을 결정한다.
    ///
    /// 1순위: 원래 파일명
    /// 2순위: 직계부모폴더명_파일명
    /// 3순위: 기준폴더 제외 상대경로 전체를 '_'로 연결한 이름
    /// 4순위: 3순위 이름에 Windows 탐색기 방식 " (n)" 번호 추가
    /// </summary>
    public sealed class MovePlanner
    {
        // 같은 대상 폴더로의 이동 계획 간에 이름 예약을 공유한다.
        private readonly HashSet<string> _reserved;
        private readonly string _targetFolder;

        public MovePlanner(string targetFolder)
        {
            _targetFolder = targetFolder;
            _reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public List<PlannedMove> Plan(List<string> files, string sourceRoot)
        {
            List<PlannedMove> plans = new List<PlannedMove>(files.Count);
            for (int i = 0; i < files.Count; i++)
            {
                string src = files[i];
                string original = Path.GetFileName(src);
                string chosen = ChooseName(src, sourceRoot);
                _reserved.Add(chosen);
                plans.Add(new PlannedMove(
                    src, chosen,
                    !string.Equals(chosen, original, StringComparison.OrdinalIgnoreCase)));
            }
            return plans;
        }

        /// <summary>계획 중 이름이 변경되는(=충돌 발생) 파일 수.</summary>
        public static int CountRenames(List<PlannedMove> plans)
        {
            int n = 0;
            for (int i = 0; i < plans.Count; i++)
            {
                if (plans[i].Renamed)
                {
                    n++;
                }
            }
            return n;
        }

        private bool IsTaken(string name)
        {
            if (_reserved.Contains(name))
            {
                return true;
            }
            return File.Exists(Path.Combine(_targetFolder, name))
                || Directory.Exists(Path.Combine(_targetFolder, name));
        }

        private string ChooseName(string filePath, string sourceRoot)
        {
            string fileName = Path.GetFileName(filePath);

            // 1순위: 원래 파일명
            if (!IsTaken(fileName))
            {
                return fileName;
            }

            // 2순위: 직계 부모 폴더명_파일명
            string parentName = Path.GetFileName(
                Path.GetDirectoryName(filePath));
            string second = parentName + "_" + fileName;
            if (!IsTaken(second))
            {
                return second;
            }

            // 3순위: 기준 폴더를 제외한 상대 경로 전체를 '_'로 연결
            string third = BuildRelativeName(filePath, sourceRoot);
            if (!IsTaken(third))
            {
                return third;
            }

            // 4순위: Windows 탐색기 방식 " (n)" 번호 추가
            string stem = Path.GetFileNameWithoutExtension(third);
            string ext = Path.GetExtension(third);
            for (int n = 1; ; n++)
            {
                string candidate = string.Format("{0} ({1}){2}", stem, n, ext);
                if (!IsTaken(candidate))
                {
                    return candidate;
                }
            }
        }

        private static string BuildRelativeName(string filePath, string sourceRoot)
        {
            string root = sourceRoot.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string relative = filePath;
            if (filePath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                relative = filePath.Substring(root.Length)
                    .TrimStart(Path.DirectorySeparatorChar,
                               Path.AltDirectorySeparatorChar);
            }
            return relative
                .Replace(Path.DirectorySeparatorChar, '_')
                .Replace(Path.AltDirectorySeparatorChar, '_');
        }
    }
}
