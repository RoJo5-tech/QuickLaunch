using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

using QuickLaunch.Data;
using QuickLaunch.Utils;
using QuickLaunch.Libraries;

using Shortcut = QuickLaunch.Data.Shortcut;

namespace QuickLaunch
{
    public partial class Main : Form
    {
        // Main Context Menu for Shortcut Links
        private ContextMenuStrip contextMenu = null;

        // Create Global Application Config File
        private readonly ConfigFile config = new ConfigFile();

        // Ignore List for Shortcut Files (e.g. Hidden System Files)
        private readonly HashSet<String> ignoredFiles = new HashSet<String> { "desktop.ini" };

        public Main()
        {
            // Initialize Components
            InitializeComponent();

            // Parse and Set Command Line Arguments
            CommandLineArgs.ParseCommandLine();
        }

        private void Main_Load(object sender, EventArgs e)
        {
            // Check Config File
            if (config.FileExists())
            {
                // Load Config File
                config.LoadFile();
            }
            // No Config -> Check Command Line Startup Mode
            else if (CommandLineArgs.Mode == AppMode.ShowContextMenu)
            {
                // In "Show Context Menu" Mode, but No Config -> Show Warning Message
                MessageBox.Show("No Config -> Please Create Config first!", "Config Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);

                // No Config -> Exit Application
                Application.Exit();
            }

            // Check Startup Mode
            switch (CommandLineArgs.Mode)
            {
                case AppMode.Normal:
                    // Normal Start
                    StartNormal();
                    break;
                case AppMode.ShowContextMenu:
                    // Start Context Menu
                    StartContextMenu();
                    break;
            }
        }

        private void StartNormal()
        {
            // Start Window in Normal State
            WindowState = FormWindowState.Normal;

            // Show Application in Taskbar
            ShowInTaskbar = true;
            ShowIcon = true;
        }

        private void StartContextMenu()
        {
            // Start Window in Minimized State
            WindowState = FormWindowState.Minimized;

            // Don't Show Anything in Taskbar
            ShowInTaskbar = false;
            ShowIcon = false;

            // Build or Load Context Menu using Shortcut Folder of Config
            BuildContextMenu(LoadOrCreateShortcuts(config.GetShortcutFolder()));

            // Add Event Handler for Context Menu Closing
            contextMenu.Closed += ContextMenu_Closed;

            // Show Context Menu using Location and Offset Values of Config File
            ShowContextMenu(config.GetScreenSelector(), config.GetLocation());
        }

        private List<Shortcut> LoadOrCreateShortcuts(string shortcutFolder)
        {
            // Check Cache File for Deserialization Exists
            if (SerializationUtils.CacheFileExists())
            {
                // Deserialize Shortcuts from Cache File
                return SerializationUtils.DeserializeShortcuts();
            }

            // Generate / Create List of Shortcuts from Folder
            return LoadShortcuts(shortcutFolder);
        }

        private void ContextMenu_Closed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            // Check Command Line Startup Parameter
            if (CommandLineArgs.Mode == AppMode.ShowContextMenu)
            {
                // Always Exit Application in Context Menu Mode (using Timeout)
                Task.Delay(config.GetDefaultTimeout()).ContinueWith(task => Application.Exit());
            }
        }

        private void BuildContextMenu(List<Shortcut> shortcuts)
        {
            // Create New Context Menu
            contextMenu = new ContextMenuStrip();

            // Build Menu Items of Context Menu Recursively
            contextMenu.Items.AddRange(BuildContextMenuItems(shortcuts));
        }

