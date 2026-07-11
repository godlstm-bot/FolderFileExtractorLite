using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace FolderFileExtractor
{
    /// <summary>
    /// 메인 윈도우 (Windows 탐색기와 유사한 레이아웃).
    /// 좌측: 폴더 탐색기 트리(이동 전용), 우측: 파일 목록(이동 대상 기준),
    /// 상단: 메뉴바/버튼 툴바, 하단: 상태바.
    /// 우측 목록은 우클릭(삭제/복사/잘라내기/이름 바꾸기)과
    /// 파일 더블클릭(연결 프로그램 실행)을 지원한다.
    /// </summary>
    public sealed class MainForm : Form
    {
        /// <summary>가상 '내 PC' 뷰 (드라이브 목록) 를 나타내는 히스토리 값.</summary>
        private const string DrivesView = "";

        private readonly SplitContainer _split;
        private readonly TreeView _tree;
        private readonly ListView _list;
        private readonly ShellIcons _icons;

        private readonly Button _backButton;
        private readonly Button _forwardButton;
        private readonly Button _upButton;
        private readonly Button _extractButton;
        private readonly Button _moveToButton;

        private readonly ToolStripStatusLabel _folderLabel;
        private readonly ToolStripStatusLabel _messageLabel;
        private readonly ToolStripStatusLabel _countLabel;

        private readonly ContextMenuStrip _listMenu;
        private readonly ToolStripMenuItem _menuOpen;
        private readonly ToolStripMenuItem _menuCut;
        private readonly ToolStripMenuItem _menuCopy;
        private readonly ToolStripMenuItem _menuDelete;
        private readonly ToolStripMenuItem _menuRename;

        private readonly ContextMenuStrip _treeMenu;
        private readonly ToolStripMenuItem _treeMenuOpen;
        private readonly ToolStripMenuItem _treeMenuCut;
        private readonly ToolStripMenuItem _treeMenuCopy;
        private readonly ToolStripMenuItem _treeMenuDelete;
        private readonly ToolStripMenuItem _treeMenuRename;

        private string _currentFolder = DrivesView;
        private readonly List<string> _history;
        private int _historyIndex;
        private int _countGeneration;
        private bool _suppressTreeSelect;
        private bool _labelEditing;
        private bool _userMovedSplitter;
        private bool _working;

        private FileMover _activeMover;
        private int _lastProgressTick;

        public MainForm()
        {
            Text = "Folder File Extractor";
            MinimumSize = new Size(900, 600);
            ClientSize = new Size(1000, 730);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9F);
            KeyPreview = true;
            AllowDrop = true;

            _history = new List<string>();
            _historyIndex = -1;
            _icons = new ShellIcons();

            // ---------- 메뉴바 ----------
            MenuStrip menu = new MenuStrip();
            ToolStripMenuItem toolMenu = new ToolStripMenuItem("도구(&T)");
            toolMenu.DropDownItems.Add("새로고침(&R)", null, OnRefreshClick);
            toolMenu.DropDownItems.Add(new ToolStripSeparator());
            toolMenu.DropDownItems.Add("정보(&A)", null, OnAboutClick);
            toolMenu.DropDownItems.Add("종료(&X)", null, OnExitClick);
            menu.Items.Add(toolMenu);

            // ---------- 상단 버튼 툴바 ----------
            FlowLayoutPanel toolbar = new FlowLayoutPanel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 52;
            toolbar.Padding = new Padding(8, 8, 8, 0);
            toolbar.BackColor = SystemColors.Control;

            _extractButton = new Button();
            _extractButton.Text = "📤  파일 꺼내기";
            _extractButton.Size = new Size(150, 36);
            _extractButton.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            _extractButton.BackColor = Color.FromArgb(0, 120, 212);
            _extractButton.ForeColor = Color.White;
            _extractButton.FlatStyle = FlatStyle.Flat;
            _extractButton.FlatAppearance.BorderSize = 0;
            _extractButton.Enabled = false;
            _extractButton.Click += OnExtractClick;

            _moveToButton = new Button();
            _moveToButton.Text = "📁  선택폴더이동";
            _moveToButton.Size = new Size(150, 36);
            _moveToButton.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            _moveToButton.FlatStyle = FlatStyle.Flat;
            _moveToButton.FlatAppearance.BorderColor = Color.FromArgb(0, 120, 212);
            _moveToButton.FlatAppearance.BorderSize = 1;
            _moveToButton.Enabled = false;
            _moveToButton.Click += OnMoveToSelectedClick;

            Button refreshButton = new Button();
            refreshButton.Text = "🔄  새로고침";
            refreshButton.Size = new Size(120, 36);
            refreshButton.Font = new Font("Segoe UI", 10F);
            refreshButton.Click += OnRefreshClick;

            toolbar.Controls.Add(_extractButton);
            toolbar.Controls.Add(_moveToButton);
            toolbar.Controls.Add(refreshButton);

            // ---------- 좌우 분할 (3:7 비율) ----------
            _split = new SplitContainer();
            _split.Dock = DockStyle.Fill;
            _split.SplitterMoved += OnSplitterMoved;

            // 좌측: "폴더 탐색기" 헤더 + 트리
            _tree = new TreeView();
            _tree.Dock = DockStyle.Fill;
            _tree.HideSelection = false;
            _tree.LabelEdit = true;
            _tree.ImageList = _icons.ImageList;
            _tree.BeforeExpand += OnTreeBeforeExpand;
            _tree.AfterSelect += OnTreeAfterSelect;
            _tree.BeforeLabelEdit += OnTreeBeforeLabelEdit;
            _tree.AfterLabelEdit += OnTreeAfterLabelEdit;
            _tree.KeyDown += OnTreeKeyDown;
            _tree.MouseDown += OnAnyMouseDown;

            Label leftHeader = new Label();
            leftHeader.Text = "폴더 탐색기";
            leftHeader.Dock = DockStyle.Top;
            leftHeader.Height = 24;
            leftHeader.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            leftHeader.Padding = new Padding(4, 5, 0, 0);

            _split.Panel1.Controls.Add(_tree);
            _split.Panel1.Controls.Add(leftHeader);
            _split.Panel1.Padding = new Padding(5, 2, 0, 5);

            // 우측: 내비게이션 바(← → ↑ 파일 목록) + 목록
            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.View = View.List;
            _list.MultiSelect = true;
            _list.LabelEdit = true;
            _list.SmallImageList = _icons.ImageList;
            _list.DoubleClick += OnListDoubleClick;
            _list.MouseDown += OnAnyMouseDown;
            _list.KeyDown += OnListKeyDown;
            _list.BeforeLabelEdit += OnBeforeLabelEdit;
            _list.AfterLabelEdit += OnAfterLabelEdit;

            Panel rightHeader = new Panel();
            rightHeader.Dock = DockStyle.Top;
            rightHeader.Height = 30;

            _backButton = MakeNavButton("←", "뒤로 (Alt+왼쪽 화살표)", 0, OnBackClick);
            _forwardButton = MakeNavButton("→", "앞으로 (Alt+오른쪽 화살표)", 30, OnForwardClick);
            _upButton = MakeNavButton("↑", "상위 폴더 (Alt+위쪽 화살표)", 60, OnUpClick);

            Label rightTitle = new Label();
            rightTitle.Text = "파일 목록";
            rightTitle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            rightTitle.AutoSize = true;
            rightTitle.Location = new Point(96, 7);

            rightHeader.Controls.Add(_backButton);
            rightHeader.Controls.Add(_forwardButton);
            rightHeader.Controls.Add(_upButton);
            rightHeader.Controls.Add(rightTitle);

            _split.Panel2.Controls.Add(_list);
            _split.Panel2.Controls.Add(rightHeader);
            _split.Panel2.Padding = new Padding(0, 2, 5, 5);

            // ---------- 우클릭 컨텍스트 메뉴 (탐색기 기본 기능) - 우측 목록 ----------
            _listMenu = new ContextMenuStrip();
            _menuOpen = new ToolStripMenuItem("열기(&O)", null, OnMenuOpen);
            _menuCut = new ToolStripMenuItem("잘라내기(&T)", null, OnMenuCut);
            _menuCut.ShortcutKeyDisplayString = "Ctrl+X";
            _menuCopy = new ToolStripMenuItem("복사(&C)", null, OnMenuCopy);
            _menuCopy.ShortcutKeyDisplayString = "Ctrl+C";
            _menuDelete = new ToolStripMenuItem("삭제(&D)", null, OnMenuDelete);
            _menuDelete.ShortcutKeyDisplayString = "Del";
            _menuRename = new ToolStripMenuItem("이름 바꾸기(&M)", null, OnMenuRename);
            _menuRename.ShortcutKeyDisplayString = "F2";
            _listMenu.Items.Add(_menuOpen);
            _listMenu.Items.Add(new ToolStripSeparator());
            _listMenu.Items.Add(_menuCut);
            _listMenu.Items.Add(_menuCopy);
            _listMenu.Items.Add(new ToolStripSeparator());
            _listMenu.Items.Add(_menuDelete);
            _listMenu.Items.Add(_menuRename);
            _listMenu.Opening += OnListMenuOpening;
            _list.ContextMenuStrip = _listMenu;

            // ---------- 우클릭 컨텍스트 메뉴 (탐색기 기본 기능) - 좌측 트리 (동일 기능) ----------
            _treeMenu = new ContextMenuStrip();
            _treeMenuOpen = new ToolStripMenuItem("열기(&O)", null, OnTreeMenuOpen);
            _treeMenuCut = new ToolStripMenuItem("잘라내기(&T)", null, OnTreeMenuCut);
            _treeMenuCut.ShortcutKeyDisplayString = "Ctrl+X";
            _treeMenuCopy = new ToolStripMenuItem("복사(&C)", null, OnTreeMenuCopy);
            _treeMenuCopy.ShortcutKeyDisplayString = "Ctrl+C";
            _treeMenuDelete = new ToolStripMenuItem("삭제(&D)", null, OnTreeMenuDelete);
            _treeMenuDelete.ShortcutKeyDisplayString = "Del";
            _treeMenuRename = new ToolStripMenuItem("이름 바꾸기(&M)", null, OnTreeMenuRename);
            _treeMenuRename.ShortcutKeyDisplayString = "F2";
            _treeMenu.Items.Add(_treeMenuOpen);
            _treeMenu.Items.Add(new ToolStripSeparator());
            _treeMenu.Items.Add(_treeMenuCut);
            _treeMenu.Items.Add(_treeMenuCopy);
            _treeMenu.Items.Add(new ToolStripSeparator());
            _treeMenu.Items.Add(_treeMenuDelete);
            _treeMenu.Items.Add(_treeMenuRename);
            _treeMenu.Opening += OnTreeMenuOpening;
            _tree.ContextMenuStrip = _treeMenu;

            // ---------- 상태바 ----------
            StatusStrip status = new StatusStrip();
            _folderLabel = new ToolStripStatusLabel("폴더: (없음)");
            _folderLabel.Spring = true;
            _folderLabel.TextAlign = ContentAlignment.MiddleLeft;
            _messageLabel = new ToolStripStatusLabel("");
            _countLabel = new ToolStripStatusLabel("파일: 0개");
            status.Items.Add(_folderLabel);
            status.Items.Add(_messageLabel);
            status.Items.Add(_countLabel);

            Controls.Add(_split);
            Controls.Add(toolbar);
            Controls.Add(status);
            Controls.Add(menu);
            MainMenuStrip = menu;

            MouseDown += OnAnyMouseDown;
            KeyDown += OnFormKeyDown;
            DragEnter += OnFormDragEnter;
            DragDrop += OnFormDragDrop;
            Load += OnFormLoad;
            Resize += OnFormResize;

            PopulateTreeDrives();
            NavigateTo(DrivesView, true, false);
        }

        // ==================== 좌우 분할 비율 (3:7 고정) ====================

        private void OnFormLoad(object sender, EventArgs e)
        {
            ApplySplitRatio();
        }

        private void OnFormResize(object sender, EventArgs e)
        {
            if (!_userMovedSplitter)
            {
                ApplySplitRatio();
            }
        }

        private void OnSplitterMoved(object sender, SplitterEventArgs e)
        {
            _userMovedSplitter = true;
        }

        /// <summary>좌측(트리) : 우측(목록) = 3 : 7 비율을 적용한다.</summary>
        private void ApplySplitRatio()
        {
            if (_split.Width > 0)
            {
                int distance = _split.Width * 3 / 10;
                if (distance < _split.Panel1MinSize)
                {
                    distance = _split.Panel1MinSize;
                }
                int maxDistance = _split.Width - _split.Panel2MinSize - _split.SplitterWidth;
                if (distance > maxDistance && maxDistance > 0)
                {
                    distance = maxDistance;
                }
                _split.SplitterDistance = distance;
            }
        }

        private static Button MakeNavButton(
            string text, string tooltip, int x, EventHandler onClick)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = new Font("Segoe UI", 11F);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.Size = new Size(28, 28);
            button.Location = new Point(x, 0);
            button.TabStop = false;
            button.Enabled = false;
            button.Click += onClick;
            new ToolTip().SetToolTip(button, tooltip);
            return button;
        }

        // ==================== 드라이브 표시명 ====================

        /// <summary>탐색기와 동일한 "볼륨명 (C:)" 형식.</summary>
        private static string DriveDisplayName(DriveInfo drive)
        {
            string label = null;
            try
            {
                label = drive.VolumeLabel;
            }
            catch
            {
            }
            if (string.IsNullOrEmpty(label))
            {
                label = "로컬 디스크";
            }
            string letter = drive.RootDirectory.FullName.TrimEnd('\\');
            return label + " (" + letter + ")";
        }

        // ==================== 폴더 트리 (지연 로딩) ====================

        private const string DummyNodeText = "...";

        private void PopulateTreeDrives()
        {
            DriveInfo[] drives = DriveInfo.GetDrives();
            for (int i = 0; i < drives.Length; i++)
            {
                if (!drives[i].IsReady)
                {
                    continue;
                }
                string root = drives[i].RootDirectory.FullName;
                int icon = _icons.GetPathIconIndex(root);
                TreeNode node = new TreeNode(DriveDisplayName(drives[i]));
                node.Tag = root;
                node.ImageIndex = icon;
                node.SelectedImageIndex = icon;
                node.Nodes.Add(DummyNodeText);   // 지연 로딩용 더미
                _tree.Nodes.Add(node);
            }
        }

        private void OnTreeBeforeExpand(object sender, TreeViewCancelEventArgs e)
        {
            TreeNode node = e.Node;
            if (node.Nodes.Count != 1 || node.Nodes[0].Text != DummyNodeText)
            {
                return;   // 이미 채워짐
            }
            node.Nodes.Clear();
            FillChildFolders(node);
        }

        /// <summary>하위 폴더 한 단계만 즉시 채운다 (전체 인덱싱 없음).</summary>
        private void FillChildFolders(TreeNode node)
        {
            int folderIcon = _icons.GetFolderIconIndex();
            string path = (string)node.Tag;
            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(path);
            }
            catch
            {
                return;   // 접근 불가 폴더는 비워둔다
            }
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < dirs.Length; i++)
            {
                TreeNode child = new TreeNode(Path.GetFileName(dirs[i]));
                child.Tag = dirs[i];
                child.ImageIndex = folderIcon;
                child.SelectedImageIndex = folderIcon;
                child.Nodes.Add(DummyNodeText);
                node.Nodes.Add(child);
            }
        }

        private void OnTreeAfterSelect(object sender, TreeViewEventArgs e)
        {
            if (_suppressTreeSelect)
            {
                return;
            }
            string path = e.Node == null ? null : e.Node.Tag as string;
            if (path != null)
            {
                NavigateTo(path, true, false);
            }
        }

        // ==================== 트리 우클릭 메뉴 (우측 목록과 동일 기능) ====================

        private void OnTreeMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 실제로 우클릭한 노드를 기준으로 삼는다 (오래된 SelectedNode에 기대지 않음)
            Point clientPoint = _tree.PointToClient(Cursor.Position);
            TreeNode node = _tree.GetNodeAt(clientPoint);
            if (node == null)
            {
                e.Cancel = true;
                return;
            }
            _tree.SelectedNode = node;

            bool isDriveRoot = node.Parent == null;
            bool editable = !isDriveRoot && !_working;
            _treeMenuOpen.Enabled = true;
            _treeMenuCut.Enabled = editable;
            _treeMenuCopy.Enabled = editable;
            _treeMenuDelete.Enabled = editable;
            _treeMenuRename.Enabled = editable;
        }

        private void OnTreeMenuOpen(object sender, EventArgs e)
        {
            TreeNode node = _tree.SelectedNode;
            if (node != null && node.Tag is string)
            {
                NavigateTo((string)node.Tag, true, false);
            }
        }

        private void OnTreeMenuCut(object sender, EventArgs e)
        {
            TreeNode node = _tree.SelectedNode;
            if (node == null || node.Parent == null)
            {
                return;
            }
            ShellOps.SetClipboardFileDrop(
                new List<string> { (string)node.Tag }, true);
            _messageLabel.Text = "1개 항목 잘라내기";
        }

        private void OnTreeMenuCopy(object sender, EventArgs e)
        {
            TreeNode node = _tree.SelectedNode;
            if (node == null || node.Parent == null)
            {
                return;
            }
            ShellOps.SetClipboardFileDrop(
                new List<string> { (string)node.Tag }, false);
            _messageLabel.Text = "1개 항목 복사됨";
        }

        private void OnTreeMenuDelete(object sender, EventArgs e)
        {
            TreeNode node = _tree.SelectedNode;
            if (node == null || node.Parent == null || _working)
            {
                return;
            }
            string path = (string)node.Tag;
            string prompt = "'" + node.Text
                + "'을(를) 휴지통으로 이동하시겠습니까?\n(하위 폴더와 파일이 모두 삭제됩니다)";
            if (MessageBox.Show(this, prompt, "삭제 확인",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                != DialogResult.Yes)
            {
                return;
            }
            if (!ShellOps.DeleteToRecycleBin(Handle, new List<string> { path }))
            {
                MessageBox.Show(this, "항목을 삭제하지 못했습니다.", "알림");
                return;
            }
            node.Remove();
            HandlePathRemoved(path);
        }

        private void OnTreeMenuRename(object sender, EventArgs e)
        {
            TreeNode node = _tree.SelectedNode;
            if (node == null || node.Parent == null || _working)
            {
                return;
            }
            node.BeginEdit();
        }

        private void OnTreeBeforeLabelEdit(object sender, NodeLabelEditEventArgs e)
        {
            if (e.Node.Parent == null || _working)
            {
                e.CancelEdit = true;
                return;
            }
            _labelEditing = true;
        }

        private void OnTreeAfterLabelEdit(object sender, NodeLabelEditEventArgs e)
        {
            _labelEditing = false;
            if (e.Label == null)
            {
                return;   // 사용자가 취소함
            }
            string oldPath = (string)e.Node.Tag;
            string newName = e.Label.Trim();

            if (newName.Length == 0
                || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                e.CancelEdit = true;
                MessageBox.Show(this, "사용할 수 없는 이름입니다.", "이름 바꾸기");
                return;
            }

            string parent = Path.GetDirectoryName(oldPath);
            if (parent == null)
            {
                e.CancelEdit = true;
                return;
            }
            string newPath = Path.Combine(parent, newName);
            if (string.Equals(newPath, oldPath, StringComparison.OrdinalIgnoreCase))
            {
                return;   // 변경 없음
            }
            if (Directory.Exists(newPath) || File.Exists(newPath))
            {
                e.CancelEdit = true;
                MessageBox.Show(this, "같은 이름이 이미 존재합니다.", "이름 바꾸기");
                return;
            }

            try
            {
                Directory.Move(oldPath, newPath);
                e.Node.Tag = newPath;
                RenameDescendantTags(e.Node, oldPath, newPath);

                if (!IsDrivesView && PathIsSameOrChild(_currentFolder, oldPath))
                {
                    string suffix = _currentFolder.Substring(oldPath.Length);
                    NavigateTo(newPath + suffix, true, false);
                }
            }
            catch (Exception ex)
            {
                e.CancelEdit = true;
                MessageBox.Show(this,
                    "이름을 바꿀 수 없습니다:\n" + ex.Message, "이름 바꾸기");
            }
        }

        /// <summary>폴더 이름 변경 시 이미 로드된 하위 노드의 캐시 경로도 함께 갱신한다.</summary>
        private static void RenameDescendantTags(TreeNode node, string oldPath, string newPath)
        {
            foreach (TreeNode child in node.Nodes)
            {
                string childPath = child.Tag as string;
                if (childPath != null
                    && childPath.StartsWith(oldPath, StringComparison.OrdinalIgnoreCase))
                {
                    child.Tag = newPath + childPath.Substring(oldPath.Length);
                }
                RenameDescendantTags(child, oldPath, newPath);
            }
        }

        private void OnTreeKeyDown(object sender, KeyEventArgs e)
        {
            if (_labelEditing)
            {
                return;
            }
            if (e.Control && e.KeyCode == Keys.X)
            {
                OnTreeMenuCut(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.C)
            {
                OnTreeMenuCopy(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Delete)
            {
                OnTreeMenuDelete(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F2)
            {
                OnTreeMenuRename(sender, EventArgs.Empty);
                e.Handled = true;
            }
        }

        /// <summary>삭제/이동 등으로 경로가 사라진 뒤 현재 폴더 상태를 정리한다.</summary>
        private void HandlePathRemoved(string removedPath)
        {
            if (!IsDrivesView && PathIsSameOrChild(_currentFolder, removedPath))
            {
                string parent = Path.GetDirectoryName(removedPath);
                NavigateTo(
                    parent != null && Directory.Exists(parent) ? parent : DrivesView,
                    true, true);
            }
            else
            {
                RefreshCurrentView();
            }
        }

        private static bool PathIsSameOrChild(string path, string ancestor)
        {
            if (string.Equals(path, ancestor, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            string prefix = ancestor.TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>탐색 이동 시 트리 선택을 현재 폴더로 맞춘다 (베스트 에포트).</summary>
        private void SyncTreeTo(string path)
        {
            if (path.Length == 0)
            {
                return;
            }
            string root = Path.GetPathRoot(path);
            if (root == null)
            {
                return;
            }
            TreeNode current = null;
            foreach (TreeNode node in _tree.Nodes)
            {
                if (string.Equals((string)node.Tag, root,
                        StringComparison.OrdinalIgnoreCase))
                {
                    current = node;
                    break;
                }
            }
            if (current == null)
            {
                return;
            }

            string remainder = path.Substring(root.Length)
                .Trim(Path.DirectorySeparatorChar);
            _suppressTreeSelect = true;
            try
            {
                if (remainder.Length > 0)
                {
                    string[] parts = remainder.Split(Path.DirectorySeparatorChar);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        current.Expand();   // BeforeExpand가 자식을 채운다
                        TreeNode next = null;
                        foreach (TreeNode child in current.Nodes)
                        {
                            if (string.Equals(child.Text, parts[i],
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                next = child;
                                break;
                            }
                        }
                        if (next == null)
                        {
                            return;   // 트리에 없으면 동기화 포기
                        }
                        current = next;
                    }
                }
                _tree.SelectedNode = current;
                current.EnsureVisible();
            }
            finally
            {
                _suppressTreeSelect = false;
            }
        }

        // ==================== 우측 파일 목록 ====================

        private bool IsDrivesView
        {
            get { return _currentFolder.Length == 0; }
        }

        /// <summary>드라이브 목록 (가상 '내 PC' 뷰).</summary>
        private void PopulateDrivesList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            DriveInfo[] drives = DriveInfo.GetDrives();
            for (int i = 0; i < drives.Length; i++)
            {
                if (!drives[i].IsReady)
                {
                    continue;
                }
                string root = drives[i].RootDirectory.FullName;
                ListViewItem item = new ListViewItem(
                    DriveDisplayName(drives[i]), _icons.GetPathIconIndex(root));
                item.Tag = root;
                _list.Items.Add(item);
            }
            _list.EndUpdate();
        }

        /// <summary>폴더 → 파일 순서(탐색기와 동일)로 목록을 채운다.</summary>
        private void PopulateList(string folder)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            int folderIcon = _icons.GetFolderIconIndex();

            try
            {
                string[] dirs = Directory.GetDirectories(folder);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < dirs.Length; i++)
                {
                    ListViewItem item = new ListViewItem(
                        Path.GetFileName(dirs[i]), folderIcon);
                    item.Tag = dirs[i];
                    _list.Items.Add(item);
                }

                string[] files = Directory.GetFiles(folder);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length; i++)
                {
                    ListViewItem item = new ListViewItem(
                        Path.GetFileName(files[i]),
                        _icons.GetFileIconIndex(files[i]));
                    item.Tag = files[i];
                    _list.Items.Add(item);
                }
            }
            catch (Exception ex)
            {
                _messageLabel.Text = "폴더를 읽을 수 없습니다: " + ex.Message;
            }
            finally
            {
                _list.EndUpdate();
            }
        }

        private void RefreshCurrentView()
        {
            if (IsDrivesView)
            {
                PopulateDrivesList();
            }
            else if (Directory.Exists(_currentFolder))
            {
                PopulateList(_currentFolder);
                StartFileCount(_currentFolder);
            }
        }

        private void OnListDoubleClick(object sender, EventArgs e)
        {
            if (_list.SelectedItems.Count != 1)
            {
                return;
            }
            OpenItem(_list.SelectedItems[0]);
        }

        /// <summary>폴더는 이동, 파일은 연결 프로그램으로 연다 (탐색기와 동일).</summary>
        private void OpenItem(ListViewItem item)
        {
            string path = (string)item.Tag;
            if (Directory.Exists(path))
            {
                NavigateTo(path, true, true);
            }
            else if (File.Exists(path))
            {
                try
                {
                    Process.Start(path);   // 연결 프로그램 실행
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this,
                        "파일을 열 수 없습니다:\n" + ex.Message, "오류");
                }
            }
        }

        // ==================== 우클릭 메뉴 (삭제/복사/잘라내기/이름 바꾸기) ====================

        private void OnListMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            bool hasSelection = _list.SelectedItems.Count > 0;
            if (!hasSelection)
            {
                e.Cancel = true;
                return;
            }
            bool editable = !IsDrivesView && !_working;
            _menuOpen.Enabled = true;
            _menuCut.Enabled = editable;
            _menuCopy.Enabled = editable;
            _menuDelete.Enabled = editable;
            _menuRename.Enabled = editable && _list.SelectedItems.Count == 1;
        }

        private List<string> SelectedPaths()
        {
            List<string> paths = new List<string>();
            foreach (ListViewItem item in _list.SelectedItems)
            {
                paths.Add((string)item.Tag);
            }
            return paths;
        }

        private void OnMenuOpen(object sender, EventArgs e)
        {
            if (_list.SelectedItems.Count == 1)
            {
                OpenItem(_list.SelectedItems[0]);
                return;
            }
            // 복수 선택: 파일만 각각 연결 프로그램으로 연다
            foreach (ListViewItem item in _list.SelectedItems)
            {
                string path = (string)item.Tag;
                if (File.Exists(path))
                {
                    try
                    {
                        Process.Start(path);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this,
                            path + "\n을 열 수 없습니다: " + ex.Message, "오류");
                    }
                }
            }
        }

        private void OnMenuCut(object sender, EventArgs e)
        {
            if (IsDrivesView)
            {
                return;
            }
            List<string> paths = SelectedPaths();
            if (paths.Count > 0)
            {
                ShellOps.SetClipboardFileDrop(paths, true);
                _messageLabel.Text = paths.Count + "개 항목 잘라내기";
            }
        }

        private void OnMenuCopy(object sender, EventArgs e)
        {
            if (IsDrivesView)
            {
                return;
            }
            List<string> paths = SelectedPaths();
            if (paths.Count > 0)
            {
                ShellOps.SetClipboardFileDrop(paths, false);
                _messageLabel.Text = paths.Count + "개 항목 복사됨";
            }
        }

        private void OnMenuDelete(object sender, EventArgs e)
        {
            if (IsDrivesView || _working)
            {
                return;
            }
            List<string> paths = SelectedPaths();
            if (paths.Count == 0)
            {
                return;
            }
            string prompt = paths.Count == 1
                ? "'" + Path.GetFileName(paths[0]) + "'을(를) 휴지통으로 이동하시겠습니까?"
                : paths.Count + "개 항목을 휴지통으로 이동하시겠습니까?";
            if (MessageBox.Show(this, prompt, "삭제 확인",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                != DialogResult.Yes)
            {
                return;
            }
            if (!ShellOps.DeleteToRecycleBin(Handle, paths))
            {
                MessageBox.Show(this, "일부 항목을 삭제하지 못했습니다.", "알림");
            }
            RefreshCurrentView();
        }

        private void OnMenuRename(object sender, EventArgs e)
        {
            if (IsDrivesView || _working || _list.SelectedItems.Count != 1)
            {
                return;
            }
            _list.SelectedItems[0].BeginEdit();
        }

        private void OnBeforeLabelEdit(object sender, LabelEditEventArgs e)
        {
            if (IsDrivesView || _working)
            {
                e.CancelEdit = true;
                return;
            }
            _labelEditing = true;
        }

        private void OnAfterLabelEdit(object sender, LabelEditEventArgs e)
        {
            _labelEditing = false;
            if (e.Label == null)
            {
                return;   // 사용자가 취소함
            }
            ListViewItem item = _list.Items[e.Item];
            string oldPath = (string)item.Tag;
            string newName = e.Label.Trim();

            if (newName.Length == 0
                || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                e.CancelEdit = true;
                MessageBox.Show(this, "사용할 수 없는 이름입니다.", "이름 바꾸기");
                return;
            }

            string parent = Path.GetDirectoryName(oldPath);
            if (parent == null)
            {
                e.CancelEdit = true;
                return;
            }
            string newPath = Path.Combine(parent, newName);
            if (string.Equals(newPath, oldPath, StringComparison.OrdinalIgnoreCase))
            {
                return;   // 변경 없음
            }
            if (File.Exists(newPath) || Directory.Exists(newPath))
            {
                e.CancelEdit = true;
                MessageBox.Show(this, "같은 이름이 이미 존재합니다.", "이름 바꾸기");
                return;
            }

            try
            {
                if (Directory.Exists(oldPath))
                {
                    Directory.Move(oldPath, newPath);
                }
                else
                {
                    File.Move(oldPath, newPath);
                    item.ImageIndex = _icons.GetFileIconIndex(newPath);
                }
                item.Tag = newPath;
            }
            catch (Exception ex)
            {
                e.CancelEdit = true;
                MessageBox.Show(this,
                    "이름을 바꿀 수 없습니다:\n" + ex.Message, "이름 바꾸기");
            }
        }

        private void OnListKeyDown(object sender, KeyEventArgs e)
        {
            if (_labelEditing)
            {
                return;
            }
            if (e.Control && e.KeyCode == Keys.X)
            {
                OnMenuCut(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.C)
            {
                OnMenuCopy(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Delete)
            {
                OnMenuDelete(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F2)
            {
                OnMenuRename(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter && _list.SelectedItems.Count == 1)
            {
                OpenItem(_list.SelectedItems[0]);
                e.Handled = true;
            }
        }

        // ==================== 탐색 (히스토리 / 뒤로 / 앞으로 / 상위) ====================

        private void NavigateTo(string folder, bool record, bool syncTree)
        {
            _currentFolder = folder;
            if (record)
            {
                RecordHistory(folder);
            }
            if (folder.Length == 0)
            {
                PopulateDrivesList();
                _folderLabel.Text = "폴더: (없음)";
                _countLabel.Text = "파일: 0개";
                _countGeneration++;   // 진행 중이던 카운트 중단
            }
            else
            {
                PopulateList(folder);
                _folderLabel.Text = "폴더: " + folder;
                StartFileCount(folder);
            }
            bool canExtract = !_working && folder.Length > 0;
            _extractButton.Enabled = canExtract;
            _moveToButton.Enabled = canExtract;
            UpdateNavButtons();
            if (syncTree)
            {
                SyncTreeTo(folder);
            }
        }

        private void RecordHistory(string folder)
        {
            if (_historyIndex >= 0 && _historyIndex < _history.Count
                && string.Equals(_history[_historyIndex], folder,
                       StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            // 분기 시 앞으로 히스토리를 버린다 (탐색기와 동일)
            if (_historyIndex + 1 < _history.Count)
            {
                _history.RemoveRange(
                    _historyIndex + 1, _history.Count - _historyIndex - 1);
            }
            _history.Add(folder);
            _historyIndex = _history.Count - 1;
        }

        private void UpdateNavButtons()
        {
            _backButton.Enabled = _historyIndex > 0;
            _forwardButton.Enabled = _historyIndex < _history.Count - 1;
            _upButton.Enabled = !IsDrivesView;
        }

        private void OnBackClick(object sender, EventArgs e)
        {
            if (_historyIndex > 0)
            {
                _historyIndex--;
                NavigateTo(_history[_historyIndex], false, true);
            }
        }

        private void OnForwardClick(object sender, EventArgs e)
        {
            if (_historyIndex < _history.Count - 1)
            {
                _historyIndex++;
                NavigateTo(_history[_historyIndex], false, true);
            }
        }

        private void OnUpClick(object sender, EventArgs e)
        {
            if (IsDrivesView)
            {
                return;
            }
            string parent = Path.GetDirectoryName(_currentFolder);
            // 드라이브 루트의 상위는 드라이브 목록('내 PC') 뷰
            NavigateTo(parent == null ? DrivesView : parent, true, true);
        }

        private void OnAnyMouseDown(object sender, MouseEventArgs e)
        {
            // 마우스 4/5번(뒤로/앞으로) 버튼 - 탐색기와 동일
            if (e.Button == MouseButtons.XButton1)
            {
                OnBackClick(sender, EventArgs.Empty);
            }
            else if (e.Button == MouseButtons.XButton2)
            {
                OnForwardClick(sender, EventArgs.Empty);
            }
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (_labelEditing)
            {
                return;   // 이름 편집 중에는 탐색 단축키 무시
            }
            if (e.Alt && e.KeyCode == Keys.Left)
            {
                OnBackClick(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.Alt && e.KeyCode == Keys.Right)
            {
                OnForwardClick(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.Alt && e.KeyCode == Keys.Up)
            {
                OnUpClick(sender, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Back && !(ActiveControl is TextBox))
            {
                OnBackClick(sender, EventArgs.Empty);
                e.Handled = true;
            }
        }

        // ==================== Drag & Drop ====================

        private void OnFormDragEnter(object sender, DragEventArgs e)
        {
            if (GetDroppedFolder(e) != null)
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnFormDragDrop(object sender, DragEventArgs e)
        {
            string folder = GetDroppedFolder(e);
            if (folder != null)
            {
                NavigateTo(folder, true, true);
            }
        }

        private static string GetDroppedFolder(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return null;
            }
            string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (paths != null && paths.Length > 0 && Directory.Exists(paths[0]))
            {
                return paths[0];
            }
            return null;
        }

        // ==================== 상태바 파일 수 (백그라운드) ====================

        /// <summary>
        /// 하위 전체 파일 수를 백그라운드에서 센다.
        /// 다른 폴더로 이동하면 진행 중이던 카운트는 즉시 중단된다 (UI는 절대 멈추지 않음).
        /// </summary>
        private void StartFileCount(string folder)
        {
            _countGeneration++;
            int generation = _countGeneration;
            _countLabel.Text = "파일: 계산 중...";

            Thread thread = new Thread(delegate()
            {
                int count = 0;
                Stack<string> pending = new Stack<string>();
                pending.Push(folder);
                while (pending.Count > 0)
                {
                    if (generation != _countGeneration)
                    {
                        return;   // 사용자가 다른 폴더로 이동 - 중단
                    }
                    string dir = pending.Pop();
                    try
                    {
                        count += Directory.GetFiles(dir).Length;
                        string[] subDirs = Directory.GetDirectories(dir);
                        for (int i = 0; i < subDirs.Length; i++)
                        {
                            pending.Push(subDirs[i]);
                        }
                    }
                    catch
                    {
                        // 접근 불가 폴더는 건너뛴다
                    }
                }
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        if (generation == _countGeneration)
                        {
                            _countLabel.Text = string.Format("파일: {0:N0}개", count);
                        }
                    }));
                }
                catch
                {
                    // 폼이 닫힌 경우 무시
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        // ==================== 파일 꺼내기 / 선택 폴더로 이동 ====================

        /// <summary>
        /// 이동 대상 폴더 결정: 1) 우측 목록에서 선택한 폴더들  2) 없으면 현재 폴더.
        /// 선택 항목에 파일이 섞여 있으면 fileSelected가 true로 설정된다 (파일은 무시).
        /// </summary>
        private List<string> GetExtractionSources(out bool fileSelected)
        {
            List<string> sources = new List<string>();
            fileSelected = false;
            foreach (ListViewItem item in _list.SelectedItems)
            {
                string path = (string)item.Tag;
                if (Directory.Exists(path))
                {
                    sources.Add(path);
                }
                else
                {
                    fileSelected = true;
                }
            }
            if (sources.Count == 0)
            {
                sources.Add(_currentFolder);
            }
            return sources;
        }

        private void OnExtractClick(object sender, EventArgs e)
        {
            if (_working || IsDrivesView)
            {
                return;
            }

            bool fileSelected;
            List<string> sources = GetExtractionSources(out fileSelected);
            if (fileSelected)
            {
                MessageBox.Show(this,
                    "선택된 파일은 무시되며, 선택된 폴더만 처리됩니다.", "알림");
            }

            // 기본 동작: 선택 폴더의 상위 폴더로 이동
            string target = Path.GetDirectoryName(sources[0]);
            if (target == null)
            {
                MessageBox.Show(this, "상위 폴더가 존재하지 않습니다.", "알림");
                return;
            }

            StartExtraction(sources, target);
        }

        private void OnMoveToSelectedClick(object sender, EventArgs e)
        {
            if (_working || IsDrivesView)
            {
                return;
            }

            bool fileSelected;
            List<string> sources = GetExtractionSources(out fileSelected);
            if (fileSelected)
            {
                MessageBox.Show(this,
                    "선택된 파일은 무시되며, 선택된 폴더만 처리됩니다.", "알림");
            }

            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "파일을 이동할 폴더를 선택하세요.";
                dialog.ShowNewFolderButton = true;
                if (Directory.Exists(_currentFolder))
                {
                    dialog.SelectedPath = _currentFolder;
                }
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                string target = dialog.SelectedPath;
                if (!Directory.Exists(target))
                {
                    MessageBox.Show(this, "선택한 폴더를 찾을 수 없습니다.", "알림");
                    return;
                }
                StartExtraction(sources, target);
            }
        }

        /// <summary>선택한 폴더들을 백그라운드에서 스캔한 뒤 미리보기 → 이동으로 이어간다.</summary>
        private void StartExtraction(List<string> sources, string target)
        {
            _working = true;
            _extractButton.Enabled = false;
            _moveToButton.Enabled = false;
            _messageLabel.Text = "파일 검색 중...";

            // 검색은 백그라운드에서 - UI는 멈추지 않는다
            Thread thread = new Thread(delegate()
            {
                List<KeyValuePair<string, ScanResult>> scans =
                    new List<KeyValuePair<string, ScanResult>>();
                FileScanner scanner = new FileScanner();
                long totalSize = 0;
                int totalFiles = 0;
                for (int i = 0; i < sources.Count; i++)
                {
                    ScanResult scan = scanner.Scan(sources[i]);
                    scans.Add(new KeyValuePair<string, ScanResult>(sources[i], scan));
                    totalFiles += scan.Files.Count;
                    totalSize += scan.TotalSize;
                }
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        OnScanCompleted(scans, sources, target, totalFiles, totalSize);
                    }));
                }
                catch
                {
                    // 폼이 닫힌 경우 무시
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        /// <summary>
        /// 이미 대상 폴더에 있는 파일(예: 선택 폴더 자체를 대상으로 고른 경우)은
        /// 이동 대상에서 제외한다 - 그대로 두고 이름 충돌로 처리하지 않는다.
        /// </summary>
        private static List<KeyValuePair<string, List<string>>> FilterAlreadyAtTarget(
            List<KeyValuePair<string, ScanResult>> scans, string target,
            out int alreadyCount, out long alreadySize)
        {
            alreadyCount = 0;
            alreadySize = 0;
            List<KeyValuePair<string, List<string>>> result =
                new List<KeyValuePair<string, List<string>>>();
            for (int i = 0; i < scans.Count; i++)
            {
                List<string> files = scans[i].Value.Files;
                List<string> remaining = new List<string>(files.Count);
                for (int j = 0; j < files.Count; j++)
                {
                    string dir = Path.GetDirectoryName(files[j]);
                    if (string.Equals(dir, target, StringComparison.OrdinalIgnoreCase))
                    {
                        alreadyCount++;
                        try
                        {
                            alreadySize += new FileInfo(files[j]).Length;
                        }
                        catch
                        {
                        }
                    }
                    else
                    {
                        remaining.Add(files[j]);
                    }
                }
                result.Add(new KeyValuePair<string, List<string>>(scans[i].Key, remaining));
            }
            return result;
        }

        private void OnScanCompleted(
            List<KeyValuePair<string, ScanResult>> scans, List<string> sources,
            string target, int totalFiles, long totalSize)
        {
            _messageLabel.Text = "";

            // 이미 대상 폴더에 있는 파일(선택 폴더 자체를 대상으로 고른 경우 등)은 제외
            int alreadyCount;
            long alreadySize;
            List<KeyValuePair<string, List<string>>> toMove =
                FilterAlreadyAtTarget(scans, target, out alreadyCount, out alreadySize);
            int movableFiles = totalFiles - alreadyCount;
            long movableSize = totalSize - alreadySize;

            if (movableFiles == 0)
            {
                _working = false;
                _extractButton.Enabled = !IsDrivesView;
                _moveToButton.Enabled = !IsDrivesView;
                MessageBox.Show(this,
                    alreadyCount > 0
                        ? "선택한 파일은 이미 대상 폴더에 있습니다."
                        : "선택한 폴더에 이동할 파일이 없습니다.",
                    "알림");
                return;
            }

            // 이름 충돌 계획 수립 (같은 대상 폴더에 대해 예약 이름 공유)
            MovePlanner planner = new MovePlanner(target);
            List<PlannedMove> plans = new List<PlannedMove>(movableFiles);
            for (int i = 0; i < toMove.Count; i++)
            {
                plans.AddRange(planner.Plan(toMove[i].Value, toMove[i].Key));
            }
            int renameCount = MovePlanner.CountRenames(plans);

            using (PreviewDialog preview = new PreviewDialog(
                sources, target, movableFiles, movableSize, renameCount))
            {
                if (preview.ShowDialog(this) != DialogResult.OK)
                {
                    _working = false;
                    _extractButton.Enabled = !IsDrivesView;
                    _moveToButton.Enabled = !IsDrivesView;
                    return;
                }
                RunMove(plans, target, sources, preview.DeleteEmptyFolders);
            }
        }

        private void RunMove(
            List<PlannedMove> plans, string target,
            List<string> sources, bool deleteEmpty)
        {
            _messageLabel.Text = "파일 이동 중...";
            ProgressDialog progress = new ProgressDialog();
            FileMover mover = new FileMover();
            _activeMover = mover;
            _lastProgressTick = 0;

            mover.Progress += delegate(int done, int total, string current)
            {
                // UI 부하를 줄이기 위해 100ms 간격으로만 갱신
                int now = Environment.TickCount;
                if (done != total && now - _lastProgressTick < 100)
                {
                    return;
                }
                _lastProgressTick = now;
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        progress.UpdateProgress(done, total, current);
                    }));
                }
                catch
                {
                }
            };
            progress.CancelRequested += delegate()
            {
                mover.Cancel();
            };

            Thread thread = new Thread(delegate()
            {
                MoveResult result = mover.Move(plans, target, sources, deleteEmpty);
                try
                {
                    BeginInvoke(new Action(delegate()
                    {
                        OnMoveCompleted(progress, result);
                    }));
                }
                catch
                {
                }
            });
            thread.IsBackground = true;
            thread.Start();

            progress.ShowDialog(this);
        }

        private void OnMoveCompleted(ProgressDialog progress, MoveResult result)
        {
            _activeMover = null;
            _working = false;
            _extractButton.Enabled = !IsDrivesView;
            _moveToButton.Enabled = !IsDrivesView;
            _messageLabel.Text = "완료";
            progress.Close();

            if (!IsDrivesView && !Directory.Exists(_currentFolder))
            {
                // 빈 폴더 삭제로 현재 폴더가 사라졌으면 상위로 이동
                string parent = Path.GetDirectoryName(_currentFolder);
                NavigateTo(
                    parent != null && Directory.Exists(parent)
                        ? parent : DrivesView,
                    true, true);
            }
            else
            {
                RefreshCurrentView();
            }

            using (ResultDialog dialog = new ResultDialog(result))
            {
                dialog.ShowDialog(this);
            }
        }

        // ==================== 메뉴 ====================

        private void OnExitClick(object sender, EventArgs e)
        {
            Close();
        }

        private void OnRefreshClick(object sender, EventArgs e)
        {
            RefreshCurrentView();
        }

        private void OnAboutClick(object sender, EventArgs e)
        {
            MessageBox.Show(this,
                "Folder File Extractor (Lite)\n\n" +
                "선택한 폴더 이하의 모든 파일을 상위 폴더로 모아 이동합니다.\n" +
                "폴더 구조는 무시되며, 이름 충돌은 자동으로 해결됩니다.",
                "정보");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _countGeneration++;   // 백그라운드 카운트 중단
                FileMover mover = _activeMover;
                if (mover != null)
                {
                    mover.Cancel();
                }
                _icons.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