        private ToolStripItem[] BuildContextMenuItems(List<Shortcut> shortcuts)
        {
            // Build Menu Items for Shortcuts
            List<ToolStripItem> items = new List<ToolStripItem>();

            // For Each Shortcut in List
            foreach (Shortcut shortcut in shortcuts)
            {
                // Create Empty Tool Strip Item using Display Name of Shortcut
                // (서브메뉴가 부모 항목과 같은 모니터에 열리도록 ScreenAwareMenuItem 사용)
                ToolStripMenuItem item = new ScreenAwareMenuItem(shortcut.DisplayName);

                // Restore Bytes from Base64 after Deserialization
                shortcut.Picture.RestoreBytesFromBase64();

                // Get Image of Shortcut Picture
                item.Image = shortcut.Picture.GetImage();

                // Use File Path as Tag
                item.Tag = shortcut.FilePath;

                // Build Menu Items for Sub-Folder
                if (shortcut.Type == ShortcutType.Folder)
                {
                    // Add Context Menu Items of Sub-Folder to Current DropDown Items
                    item.DropDownItems.AddRange(BuildContextMenuItems(shortcut.Shortcuts));

                }
                else if (CommandLineArgs.Mode == AppMode.ShowContextMenu)
                {
                    // Add Event Handler for Current Shortcut
                    item.Click += ContextMenuItem_Click;
                }

                // Add Menu Item to List
                items.Add(item);
            }

            // Return Menu Items
            return items.ToArray();
        }

        private void ContextMenuItem_Click(object sender, EventArgs e)
        {
            // Check and Cast Sender to Tool Strip Menu Item
            if (sender is ToolStripMenuItem toolStripItem)
            {
                // Extract Shortcut File Path in Tag Name
                String filePath = toolStripItem.Tag.ToString();

                // Launch Shortcut via Shell Execute Run Command via Shell API
                WindowsShellAPI.ShellExecuteRun(filePath, WindowsShellAPI.ShowWindowCommands.SW_NORMAL);
            }

            // Check Command Line Startup Parameter
            if (CommandLineArgs.Mode == AppMode.ShowContextMenu)
            {
                // Always Exit Application in Context Menu Mode (using Timeout)
                Task.Delay(config.GetDefaultTimeout()).ContinueWith(task => Application.Exit());
            }
        }

        private void BuildTreeView()
        {
            // Load Shortcuts and Icons from Disk and Config
            List<Shortcut> shortcuts = LoadShortcuts(txtShortcutFolder.Text);

            // Initialize Tree Image List with 32 Bit Color Depth
            treeViewLinks.ImageList = new ImageList()
            {
                ColorDepth = ColorDepth.Depth32Bit,
                ImageSize = new Size(16, 16)
            };

            // Get Flat List of All Shortcuts
            List<Shortcut> flatMap = CollectionUtils.FlatMap(shortcuts);

            // Clear Image List of Tree View
            treeViewLinks.ImageList.Images.Clear();

            // Build Image List for Tree View
            foreach (Shortcut shortcut in flatMap)
            {
                // Add Icon of Shortcut Picture to Image List with FilePath as Key
                treeViewLinks.ImageList.Images.Add(shortcut.FilePath, shortcut.Picture.Icon);
            }

            // Begin Tree View Update
            treeViewLinks.BeginUpdate();

            // Clear Nodes of Tree View
            treeViewLinks.Nodes.Clear();

            // Build Nodes of Tree View Recursively
            treeViewLinks.Nodes.AddRange(BuildTreeViewNodes(shortcuts));

            // End Tree View Update
            treeViewLinks.EndUpdate();

            // Refresh Tree View
            treeViewLinks.Refresh();
        }

        private TreeNode[] BuildTreeViewNodes(List<Shortcut> shortcuts)
        {
            // Build Tree Nodes for Shortcuts
            List<TreeNode> nodes = new List<TreeNode>();

            // For Each Shortcut in List
            foreach (Shortcut shortcut in shortcuts)
            {
                // Create Empty Tree Node
                TreeNode node = new TreeNode(shortcut.DisplayName);

                // Set Image Key of Node
                node.ImageKey = shortcut.FilePath;
                node.SelectedImageKey = shortcut.FilePath;

                // Use File Path as Tag
                node.Tag = shortcut.FilePath;

                // Build Tree Nodes for Sub-Folder
                if (shortcut.Type == ShortcutType.Folder)
                {
                    // Add Tree Nodes of Sub-Folder Shortcuts
                    node.Nodes.AddRange(BuildTreeViewNodes(shortcut.Shortcuts));
                }

                // Add Tree Node to List
                nodes.Add(node);
            }

            // Return Tree Nodes
            return nodes.ToArray();
        }

        private List<Shortcut> LoadShortcuts(String folderPath)
        {
            // Get List of Shortcut Files in Config File (Keep Order of Items)
            List<String> configFiles = config.GetShortcuts().Keys.OfType<String>().ToList();

            // Call Recursive Function and Build Shortcut Icons
            return LoadShortcuts(folderPath, configFiles);
        }

        private List<Shortcut> LoadShortcuts(String folderPath, List<String> configFiles)
        {
            // Build List of Extracted Shortcuts
            List<Shortcut> shortcuts = new List<Shortcut>();

            // Build HashSet of Files including Files in All Sub-Directories (Ignoring System Files)
            HashSet<String> diskFiles = FileUtils.ListFiles(folderPath, "*").Except(ignoredFiles).ToHashSet();

            // Add Shortcuts of Disk Files that are not in Config yet
            configFiles.AddRange(diskFiles.Except(configFiles.ToHashSet()));

            // Build Lookup Table of Folders and Sub-Directories in Current Config File List
            Dictionary<String, List<String>> configFolders = configFiles.GroupBy(file => FileUtils.GetPathRoot(file, NotFoundMode.EmptyString))
                .ToDictionary(group => group.Key, group => group.Select(file => FileUtils.RemovePathRoot(file)).ToList());

            // Build Unique List of Files and Folders including only the Top Level Shortcut Files in Config
            OrderedDictionary uniqueConfigFiles = FileUtils.BuildUniqueDictionaryTopLevel(configFiles);

            // For Each Shortcut in Config (Keep Order)
            foreach (String shortcutFile in uniqueConfigFiles.Keys)
            {
                // Check Directory in Lookup Table
                if (configFolders.ContainsKey(shortcutFile))
                {
                    // Build Full Path to Shortcut File
                    String fullPath = Path.Combine(folderPath, shortcutFile);

                    // Extract Shortcut Display Name from Config or Use Shortcut File Name
                    String lookupKey = FileUtils.RemoveBaseFolderPath(fullPath, config.GetShortcutFolder());
                    String displayName = config.GetShortcutName(lookupKey, shortcutFile);

                    // Extract Icon and Generate Shortcut Object for Current Folder
                    Shortcut shortcut = new Shortcut(fullPath, displayName, ShortcutType.Folder)
                    {
                        // Extract Shortcuts from Sub-Folder and Add them to Folder Shortcut
                        Shortcuts = LoadShortcuts(fullPath, configFolders[shortcutFile]),
                        Picture = IconHelper.GetIcon(fullPath, IconSize.Small)
                    };

                    // Add Shortcut to Shortcuts
                    shortcuts.Add(shortcut);
                }
                // We have found a Shortcut -> Check if Shortcut Exists on Disk
                else if (diskFiles.Contains(shortcutFile))
                {
                    // Build Shortcut for Current File in Current Path
                    shortcuts.Add(BuildShortcut(folderPath, shortcutFile));
                }

                // Remove Shortcut File from Disk Files (Marked them as handled)
                diskFiles.Remove(shortcutFile);
            }

            // Return Extracted Shortcuts
            return shortcuts;
        }

        private Shortcut BuildShortcut(String folderPath, String shortcutFile)
        {
            // Build Full Path to Shortcut File
            String fullPath = Path.Combine(folderPath, shortcutFile);

            // Build Lookup Key for Config and Get Default Display Name from Shortcut File Name
            String lookupKey = FileUtils.RemoveBaseFolderPath(fullPath, config.GetShortcutFolder());
            String displayName = Path.GetFileNameWithoutExtension(shortcutFile);

            // Extract Shortcut Display Name from Config or Use Shortcut File Name
            displayName = config.GetShortcutName(lookupKey, displayName);

            // Extract Icon from Shortcut and Build Shortcut Object
            return new Shortcut(fullPath, displayName, ShortcutType.Shortcut)
            {
                // Extract Icon using Shortcut File Path and Icon Helper
                Picture = IconHelper.GetIcon(fullPath, IconSize.Small)
            };
        }

        private void CreateOrLoadConfigToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Re-Load Config File
            config.LoadFile();

            // Hide Info Label
            lblInfo.Visible = false;
            boxConfig.Visible = false;

            // Set Shortcut Folder
            txtShortcutFolder.Text = config.GetShortcutFolder();

            // Set Screen Selector
            switch (config.GetScreenSelector())
            {
                case ScreenSelector.PrimaryScreen:
                    rbPrimaryScreen.Checked = true;
                    break;
                case ScreenSelector.CurrentScreen:
                    rbCurrentScreen.Checked = true;
                    break;
                case ScreenSelector.MouseLocation:
                    rbMouseLocation.Checked = true;
                    break;
            }

            // Set Screen Location
            nudLeft.Value = config.GetLocation().X;
            nudBottom.Value = config.GetLocation().Y;

            // Build Tree View
            BuildTreeView();

            // Show Config GroupBox
            boxConfig.Visible = true;

            // Enable Save Config Tool Strip Menu
            saveConfigToolStripMenuItem.Enabled = true;
        }

        private void SaveConfigToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Set Shortcut Folder
            config.SetShortcutFolder(txtShortcutFolder.Text);

            // Set Screen Selector
            if (rbCurrentScreen.Checked)
            {
                config.SetScreenSelector(ScreenSelector.CurrentScreen);
            }
            else if (rbPrimaryScreen.Checked)
            {
                config.SetScreenSelector(ScreenSelector.PrimaryScreen);
            }
            else if (rbMouseLocation.Checked)
            {
                config.SetScreenSelector(ScreenSelector.MouseLocation);
            }

            // Set Screen Location
            config.SetLocation(new Point((int)nudLeft.Value, (int)nudBottom.Value));

            // Build Flat Map of Shortcuts in Tree View and Set Shortcuts in Config
            config.SetShortcuts(BuildShortcutsDictionary(treeViewLinks, txtShortcutFolder.Text));

            // Save Config
            config.SaveFile();

            // Load Shortcuts and Icons from Disk using Current Selected Folder
            List<Shortcut> shortcuts = LoadShortcuts(txtShortcutFolder.Text);

            // Serialize / Save Shortcuts to Cache File
            SerializationUtils.SerializeShortcuts(shortcuts);

            // Re-Build Context Menu
            BuildContextMenu(shortcuts);

            // Show Success Info
            ShowSuccessInfo();
        }

        private void ShowSuccessInfo()
        {
            // Show Info Message Box to User
            MessageBox.Show("Successfully Saved File!", "Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);

            // Set Info Label
            lblInfo.Text = "To use the context menu, create a desktop/taskbar shortcut to this *.exe and use the --show command line argument!";

            // Show Info Label
            lblInfo.Visible = true;
        }

        private OrderedDictionary BuildShortcutsDictionary(TreeView treeView, String baseFolderPath)
        {
            // Build Flat Map of Shortcuts using the Nodes in the TreeView
            List<TreeNode> flatMap = CollectionUtils.FlatMapTreeNodes(treeView.Nodes);

            // Build Dictionary for Shortcuts in Config
            OrderedDictionary result = new OrderedDictionary();

            // Remove Base Folder Path For Each Shortcut
            foreach (TreeNode treeNode in flatMap)
            {
                // Use Node Text as Display Name and Node Tag Name as Shortcut File Path and Remove the Base Folder Path
                result.Add(FileUtils.RemoveBaseFolderPath(treeNode.Tag.ToString(), baseFolderPath), treeNode.Text);
            }

            // Return Dictionary for Config
            return result;
        }

        private void ExitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Exit Application
            Application.Exit();
        }

        private void AboutToolStripMenuItem_Click_1(object sender, EventArgs e)
        {
            // Show About Box as Dialog
            AboutBox aboutBox = new AboutBox();
            aboutBox.ShowDialog();
        }

        private void BtnFolder_Click(object sender, EventArgs e)
        {
            // Create Folder Browser Dialog
            FolderBrowserDialog dialog = new FolderBrowserDialog();

            // Set Description for Folder Browser Dialog
            dialog.Description = "Select Folder containing the *.lnk Files ...";

            // Show Dialog
            DialogResult result = dialog.ShowDialog();

            // Check Dialog Result and Selected Path
            if (result == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                // Set Path in TextBox
                txtShortcutFolder.Text = dialog.SelectedPath;

                // Build / Refresh Tree View
                BuildTreeView();
            }
        }

        private void NudBottom_ValueChanged(object sender, EventArgs e)
        {
            // Build & Preview Context Menu
            PreviewContextMenu();
        }

        private void NudLeft_ValueChanged(object sender, EventArgs e)
        {
            // Build & Preview Context Menu
            PreviewContextMenu();
        }

        private void PreviewContextMenu()
        {
            // Check Group Box Visible?
            if (!boxConfig.Visible)
            {
                // Don't Preview Context Menu
                return;
            }

            // Check Context Menu
            if (contextMenu == null)
            {
                // Build Context Menu using Current Selected Folder
                BuildContextMenu(LoadShortcuts(txtShortcutFolder.Text));
            }

            // Show Context Menu using Location and Offset Values of Controls
            ShowContextMenu(MapControlsToSelector(), MapControlsToPoint());
        }

        private Point MapControlsToPoint()
        {
            // Map Values of Left and Bottom Numeric Controls to Point (X, Y)
            return new Point((int)nudLeft.Value, (int)nudBottom.Value);
        }

        private ScreenSelector MapControlsToSelector()
        {
            // Check Radio Buttons
            if (rbCurrentScreen.Checked)
            {
                // Set Selector to Current Screen
                return ScreenSelector.CurrentScreen;
            }
            else if (rbPrimaryScreen.Checked)
            {
                // Set Selector to Primary Screen
                return ScreenSelector.PrimaryScreen;
            }
            else if (rbMouseLocation.Checked)
            {
                // Set Selector to Mouse Location
                return ScreenSelector.MouseLocation;
            }

            // Default Mode is Current Screen
            return ScreenSelector.CurrentScreen;
        }

        private void ShowContextMenu(ScreenSelector mode, Point offset)
        {
            // Screen Location for Context Menu
            Point screenLocation = new Point(0, 0);

            // 메뉴를 표시할 대상 모니터
            Screen targetScreen = Screen.PrimaryScreen;

            // 메뉴 크기와, 메뉴를 가둘 영역 (비어 있으면 대상 모니터 전체)
            Size menuSize = contextMenu.GetPreferredSize(Size.Empty);
            Rectangle constrainArea = Rectangle.Empty;

            // Check Location Mode
            switch (mode)
            {
                case ScreenSelector.CurrentScreen:
                    // Get Working Area of Current Screen
                    targetScreen = Screen.FromControl(this);
                    Rectangle workingArea = targetScreen.WorkingArea;

                    // Calculate Location based on Current Screen
                    screenLocation = new Point(workingArea.X + offset.X,
                                               workingArea.Bottom - offset.Y);
                    break;
                case ScreenSelector.PrimaryScreen:
                    // Get Working Area of Primary Screen
                    targetScreen = Screen.PrimaryScreen;
                    Rectangle primaryScreen = targetScreen.Bounds;

                    // Calculate Location based on Primary Screen
                    screenLocation = new Point(primaryScreen.X + offset.X,
                                               primaryScreen.Bottom - offset.Y);
                    break;
                case ScreenSelector.MouseLocation:
                    // Get Position of Mouse Cursor
                    Point cursorLocation = Cursor.Position;
                    targetScreen = Screen.FromPoint(cursorLocation);

                    // 작업표시줄 버튼에서 실행된 경우: 버튼(커서) 기준으로 작업표시줄 가장자리에 붙임
                    // (작업표시줄 가운데 정렬처럼 아이콘 위치가 계속 바뀌어도 클릭한 버튼에 맞춰짐)
                    if (TryGetTaskbarAnchoredLocation(cursorLocation, targetScreen, menuSize, offset,
                                                      out Point anchoredLocation, out Rectangle anchoredArea))
                    {
                        screenLocation = anchoredLocation;
                        constrainArea = anchoredArea;
                        break;
                    }

                    // Calculate Location based on Mouse Location
                    screenLocation = new Point(cursorLocation.X + offset.X,
                                               cursorLocation.Y - offset.Y);
                    break;
            }

            // 메인 메뉴도 대상 모니터 안에 들어오도록 미리 보정
            // (화면 밖으로 넘친 상태로 Show()하면 WinForms가 겹치는 면적이 더 큰
            //  인접 모니터로 메뉴를 옮겨 버릴 수 있음)
            if (constrainArea.IsEmpty)
            {
                constrainArea = targetScreen.Bounds;
            }

            screenLocation = ConstrainToArea(new Rectangle(screenLocation, menuSize), constrainArea);

            // Check Hide Taskbar Option and Application Startup Mode for Context Menu
            if (CommandLineArgs.HideTaskbar && CommandLineArgs.Mode == AppMode.ShowContextMenu)
            {
                // Hide Taskbar for "Show Context Menu" Mode
                HideTaskbarForContextMenu(contextMenu);
            }

            // Show Context Menu at Screen Location
            contextMenu.Show(screenLocation);

            // Focus Context Menu
            contextMenu.Focus();
        }

        /// <summary>
        /// 커서가 작업표시줄 위에 있으면, 클릭한 버튼(커서 위치)을 기준으로
        /// 작업표시줄 가장자리에 붙는 메뉴 위치를 계산한다.
        /// <para>
        /// - 아래/위 작업표시줄: 메뉴를 커서 가로 중앙에 맞추고 작업표시줄 바로 위/아래에 표시
        ///   (Left = 가로 미세조정, Bottom = 작업표시줄과의 간격)<br/>
        /// - 왼쪽/오른쪽 작업표시줄: 메뉴를 커서 세로 중앙에 맞추고 작업표시줄 바로 옆에 표시
        ///   (Left = 작업표시줄과의 간격, Bottom = 세로 미세조정, 양수면 위로)
        /// </para>
        /// </summary>
        /// <returns>커서가 작업표시줄 위에 있어 위치를 계산했으면 true</returns>
        private static bool TryGetTaskbarAnchoredLocation(Point cursor, Screen screen, Size menuSize, Point offset,
                                                          out Point location, out Rectangle area)
        {
            location = Point.Empty;
            area = Rectangle.Empty;

            if (!TryGetTaskbarAtCursor(cursor, screen, out Rectangle taskbar, out TaskbarEdge edge, out area))
            {
                return false;
            }

            int x;
            int y;

            switch (edge)
            {
                case TaskbarEdge.Top:
                    x = cursor.X - menuSize.Width / 2 + offset.X;
                    y = taskbar.Bottom + offset.Y;
                    break;
                case TaskbarEdge.Left:
                    x = taskbar.Right + offset.X;
                    y = cursor.Y - menuSize.Height / 2 - offset.Y;
                    break;
                case TaskbarEdge.Right:
                    x = taskbar.Left - menuSize.Width - offset.X;
                    y = cursor.Y - menuSize.Height / 2 - offset.Y;
                    break;
                default: // TaskbarEdge.Bottom
                    x = cursor.X - menuSize.Width / 2 + offset.X;
                    y = taskbar.Top - menuSize.Height - offset.Y;
                    break;
            }

            location = new Point(x, y);
            return true;
        }

        private enum TaskbarEdge
        {
            Left = 0,   // ABE_LEFT
            Top = 1,    // ABE_TOP
            Right = 2,  // ABE_RIGHT
            Bottom = 3  // ABE_BOTTOM
        }

        /// <summary>
        /// 커서 아래에 있는 작업표시줄의 영역과 위치(가장자리)를 구한다.
        /// </summary>
        /// <param name="area">메뉴를 가둘 영역 (작업표시줄을 제외한 영역)</param>
        private static bool TryGetTaskbarAtCursor(Point cursor, Screen screen,
                                                  out Rectangle taskbar, out TaskbarEdge edge, out Rectangle area)
        {
            Rectangle bounds = screen.Bounds;
            Rectangle workArea = screen.WorkingArea;

            taskbar = Rectangle.Empty;
            edge = TaskbarEdge.Bottom;
            area = workArea;

            // 1) 일반 작업표시줄: 모니터 영역 안이면서 작업 영역 밖 (보조 모니터 작업표시줄 포함)
            if (bounds.Contains(cursor) && !workArea.Contains(cursor))
            {
                if (cursor.Y >= workArea.Bottom)
                {
                    edge = TaskbarEdge.Bottom;
                    taskbar = Rectangle.FromLTRB(bounds.Left, workArea.Bottom, bounds.Right, bounds.Bottom);
                }
                else if (cursor.Y < workArea.Top)
                {
                    edge = TaskbarEdge.Top;
                    taskbar = Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, workArea.Top);
                }
                else if (cursor.X < workArea.Left)
                {
                    edge = TaskbarEdge.Left;
                    taskbar = Rectangle.FromLTRB(bounds.Left, bounds.Top, workArea.Left, bounds.Bottom);
                }
                else
                {
                    edge = TaskbarEdge.Right;
                    taskbar = Rectangle.FromLTRB(workArea.Right, bounds.Top, bounds.Right, bounds.Bottom);
                }

                return true;
            }

            // 2) 자동 숨김 작업표시줄: 작업 영역 위에 겹쳐 표시되므로 셸에 위치를 직접 조회 (주 모니터)
            if (UnsafeNativeMethods.TryGetTaskbarPosition(out Rectangle shellTaskbar, out int shellEdge)
                && shellTaskbar.Contains(cursor)
                && shellEdge >= (int)TaskbarEdge.Left && shellEdge <= (int)TaskbarEdge.Bottom)
            {
                taskbar = shellTaskbar;
                edge = (TaskbarEdge)shellEdge;
                area = bounds;
                return true;
            }

            return false;
        }

        /// <summary>
        /// 크기는 유지한 채 사각형을 지정 영역 안으로 이동한 좌상단 좌표를 반환한다.
        /// 영역보다 큰 경우에는 좌상단을 영역의 좌상단에 맞춘다.
        /// </summary>
        private static Point ConstrainToArea(Rectangle rect, Rectangle area)
        {
            int x = rect.X;
            int y = rect.Y;

            if (rect.Right > area.Right)
            {
                x = area.Right - rect.Width;
            }

            if (rect.Bottom > area.Bottom)
            {
                y = area.Bottom - rect.Height;
            }

            if (x < area.Left)
            {
                x = area.Left;
            }

            if (y < area.Top)
            {
                y = area.Top;
            }

            return new Point(x, y);
        }

        protected void HideTaskbarForContextMenu(ContextMenuStrip contextMenu)
        {
            // Assign Context Menu to Notify Icon to Hide Taskbar
            notifyIcon.ContextMenuStrip = contextMenu;

            // Set Foreground Window to Context Menu, otherwise the Taskbar Element is shown
            UnsafeNativeMethods.SetForegroundWindow(new HandleRef(contextMenu, contextMenu.Handle));
        }

        private void BtnMoveUp_Click(object sender, EventArgs e)
        {
            // Move Tree Node Up
            treeViewLinks.SelectedNode?.MoveUp();

            // Focus Tree View Again
            treeViewLinks.Focus();
        }

        private void BtnMoveDown_Click(object sender, EventArgs e)
        {
            // Move Tree Node Down
            treeViewLinks.SelectedNode?.MoveDown();

            // Focus Tree View Again
            treeViewLinks.Focus();
        }

        /// <summary>
        /// 서브메뉴를 부모 항목이 있는 모니터 안에 여는 메뉴 항목.
        /// <para>
        /// WinForms는 서브메뉴 위치를 정할 때 Screen.GetWorkingArea(Rectangle)
        /// (= Screen.FromRectangle, 겹치는 면적이 가장 큰 모니터)를 사용한다.
        /// 모니터를 위/아래로 배치하고 위 모니터 하단에서 긴 서브메뉴를 열면
        /// 메뉴 대부분이 아래 모니터에 걸치므로, 서브메뉴가 아래 모니터 상단으로 밀려난다.
        /// </para>
        /// <para>
        /// ToolStripDropDown.SetBoundsCore()는 전달된 좌표를 무시하고 항상
        /// OwnerItem.DropDownLocation 으로 위치를 다시 계산하므로,
        /// Location 을 직접 바꾸는 대신 DropDownLocation 을 재정의해야 한다.
        /// </para>
        /// </summary>
        private sealed class ScreenAwareMenuItem : ToolStripMenuItem
        {
            public ScreenAwareMenuItem(string text) : base(text)
            {
            }

            protected override Point DropDownLocation
            {
                get
                {
                    // WinForms 기본 계산 결과
                    Point location = base.DropDownLocation;

                    ToolStrip parentStrip = GetCurrentParent();
                    if (parentStrip == null || !HasDropDownItems || !parentStrip.IsHandleCreated)
                    {
                        return location;
                    }

                    // 부모 항목의 화면 좌표와, 그 항목이 있는 모니터의 작업 영역
                    Rectangle itemRect = parentStrip.RectangleToScreen(Bounds);
                    Rectangle workArea = Screen.FromRectangle(itemRect).WorkingArea;

                    // 서브메뉴 크기 (WinForms 내부 GetSuggestedSize()와 동일한 기준)
                    ToolStripDropDown dropDown = DropDown;
                    Size size = dropDown.AutoSize ? dropDown.GetPreferredSize(Size.Empty) : dropDown.Size;

                    // 기본 위치가 이미 같은 모니터 안이면 그대로 사용
                    if (workArea.Contains(new Rectangle(location, size)))
                    {
                        return location;
                    }

                    // 가로: 기본 방향(오른쪽/왼쪽)을 유지하되, 넘치면 반대쪽으로
                    bool openToRight = location.X >= itemRect.Left;
                    int x = openToRight ? itemRect.Right : itemRect.Left - size.Width;

                    if (x + size.Width > workArea.Right)
                    {
                        x = itemRect.Left - size.Width;
                    }
                    else if (x < workArea.Left)
                    {
                        x = itemRect.Right;
                    }

                    // 세로: 부모 항목 상단에 맞추고, 아래로 넘치면 위로 끌어올림
                    return ConstrainToArea(new Rectangle(new Point(x, itemRect.Top), size), workArea);
                }
            }
        }
    }
}
