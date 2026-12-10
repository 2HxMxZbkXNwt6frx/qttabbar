//    This file is part of QTTabBar, a shell extension for Microsoft
//    Windows Explorer.
//    Copyright (C) 2007-2025  Quizo, Paul Accisano, indiff
//
//    QTTabBar is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    QTTabBar is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with QTTabBar.  If not, see <http://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using BandObjectLib;
using Microsoft.Win32;
using QTTabBarLib.Interop;
using IShellBrowser = QTTabBarLib.Interop.IShellBrowser;
using MSG = BandObjectLib.MSG;
using Timer = System.Windows.Forms.Timer;


namespace QTTabBarLib {
    [ComVisible(true)]
    [Guid("D2BF470E-ED1C-487F-A555-2BD8835EB6CE")]
    public sealed class QTDesktopTool : BandObject, IDeskBand2 {
        // FUNCTIONS  									  |	THREAD		
        // -----------------------------------------------+-----------
        // taskbar toolbar								  | taskbar
        // Menu											  | taskbar (even if shown by double-click on destop)
        // *subDirTip_TB	(real directory menu in menu) |	taskbar
        //
        // Sub Directory Menu							  |	desktop
        // Thumbnail for desktop item					  |	desktop


        #region ---------- Fields ----------

        // PLATFORM INVOKE & INTEROPS
        private IntPtr hHook_MsgDesktop;
        private IntPtr hHook_MsgShell_TrayWnd;
        private IntPtr hHook_KeyDesktop;
        private HookProc hookProc_Msg_Desktop;
        private HookProc hookProc_Msg_ShellTrayWnd;
        private HookProc hookProc_Keys_Desktop;

        private IntPtr hwndShellTray, hwndThis;
        private ExtendedSysListView32 slvDesktop;

        private ShellContextMenu iContextMenu2 = new ShellContextMenu(); // for taskbar thread, events handled at WndProc
        private ShellBrowserEx ShellBrowser;

        private NativeWindowController shellViewListener;


        // CONTROLS
        private System.ComponentModel.IContainer components;
        private DropDownMenuReorderable contextMenu, ddmrGroups, ddmrHistory, ddmrUserapps, ddmrRecentFile;
        private TitleMenuItem tmiLabel_Group, tmiLabel_History, tmiLabel_UserApp, tmiLabel_RecentFile;
        private TitleMenuItem tmiGroup, tmiHistory, tmiUserApp, tmiRecentFile;

        private Timer timerHooks;
        private int iHookTimeout;

        private List<ToolStripItem> lstGroupItems = new List<ToolStripItem>();
        private List<ToolStripItem> lstUndoClosedItems = new List<ToolStripItem>();
        private List<ToolStripItem> lstUserAppItems = new List<ToolStripItem>();
        private List<ToolStripItem> lstRecentFileItems = new List<ToolStripItem>();

        private ContextMenuStripEx contextMenuForSetting;

        private ToolStripMenuItem tsmiTaskBar,
                                  tsmiDesktop,
                                  tsmiLockItems,
                                  tsmiVSTitle,
                                  tsmiOnGroup,
                                  tsmiOnHistory,
                                  tsmiOnUserApps,
                                  tsmiOnRecentFile,
                                  tsmiOneClick,
                                  tsmiOneClickDesktop,
                                  tsmiTitleImage,
                                  tsmiTitleImageNone,
                                  tsmiOpacity,
                                  tsmiAppKeys;

        private ToolStripMenuItem tsmiExperimental;

        private ThumbnailTooltipForm thumbnailTooltip;
       // private Timer timer_Thumbnail, timer_ThumbnailMouseHover, timer_Thumbnail_NoTooltip;

        private SubDirTipForm subDirTip; // subDirTip_TB;
        private ShellContextMenu iContextMenu2_Desktop = new ShellContextMenu(); // for desktop thread, handled at shellViewListener_MessageCaptured
      //  private int thumbnailIndex = -1;
       // private int itemIndexDROPHILITED = -1;
       // private int thumbnailIndex_Inactive = -1;
       // private Timer timer_HoverSubDirTipMenu;

        private VisualStyleRenderer bgRenderer;
        private StringFormat stringFormat;


        // SETTINGS & FLAGS		
        private bool[] ExpandState = {false, false, false, false};
        private UniqueList<int> lstItemOrder = new UniqueList<int> {0, 1, 2, 3};
        private List<bool> lstRefreshRequired = new List<bool> { true, true, true, true };
        // What the group and recent file sections were last built from (null: build again).
        private string groupsShown, recentFilesShown;

        private bool fCancelClosing;
        private bool fNowMouseHovering;

        // Without a taskbar toolbar (DesktopMenu): the menu has a settings item of its own, and
        // a hidden window of this thread takes the foreground before the menu opens, so that a
        // click elsewhere closes it.
        private bool fHostedWithoutTaskbar;
        private NativeWindow foregroundHolder;
        private ToolStripMenuItem tsmiSettings;
        private ToolStripSeparator tssSettings;

        // Single click on the desktop: where the left button went down on an empty spot.
        private bool fDesktopClickPending;
        private Point ptDesktopClick;
        // A click that closes the menu must not open it again.
        private volatile bool fMenuShown;
        private int menuClosedTick;

        // The instance whose hooks serve the desktop; one per process.
        private static QTDesktopTool desktopHookOwner;


        // CONSTANTS
        private const int ITEMTYPE_COUNT = 4;
        private const int ITEMINDEX_GROUP = 0;
        private const int ITEMINDEX_RECENTTAB = 1;
        private const int ITEMINDEX_APPLAUNCHER = 2;
        private const int ITEMINDEX_RECENTFILE = 3;


        private const string TEXT_TOOLBAR = "QTTab Desktop Tool";
        private const string MENUKEY_LABEL_GROUP = "labelG";
        private const string MENUKEY_LABEL_HISTORY = "labelH";
        private const string MENUKEY_LABEL_USERAPP = "labelU";
        private const string MENUKEY_LABEL_RECENT = "labelR";

        private const string MENUKEY_ITEM_GROUP = "groupItem";
        private const string MENUKEY_ITEM_HISTORY = "historyItem";
        private const string MENUKEY_ITEM_USERAPP = "userappItem";
        private const string MENUKEY_ITEM_RECENT = "recentItem";

        private const string MENUKEY_SUBMENUS = "submenu";
        private const string MENUKEY_LABELS = "label";

        private const string TSS_NAME_GRP = "groupSep";
        private const string TSS_NAME_APP = "appSep";


        private const string CLSIDSTR_TRASHBIN = "::{645FF040-5081-101B-9F08-00AA002F954E}";

        #endregion



        public QTDesktopTool() {
            // Methods are called in this order:
            // ctor -> SetSite -> InitializeComponent -> 
            // (touches Handle property, WM_CREATE) -> OnHandleCreated -> (OnVisibleChanged)
            QTUtility.Initialize();
        }


        private void InitializeComponent() {
            // handle creation
            // todo: doesn't look necessary...
            hwndThis = Handle;

            bool reorderEnabled = !Config.Desktop.LockMenu;

            components = new System.ComponentModel.Container();
            contextMenu = new DropDownMenuReorderable(components, true, false);
            contextMenuForSetting = new ContextMenuStripEx(components, true); // todo: , false);
            tmiLabel_Group = new TitleMenuItem(MenuGenre.Group, true);
            tmiLabel_History = new TitleMenuItem(MenuGenre.History, true);
            tmiLabel_UserApp = new TitleMenuItem(MenuGenre.Application, true);
            tmiLabel_RecentFile = new TitleMenuItem(MenuGenre.RecentFile, true);

            contextMenu.SuspendLayout();
            contextMenuForSetting.SuspendLayout();
            SuspendLayout();
            //
            // contextMenu
            //
            contextMenu.ProhibitedKey.Add(MENUKEY_ITEM_HISTORY);
            contextMenu.ProhibitedKey.Add(MENUKEY_ITEM_RECENT);
            contextMenu.ReorderEnabled = reorderEnabled;
            contextMenu.MessageParent = Handle;
            contextMenu.ImageList = QTUtility.ImageListGlobal;
            contextMenu.ItemClicked += dropDowns_ItemClicked;
            contextMenu.Closing += contextMenu_Closing;
            contextMenu.Opened += (sender, e) => fMenuShown = true;
            contextMenu.Closed += (sender, e) => {
                fMenuShown = false;
                menuClosedTick = Environment.TickCount;
            };
            contextMenu.ReorderFinished += contextMenu_ReorderFinished;
            contextMenu.ItemRightClicked += dropDowns_ItemRightClicked;
            if(!QTUtility.IsXP) {
                contextMenu.CreateControl();
            }
            //
            // ddmrGroups 
            //
            ddmrGroups = new DropDownMenuReorderable(components, true, false);
            ddmrGroups.ReorderEnabled = reorderEnabled;
            ddmrGroups.ImageList = QTUtility.ImageListGlobal;
            ddmrGroups.ReorderFinished += dropDowns_ReorderFinished;
            ddmrGroups.ItemClicked += dropDowns_ItemClicked;
            ddmrGroups.ItemRightClicked += dropDowns_ItemRightClicked;
            //
            // tmiGroup 
            //
            tmiGroup = new TitleMenuItem(MenuGenre.Group, false) {DropDown = ddmrGroups};
            //
            // ddmrHistory
            //
            ddmrHistory = new DropDownMenuReorderable(components, true, false);
            ddmrHistory.ReorderEnabled = false;
            ddmrHistory.ImageList = QTUtility.ImageListGlobal;
            ddmrHistory.MessageParent = Handle;
            ddmrHistory.ItemClicked += dropDowns_ItemClicked;
            ddmrHistory.ItemRightClicked += dropDowns_ItemRightClicked;
            //
            // tmiHistory 
            //
            tmiHistory = new TitleMenuItem(MenuGenre.History, false);
            tmiHistory.DropDown = ddmrHistory;
            //
            // ddmrUserapps 
            //
            ddmrUserapps = new DropDownMenuReorderable(components);
            ddmrUserapps.ReorderEnabled = reorderEnabled;
            ddmrUserapps.ImageList = QTUtility.ImageListGlobal;
            ddmrUserapps.MessageParent = Handle;
            ddmrUserapps.ReorderFinished += dropDowns_ReorderFinished;
            ddmrUserapps.ItemClicked += dropDowns_ItemClicked;
            ddmrUserapps.ItemRightClicked += dropDowns_ItemRightClicked;
            //
            // tmiUserApp
            //
            tmiUserApp = new TitleMenuItem(MenuGenre.Application, false);
            tmiUserApp.DropDown = ddmrUserapps;
            //
            // ddmrRecentFile
            //
            ddmrRecentFile = new DropDownMenuReorderable(components, false, false, false);
            ddmrRecentFile.ImageList = QTUtility.ImageListGlobal;
            ddmrRecentFile.MessageParent = Handle;
            ddmrRecentFile.ItemClicked += dropDowns_ItemClicked;
            ddmrRecentFile.ItemRightClicked += dropDowns_ItemRightClicked;
            //
            // tmiRecentFile
            //
            tmiRecentFile = new TitleMenuItem(MenuGenre.RecentFile, false);
            tmiRecentFile.DropDown = ddmrRecentFile;
            //
            // contextMenuForSetting
            //
            tsmiTaskBar = new ToolStripMenuItem();
            tsmiDesktop = new ToolStripMenuItem();
            tsmiLockItems = new ToolStripMenuItem();
            tsmiVSTitle = new ToolStripMenuItem();
            tsmiTaskBar.Checked = Config.Desktop.TaskBarDblClickEnabled;
            tsmiDesktop.Checked = Config.Desktop.DesktopDblClickEnabled;
            tsmiLockItems.Checked = Config.Desktop.LockMenu;
            tsmiVSTitle.Checked = Config.Desktop.TitleBackground;

            tsmiOnGroup = new ToolStripMenuItem();
            tsmiOnHistory = new ToolStripMenuItem();
            tsmiOnUserApps = new ToolStripMenuItem();
            tsmiOnRecentFile = new ToolStripMenuItem();
            tsmiOneClick = new ToolStripMenuItem();
            tsmiOneClickDesktop = new ToolStripMenuItem();
            tsmiTitleImage = new ToolStripMenuItem();
            tsmiTitleImageNone = new ToolStripMenuItem();
            tsmiOpacity = new ToolStripMenuItem();
            foreach(int percent in new[] { 100, 95, 90, 85, 80, 70, 60 }) {
                tsmiOpacity.DropDownItems.Add(new ToolStripMenuItem(percent + "%") { Tag = percent });
            }
            tsmiOpacity.DropDownItemClicked += tsmiOpacity_DropDownItemClicked;
            tsmiOpacity.DropDownOpening += (sender, e) => {
                foreach(ToolStripMenuItem item in tsmiOpacity.DropDownItems) {
                    item.Checked = Math.Abs((int)item.Tag * 255 / 100 - Config.Desktop.MenuOpacity) <= 3;
                }
            };
            tsmiAppKeys = new ToolStripMenuItem();
            tsmiOnGroup.Checked = Config.Desktop.IncludeGroup;
            tsmiOnHistory.Checked = Config.Desktop.IncludeRecentTab;
            tsmiOnUserApps.Checked = Config.Desktop.IncludeApplication;
            tsmiOnRecentFile.Checked = Config.Desktop.IncludeRecentFile;
            tsmiOneClick.Checked = Config.Desktop.OneClickMenu;
            tsmiOneClickDesktop.Checked = Config.Desktop.OneClickMenuOnDesktop;
            tsmiAppKeys.Checked = Config.Desktop.EnableAppShortcuts;
            
            tsmiExperimental = new ToolStripMenuItem(QTUtility.TextResourcesDic["Misc_Strings"][6]);
            tsmiExperimental.DropDown.Items.Add(new ToolStripMenuItem(QTUtility.TextResourcesDic["Misc_Strings"][7]));
            //TODO does this respect RTL settings?
            tsmiExperimental.DropDownDirection = ToolStripDropDownDirection.Left;
            tsmiExperimental.DropDownItemClicked += tsmiExperimental_DropDownItemClicked;
            tsmiExperimental.DropDownOpening += tsmiExperimental_DropDownOpening;

            contextMenuForSetting.Items.AddRange(new ToolStripItem[] {
                    tsmiTaskBar, tsmiDesktop, tsmiOneClickDesktop, new ToolStripSeparator(),
                    tsmiOnGroup, tsmiOnHistory, tsmiOnUserApps, tsmiOnRecentFile,
                    new ToolStripSeparator(),
                    tsmiLockItems, tsmiVSTitle, tsmiTitleImage, tsmiTitleImageNone, tsmiOpacity, tsmiOneClick, tsmiAppKeys, tsmiExperimental
            });
            contextMenuForSetting.ItemClicked += contextMenuForSetting_ItemClicked;
            contextMenuForSetting.Opening += (sender, e) => tsmiTitleImageNone.Enabled = Config.Desktop.TitleImageFile.Length > 0;
            RefreshStringResources();
            TitleMenuItem.SetSkin(Config.Desktop.TitleImageFile, Config.Desktop.TitleImageSizingMargin);
            ApplyMenuOpacity();
            ApplySkinRenderer();

            //
            // QTCoTaskBar
            //
            ContextMenuStrip = contextMenuForSetting;
            Width = Config.Desktop.Width;
            MinSize = new Size(8, 22);
            Dock = DockStyle.Fill;
            MouseClick += desktopTool_MouseClick;
            MouseDoubleClick += desktopTool_MouseDoubleClick;

            contextMenu.ResumeLayout(false);
            contextMenuForSetting.ResumeLayout(false);
            ResumeLayout(false);
        }

        #region ---------- Overriding Methods ----------

        public override int SetSite(object pUnkSite) {
            if(BandObjectSite != null) {
                QTUtility2.log("ReleaseComObject BandObjectSite");
                Marshal.ReleaseComObject(BandObjectSite);
                BandObjectSite = null;
            }
            // SetSite(NULL) follows CloseDW when the toolbar is removed: set nothing up again.
            if(pUnkSite == null) return 0;
            BandObjectSite = (IInputObjectSite)pUnkSite;
            // Test DPI compatibility, indiff
            PInvoke.SetProcessDPIAware();

            Application.EnableVisualStyles();

            ReadSetting();
            InitializeComponent();
            InstallDesktopHook();

            TitleMenuItem.DrawBackground = tsmiVSTitle.Checked;
            return 0;
        }

        // Runs the desktop part without a taskbar toolbar, on the calling thread, which pumps
        // messages afterwards. Not when a toolbar in this process serves the desktop already.
        internal bool StartWithoutTaskbar() {
            if(desktopHookOwner != null) return false;
            fHostedWithoutTaskbar = true;
            Application.EnableVisualStyles();
            ReadSetting();
            InitializeComponent();
            foregroundHolder = new NativeWindow();
            foregroundHolder.CreateHandle(new CreateParams { Caption = "QTTabBar desktop menu" });
            string settingsText = QTUtility.IsJapanese ? "デスクトップ メニューの設定" : "Desktop menu settings";
            tsmiSettings = new ToolStripMenuItem(settingsText) { DropDown = contextMenuForSetting };
            tsmiOneClick.Available = false;     // a click on the toolbar, which there is not
            tssSettings = new ToolStripSeparator();
            InstallDesktopHook();
            TitleMenuItem.DrawBackground = tsmiVSTitle.Checked;
            QTUtility2.log("QTDesktopTool: running without a taskbar toolbar");
            return true;
        }

        public override void CloseDW(uint dwReserved) {
            // called when the user disables the Desktop Tool
            // this seems not to be called on log off / shut down...

            if(iContextMenu2 != null) {
                // a managed ShellContextMenu, not an RCW: ReleaseComObject threw and skipped the cleanup below
                iContextMenu2.Dispose();
                iContextMenu2 = null;
            }

            // dispose controls in the thread they're created.
            if(thumbnailTooltip != null) {
                thumbnailTooltip.Invoke(d => d.Dispose());
                thumbnailTooltip = null;
            }
            if(subDirTip != null) {
                subDirTip.Invoke(d => d.Dispose());
                subDirTip = null;
            }

            // unhook, unsubclass
            if(hHook_MsgDesktop != IntPtr.Zero) {
                PInvoke.UnhookWindowsHookEx(hHook_MsgDesktop);
                hHook_MsgDesktop = IntPtr.Zero;
            }

            if(hHook_MsgShell_TrayWnd != IntPtr.Zero) {
                PInvoke.UnhookWindowsHookEx(hHook_MsgShell_TrayWnd);
                hHook_MsgShell_TrayWnd = IntPtr.Zero;
            }

            if(hHook_KeyDesktop != IntPtr.Zero) {
                PInvoke.UnhookWindowsHookEx(hHook_KeyDesktop);
                hHook_KeyDesktop = IntPtr.Zero;
            }

            if(shellViewListener != null) {
                shellViewListener.ReleaseHandle();
                shellViewListener = null;
            }

            if(desktopHookOwner == this) {
                desktopHookOwner = null;
                DesktopMenu.UnmarkRunning();
            }

            base.CloseDW(dwReserved);
        }

        public override void GetClassID(out Guid pClassID) {
            pClassID = typeof(QTDesktopTool).GUID;
        }

        protected override void WndProc(ref Message m) {
            const int MA_NOACTIVATEANDEAT = 4;
            const int WM_DWMCOMPOSITIONCHANGED = 0x031E;

            switch(m.Msg) {
                case WM.INITMENUPOPUP:
                case WM.DRAWITEM:
                case WM.MEASUREITEM:

                    // these messages are forwarded to draw sub items in 'Send to" of shell context menu.
                    if(iContextMenu2 != null) {
                        iContextMenu2.TryHandleMenuMsg(m.Msg, m.WParam, m.LParam);
                        return;
                    }
                    break;


                case WM.MOUSEACTIVATE:
                    if(Config.Desktop.OneClickMenu) {
                        if(m.LParam.HiWord() == WM.LBUTTONDOWN) {
                            if(contextMenu.Visible) {
                                contextMenu.Close(ToolStripDropDownCloseReason.AppClicked);
                                m.Result = (IntPtr)MA_NOACTIVATEANDEAT;
                                return;
                            }
                        }
                    }
                    break;

                case WM_DWMCOMPOSITIONCHANGED:
                    Invalidate();
                    break;

                // TODO: UpdateConfig should call this through invoke, if it's even necessary.
                /*
                case MC.QTDT_REFRESH_TEXTRES:
                    RefreshStringResources();
                    break;*/
            }

            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing) {
            if(disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaintBackground(PaintEventArgs e) {
            // background
            if(VisualStyleRenderer.IsSupported) {
                if(bgRenderer == null) {
                    bgRenderer = new VisualStyleRenderer(VisualStyleElement.Taskbar.BackgroundTop.Normal);
                }
                bgRenderer.DrawParentBackground(e.Graphics, e.ClipRectangle, this);
            }
            else {
                base.OnPaintBackground(e);
            }

            // strings
            if(!fNowMouseHovering) return;
            Color clr = VisualStyleRenderer.IsSupported ? SystemColors.Window : SystemColors.WindowText;

            stringFormat = stringFormat ?? new StringFormat {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };
            
            using(SolidBrush sb = new SolidBrush(Color.FromArgb(128, clr))) {
                e.Graphics.DrawString(TEXT_TOOLBAR, Font, sb,
                        new Rectangle(0, 5, e.ClipRectangle.Width - 1, e.ClipRectangle.Height - 6),
                        stringFormat);
            }

            using(Pen p = new Pen(Color.FromArgb(128, clr))) {
                e.Graphics.DrawRectangle(p,
                        new Rectangle(0, 2, e.ClipRectangle.Width - 1, e.ClipRectangle.Height - 3));
            }
        }

        protected override void OnMouseEnter(EventArgs e) {
            fNowMouseHovering = true;
            base.OnMouseEnter(e);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) {
            fNowMouseHovering = false;
            base.OnMouseLeave(e);
            Invalidate();
        }

        #endregion

        #region ---------- Hooks and subclassings ----------


        private void InstallDesktopHook() {
            const int WH_KEYBOARD = 2;
            const int WH_GETMESSAGE = 3;

            if(desktopHookOwner != null && desktopHookOwner != this) return;
            IntPtr hwndDesktop = GetDesktopHwnd();
            if(timerHooks == null) {
                if(hwndDesktop == IntPtr.Zero) {
                    // wait till desktop window is created
                    timerHooks = new Timer();
                    timerHooks.Tick += (sender, args) => {
                        if(++iHookTimeout > (fHostedWithoutTaskbar ? 40 : 5)) {
                            timerHooks.Stop();
                            if(fHostedWithoutTaskbar) {
                                QTUtility2.log("QTDesktopTool: no desktop list view found");
                            }
                            else {
                                MessageBox.Show(
                                    QTUtility.TextResourcesDic["ErrorDialogs"][8]
                                );
                            }
                            return;
                        }
                        InstallDesktopHook();
                    };
                    timerHooks.Interval = 3000;
                    timerHooks.Start();
                    return;
                }
            }
            else {
                if(hwndDesktop == IntPtr.Zero) {
                    return;
                }
                else {
                    timerHooks.Stop();
                    timerHooks.Dispose();
                    timerHooks = null;
                }
            }

            // Now we've got desktop window handle
            hwndShellTray = WindowUtils.GetShellTrayWnd();

            hookProc_Msg_Desktop = CallbackGetMsgProc_Desktop;
            hookProc_Msg_ShellTrayWnd = CallbackGetMsgProc_ShellTrayWnd;
            hookProc_Keys_Desktop = CallbackKeyProc_Desktop;

            uint id1, id2;
            int threadID_Desktop = PInvoke.GetWindowThreadProcessId(hwndDesktop, out id1);
            int threadID_ShellTray = PInvoke.GetWindowThreadProcessId(hwndShellTray, out id2);

            hHook_MsgDesktop = PInvoke.SetWindowsHookEx(WH_GETMESSAGE, hookProc_Msg_Desktop, IntPtr.Zero,
                    threadID_Desktop);
            hHook_MsgShell_TrayWnd = PInvoke.SetWindowsHookEx(WH_GETMESSAGE, hookProc_Msg_ShellTrayWnd,
                    IntPtr.Zero, threadID_ShellTray);
            hHook_KeyDesktop = PInvoke.SetWindowsHookEx(WH_KEYBOARD, hookProc_Keys_Desktop, IntPtr.Zero,
                    threadID_Desktop);
            desktopHookOwner = this;
            DesktopMenu.MarkRunning(hwndThis);

            // get IFolderView on the desktop thread...
            // todo: quizo claims this must be done on the desktop thread.  I disagree.  test.
            GetFolderView();

            // subclassing ShellView
            // todo: hmm, is this allowed here?  I would think you'd have to do this in the desktop's thread.
            const int GWL_HWNDPARENT = -8; // todo: constify
            IntPtr hwndShellView = PInvoke.GetWindowLongPtr(hwndDesktop, GWL_HWNDPARENT);
            slvDesktop = new ExtendedSysListView32(ShellBrowser, hwndShellView, hwndDesktop, hwndThis);
            slvDesktop.SelectionActivated += ListView_SelectionActivated;
            slvDesktop.MiddleClick += ListView_MiddleClick;
            slvDesktop.MouseActivate += ListView_MouseActivate;
            slvDesktop.SubDirTip_MenuItemClicked += subDirTip_MenuItemClicked;
            slvDesktop.SubDirTip_MenuItemRightClicked += subDirTip_MenuItemRightClicked;
            slvDesktop.SubDirTip_MultipleMenuItemsClicked += subDirTip_MultipleMenuItemsClicked;
            slvDesktop.SubDirTip_MultipleMenuItemsRightClicked += subDirTip_MultipleMenuItemsRightClicked;
        }

        private void GetFolderView() {
            // desktop thread
            const int SWC_DESKTOP = 0x00000008;
            const int SWFO_NEEDDISPATCH = 0x00000001;

            SHDocVw.ShellWindows shellWindows = null;
            try {
                shellWindows = new SHDocVw.ShellWindows();
                object oNull1 = null, oNull2 = null;
                int pHWND;
                object o = shellWindows.FindWindowSW(ref oNull1, ref oNull2, SWC_DESKTOP, out pHWND, SWFO_NEEDDISPATCH);

                _IServiceProvider sp = o as _IServiceProvider;
                if(sp == null) return;
                object oShellBrowser;
                sp.QueryService(ExplorerGUIDs.IID_IShellBrowser, ExplorerGUIDs.IID_IUnknown, out oShellBrowser);
                ShellBrowser = new ShellBrowserEx(oShellBrowser as IShellBrowser);
            }
            catch {
            }
            finally {
                if(shellWindows != null) {
                    QTUtility2.log("ReleaseComObject shellWindows");
                    Marshal.ReleaseComObject(shellWindows);
                }
            }
        }

        // todo
        private bool shellViewListener_MessageCaptured(ref Message msg) {
            switch(msg.Msg) {
                case WM.INITMENUPOPUP:
                case WM.DRAWITEM:
                case WM.MEASUREITEM:

                    // these messages are forwarded to draw sub items in 'Send to" of shell context menu on SubDirTip menu.

                    if(iContextMenu2_Desktop != null) {
                        iContextMenu2_Desktop.TryHandleMenuMsg(msg.Msg, msg.WParam, msg.LParam);
                        return true;
                    }
                    break;
            }
            return false;
        }

        private IntPtr CallbackGetMsgProc_Desktop(int nCode, IntPtr wParam, IntPtr lParam) {
            const int WM_LBUTTONDOWN = 0x0201;
            const int WM_LBUTTONUP = 0x0202;
            const int WM_LBUTTONDBLCLK = 0x0203;
            //const int WM_MBUTTONUP = 0x0208;
            const int WM_MOUSEWHEEL = 0x020A;

            // the hooks are installed on another thread before slvDesktop is created
            if(nCode >= 0 && slvDesktop != null) {
                MSG msg = (MSG)Marshal.PtrToStructure(lParam, typeof(MSG));
                switch(msg.message) {
                    case WM_MOUSEWHEEL:

                        // redirect mouse wheel to menu
                        IntPtr hwnd = PInvoke.WindowFromPoint(QTUtility2.PointFromLPARAM(msg.lParam));
                        if(hwnd != IntPtr.Zero && hwnd != msg.hwnd) {
                            Control ctrl = FromHandle(hwnd);
                            if(ctrl != null) {
                                DropDownMenuReorderable ddmr = ctrl as DropDownMenuReorderable;
                                if(ddmr != null) {
                                    if(ddmr.CanScroll) {
                                        PInvoke.SendMessage(hwnd, WM_MOUSEWHEEL, msg.wParam, msg.lParam);
                                    }
                                    Marshal.StructureToPtr(new MSG(), lParam, false);
                                }
                            }
                        }
                        break;


                    case WM_LBUTTONDOWN:

                        // Single click: the button goes down and up on the same empty spot, without
                        // a modifier key (those select). A drag in between draws a selection rectangle.
                        fDesktopClickPending = false;
                        if(msg.hwnd == slvDesktop.Handle && Config.Desktop.OneClickMenuOnDesktop && ModifierKeys == Keys.None &&
                                !fMenuShown && unchecked(Environment.TickCount - menuClosedTick) > 300 &&
                                PInvoke.ListView_HitTest(slvDesktop.Handle, msg.lParam) == -1) {
                            fDesktopClickPending = true;
                            ptDesktopClick = QTUtility2.PointFromLPARAM(msg.lParam);
                        }
                        break;

                    case WM_LBUTTONUP:

                        if(fDesktopClickPending && msg.hwnd == slvDesktop.Handle) {
                            fDesktopClickPending = false;
                            Point pt = QTUtility2.PointFromLPARAM(msg.lParam);
                            Size drag = SystemInformation.DragSize;
                            if(Math.Abs(pt.X - ptDesktopClick.X) <= drag.Width / 2 && Math.Abs(pt.Y - ptDesktopClick.Y) <= drag.Height / 2) {
                                ShowMenuFromDesktop(pt);
                            }
                        }
                        break;

                    case WM_LBUTTONDBLCLK:

                        if(msg.hwnd == slvDesktop.Handle && Config.Desktop.DesktopDblClickEnabled && !Config.Desktop.OneClickMenuOnDesktop) {
                            int index = PInvoke.ListView_HitTest(slvDesktop.Handle, msg.lParam);
                            if(index == -1) {
                                ShowMenuFromDesktop(QTUtility2.PointFromLPARAM(msg.lParam));
                            }
                        }
                        break;

                        // todo: why would this be needed?
                        /*
                    case WM_MBUTTONUP:

                        if(msg.hwnd == slvDesktop.Handle && Config.Positive(Scts.ViewIconMiddleClicked)) {
                            int iItem = PInvoke.ListView_HitTest(hwndListView, msg.lParam);

                            if(iItem != -1) {
                                if(HandleTabFolderActions(iItem, ModifierKeys, false)) {
                                    Marshal.StructureToPtr(new MSG(), lParam, false);
                                }
                            }
                        }
                        break;*/


                        /* todo: as I said, shouldn't be necessary, but test.
                    case MC.QTDT_GETFOLDERVIEW:

                        if(msg.hwnd == hwndListView) {
                            GetFolderView();
                        }
                        break;*/
                }
            }

            return PInvoke.CallNextHookEx(hHook_MsgDesktop, nCode, wParam, lParam);
        }

        // Desktop thread. ptClient is in the desktop list view's coordinates.
        private void ShowMenuFromDesktop(Point ptClient) {
            Point pt = ptClient;
            PInvoke.ClientToScreen(slvDesktop.Handle, ref pt);
            // do the menu on Taskbar thread (or this instance's own thread without a toolbar),
            // without making the desktop thread wait for the menu to be built.
            try {
                BeginInvoke(new MethodInvoker(() => {
                    try {
                        PInvoke.SetForegroundWindow(fHostedWithoutTaskbar ? foregroundHolder.Handle : hwndShellTray);
                        ShowMenu(pt);
                    }
                    catch(Exception ex) {
                        QTUtility2.MakeErrorLog(ex, "QTDesktopTool.ShowMenuFromDesktop");
                    }
                }));
            }
            catch(Exception ex) {
                QTUtility2.MakeErrorLog(ex, "QTDesktopTool.ShowMenuFromDesktop");
            }
        }

        private IntPtr CallbackGetMsgProc_ShellTrayWnd(int nCode, IntPtr wParam, IntPtr lParam) {
            const int WM_NCLBUTTONDBLCLK = 0x00A3;
            const int WM_MOUSEWHEEL = 0x020A;

            if(nCode >= 0) {
                MSG msg = (MSG)Marshal.PtrToStructure(lParam, typeof(MSG));

                switch(msg.message) {
                    case WM_NCLBUTTONDBLCLK:
                        if(Config.Desktop.TaskBarDblClickEnabled && msg.hwnd == hwndShellTray) {
                            if(fHostedWithoutTaskbar) {
                                Point pt = MousePosition;
                                BeginInvoke(new MethodInvoker(() => {
                                    PInvoke.SetForegroundWindow(foregroundHolder.Handle);
                                    ShowMenu(pt);
                                }));
                            }
                            else {
                                ShowMenu(MousePosition);
                            }
                            Marshal.StructureToPtr(new MSG(), lParam, false);
                        }
                        break;

                    case WM_MOUSEWHEEL:
                        IntPtr hwnd =
                                PInvoke.WindowFromPoint(new Point(QTUtility2.GET_X_LPARAM(msg.lParam),
                                        QTUtility2.GET_Y_LPARAM(msg.lParam)));
                        if(hwnd != IntPtr.Zero && hwnd != msg.hwnd) {
                            Control ctrl = FromHandle(hwnd);
                            if(ctrl != null) {
                                DropDownMenuReorderable ddmr = ctrl as DropDownMenuReorderable;
                                if(ddmr != null && ddmr.CanScroll) {
                                    PInvoke.SendMessage(hwnd, WM_MOUSEWHEEL, msg.wParam, msg.lParam);
                                    Marshal.StructureToPtr(new MSG(), lParam, false);
                                }
                            }
                        }
                        break;
                }
            }

            return PInvoke.CallNextHookEx(hHook_MsgShell_TrayWnd, nCode, wParam, lParam);
        }

        private IntPtr CallbackKeyProc_Desktop(int nCode, IntPtr wParam, IntPtr lParam) {
            if(nCode >= 0 && slvDesktop != null) {
                if(((ulong)lParam & 0x80000000) == 0) {
                    // transition state == 0, key is pressed
                    if(HandleKEYDOWN_Desktop(wParam, (((ulong)lParam & 0x40000000) == 0x40000000)))
                        return new IntPtr(1);
                }
                else {
                    // transition state == 1, key is released
                    if(Config.Tips.SubDirTipsWithShift) {
                        slvDesktop.HideSubDirTip();
                    }
                }
            }
            return PInvoke.CallNextHookEx(hHook_KeyDesktop, nCode, wParam, lParam);
        }


        private bool HandleKEYDOWN_Desktop(IntPtr wParam, bool fRepeat) {
            Keys rawKey = (Keys)(int)wParam;
            int key = (int)wParam | (int)ModifierKeys;

            const int VK_F2 = 0x71;

            if(rawKey == Keys.ShiftKey) {
                if(!fRepeat) {
                    if(Config.Tips.ShowTooltipPreviews && !Config.Tips.ShowPreviewsWithShift) {
                        slvDesktop.HideThumbnailTooltip();
                    }
                    if(Config.Tips.ShowSubDirTips && !Config.Tips.SubDirTipsWithShift && !slvDesktop.SubDirTipMenuIsShowing()) {
                        slvDesktop.HideSubDirTip();
                    }
                }
                return false;
            }
            else if(rawKey == Keys.Delete) {
                if(!fRepeat) {
                    if(Config.Tips.ShowTooltipPreviews) {
                        slvDesktop.HideThumbnailTooltip();
                    }
                    if(Config.Tips.ShowSubDirTips && !slvDesktop.SubDirTipMenuIsShowing()) {
                        slvDesktop.HideSubDirTip();
                    }
                }
                return false;
            }
            else if(key == VK_F2) { //F2
                if(Config.Tweaks.F2Selection) {
                    slvDesktop.HandleF2();
                }
                return false;
            }


            key |= QTUtility.FLAG_KEYENABLED;
            if(key == Config.Keys.Shortcuts[(int)BindAction.CopySelectedPaths]) {
                if(!fRepeat) DoFileTools(0);
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.CopySelectedNames]) {
                if(!fRepeat) DoFileTools(1);
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.CopyCurrentFolderPath]) {
                if(!fRepeat) DoFileTools(2);
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.CopyCurrentFolderName]) {
                if(!fRepeat) DoFileTools(3);
            } /* todo
            else if(key == Config.Keys.Shortcuts[(int)BindAction.ShowHashWindow]) {
                if(!fRepeat) DoFileTools(4);
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.CopyFileHash]) {
                if(!fRepeat) DoFileTools(6);
            } */
            else if(key == Config.Keys.Shortcuts[(int)BindAction.ShowSDTSelected]) {
                // Show SubDirTip for selected folder.
                if(Config.Tips.ShowSubDirTips) {
                    if(!fRepeat) DoFileTools(5);
                    return true;
                }
            } /* todo
            else if(key == Config.Keys.Shortcuts[(int)BindAction.ShowPreviewSelected]) {
                if(Config.Tips.ShowTooltipPreviews) {
                    slvDesktop.ShowThumbnailTooltipForSelectedItem();
                    return true;
                }
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.ItemDelete]) {
                if(!fRepeat) ShellBrowser.DeleteSelection(false);
                return true;
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.ItemDeleteNuke]) {
                if(!fRepeat) ShellBrowser.DeleteSelection(true);
                return true;
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.InvertSelection]) {
                if(!fRepeat) {
                    WindowUtils.ExecuteMenuCommand(hwndShellView, ExplorerMenuCommand.InvertSelection);
                }
                return true;
            }
            else if(key == Config.Keys.Shortcuts[(int)BindAction.Paste]) {
                if(!fRepeat) {
                    using(IDLWrapper idlw = new IDLWrapper(new byte[] {0, 0}, false)) {
                        if(idlw.Available && idlw.IsReadOnly &&
                                ShellMethods.ClipboardContainsFileDropList(slvDesktop.Handle, false, true)) {
                            WindowUtils.ExecuteMenuCommand(hwndShellView, ExplorerMenuCommand.PasteShortcut);
                        }
                        else {
                            System.Media.SystemSounds.Beep.Play();
                        }
                    }
                }
                return true;
            } 
            else if(key == QTUtility.ShortcutKeys[KeyShortcuts.CreateNewFolder] ||
                    key == QTUtility.ShortcutKeys[KeyShortcuts.CreateNewTxtFile]) {
                if(!fRepeat) {
                    using(IDLWrapper idlw = new IDLWrapper(new byte[] { 0, 0 }, false)) {
                        ShellMethods.CreateNewItem(ShellBrowser, idlw,
                                key == QTUtility.ShortcutKeys[KeyShortcuts.CreateNewFolder]);
                    }
                }
                return true;
            }

            else if(key == QTUtility.ShortcutKeys[KeyShortcuts.CreateShortcut] ||
                    key == QTUtility.ShortcutKeys[KeyShortcuts.CopyToFolder] ||
                            key == QTUtility.ShortcutKeys[KeyShortcuts.MoveToFolder]) {
                if(!fRepeat) {
                    if(GetSelectionCount() > 0) {
                        ExplorerMenuCommand command = ExplorerMenuCommand.CreateShortcut;
                        if(key == QTUtility.ShortcutKeys[KeyShortcuts.CopyToFolder]) {
                            command = ExplorerMenuCommand.CopyToFolder;
                        }
                        else if(key == QTUtility.ShortcutKeys[KeyShortcuts.MoveToFolder]) {
                            command = ExplorerMenuCommand.MoveToFolder;
                        }

                        WindowUtils.ExecuteMenuCommand(hwndShellView, command);
                    }
                    else {
                        System.Media.SystemSounds.Beep.Play();
                    }
                }
                return true;
            }
            */
            else {
                key &= ~QTUtility.FLAG_KEYENABLED;
                if(Config.Desktop.EnableAppShortcuts) {
                    // Check for app hotkeys
                    foreach(UserApp app in AppsManager.UserApps.Where(a => a.ShortcutKey == (Keys)key)) {
                        if(!fRepeat) AppsManager.Execute(app, ShellBrowser);
                        return true;
                    }
                }

                // Check for group hotkey
                foreach(Group g in GroupsManager.Groups.Where(g => g.ShortcutKey == (Keys)key)) {
                    if(!fRepeat) {
                        // on the menu thread, as a click on the group in the menu; not inside this hook
                        string name = g.Name;
                        try {
                            BeginInvoke(new MethodInvoker(() => {
                                try {
                                    OpenGroup(name, false);
                                }
                                catch(Exception ex) {
                                    QTUtility2.MakeErrorLog(ex, "QTDesktopTool group hotkey");
                                }
                            }));
                        }
                        catch(Exception ex) {
                            QTUtility2.MakeErrorLog(ex, "QTDesktopTool group hotkey");
                        }
                    }
                    return true;
                }
            }

            return false;
        }

        private static IntPtr GetDesktopHwnd() {
            IntPtr hwndProgman = PInvoke.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
            IntPtr hwndSHELLDLL_DefView = PInvoke.FindWindowEx(hwndProgman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if(hwndSHELLDLL_DefView == IntPtr.Zero) {
                // seems to be reparented after desktop window created in Windows7

                IntPtr hwndWorkerW = PInvoke.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null);
                while(hwndWorkerW != IntPtr.Zero) {
                    hwndSHELLDLL_DefView = PInvoke.FindWindowEx(hwndWorkerW, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if(hwndSHELLDLL_DefView != IntPtr.Zero) {
                        break;
                    }
                    hwndWorkerW = PInvoke.FindWindowEx(IntPtr.Zero, hwndWorkerW, "WorkerW", null);
                }
            }
            return PInvoke.FindWindowEx(hwndSHELLDLL_DefView, IntPtr.Zero, "SysListView32", null);
        }

        #endregion

        #region ---------- List View Events ----------

        private bool ListView_SelectionActivated(Keys modKeys) {
            // Handles item activation in Desktop thread

            // Default		..... New Tab / Navigate to
            // C			..... New Window
            // S			..... New Tab without selecting
            // C + S + A    ..... Open all sub folders in new tabs

            bool fEnqExec = Config.Misc.KeepRecentFiles;
            if(!Config.Tabs.ActivateNewTab) { // do not activate new tab
                if((modKeys & Keys.Shift) == Keys.Shift) {
                    modKeys &= ~Keys.Shift;
                }
                else {
                    modKeys |= Keys.Shift;
                }
            }
            // TODO: The tab bar reads the modkeys by itself.  But, it should use the ones already read if possible...
            // Hm...
            List<byte[]> lstIDLs = new List<byte[]>();
            List<string> lstFiles = new List<string>();
            bool fHasFile = false;

            foreach(IDLWrapper idlOrig in ShellBrowser.GetItems(true)) {
                using(IDLWrapper idlLink = idlOrig.ResolveTargetIfLink()) {
                    IDLWrapper idlw = idlLink ?? idlOrig;
                    if(!idlw.Available || !idlw.IsReadyIfDrive || idlw.IsLinkToDeadFolder) continue;
                    // A .zip or .cab is a folder to the shell but opens with its own program (see QTTabBarClass.HandleItemActivate).
                    if(idlw.IsFolder && !idlw.IsFileSystemFile) {
                        lstIDLs.Add(idlw.IDL);
                    }
                    else {
                        fHasFile = true;
                        if(fEnqExec && idlw.HasPath) {
                            lstFiles.Add(idlw.Path);
                        }
                    }
                }
            }

            // Files, or folders mixed with files: let Explorer open them all.
            if(lstIDLs.Count == 0 || fHasFile) {
                if(fEnqExec && lstFiles.Count > 0) {
                    foreach(string path in lstFiles) {
                        RecentFiles.Add(path);
                    }
                }
                return false;
            }
            else {
                OpenFolders(lstIDLs);
                return true;
            }
            
        }

        private bool ListView_MiddleClick(Point pt) {
            MouseChord chord = QTUtility.MakeMouseChord(MouseChord.Middle, ModifierKeys);
            BindAction action;
            if(Config.Mouse.ItemActions.TryGetValue(chord, out action)) {
                int index = slvDesktop.HitTest(pt, false);
                if(index <= -1) {
                    return false;
                }
                using(IDLWrapper wrapper = ShellBrowser.GetItem(index)) {
                    //return DoBindAction(action, false, null, wrapper);
                    // todo
                }
            }
            return false;
        }

        private bool ListView_MouseActivate(ref int result) {
            // The purpose of this is to prevent accidentally
            // renaming an item when clicking out of a SubDirTip menu.
            bool ret = false;
            if(slvDesktop.SubDirTipMenuIsShowing()) {
                if(ShellBrowser.GetSelectedCount() == 1 && slvDesktop.HotItemIsSelected()) {
                    result = 2;
                    slvDesktop.HideSubDirTipMenu();
                    slvDesktop.SetFocus();
                    ret = true;
                }
            }
            slvDesktop.RefreshSubDirTip(true);
            return ret;
        }

        private void subDirTip_MenuItemClicked(object sender, ToolStripItemClickedEventArgs e) {
            QMenuItem clickedItem = (QMenuItem)e.ClickedItem;
            if(clickedItem.Target == MenuTarget.Folder) {
                using(IDLWrapper wrapper = clickedItem.IDLData != null
                                            ? new IDLWrapper(clickedItem.IDLData)
                                            : new IDLWrapper(clickedItem.TargetPath)) {
                    OpenFolder(wrapper);
                }
            }
            else {
                // todo: is this right?
                try {
                    Process.Start(new ProcessStartInfo(clickedItem.Path) {
                        WorkingDirectory = Path.GetDirectoryName(clickedItem.Path) ?? "",
                        ErrorDialog = true,
                        ErrorDialogParentHandle = IntPtr.Zero
                    });
                    if(Config.Misc.KeepRecentFiles) {
                        RecentFiles.Add(clickedItem.Path);
                    }
                }
                catch {
                }   
            }
        }

        private void subDirTip_MenuItemRightClicked(object sender, ItemRightClickedEventArgs e) {
            QMenuItem clickedItem = e.ClickedItem as QMenuItem;
            if(clickedItem != null) {
                using(IDLWrapper wrapper = new IDLWrapper(clickedItem.Path)) {
                    e.HRESULT = iContextMenu2_Desktop.Open(wrapper, e.IsKey ? e.Point : MousePosition, ((SubDirTipForm)sender).Handle, false);
                }
            }
        }

        private void subDirTip_MultipleMenuItemsClicked(object sender, EventArgs e) {
            List<string> paths = ((SubDirTipForm)sender).ExecutedDirectories;
            // TODO: IDLIFY, for the love of god!!
            OpenFolders(paths.Select(IDLWrapper.PathToIDL).ToList());
        }

        private void subDirTip_MultipleMenuItemsRightClicked(object sender, ItemRightClickedEventArgs e) {
            List<string> executedDirectories = ((SubDirTipForm)sender).ExecutedDirectories;
            // TODO: Replace ExecutedDirectories with ExecutedIDLs.
            List<byte[]> executedIDLs = executedDirectories.Select(path => {
                using(IDLWrapper wrapper = new IDLWrapper(path)) {
                    return wrapper.IDL;
                }
            }).ToList();
            e.HRESULT = iContextMenu2_Desktop.Open(executedIDLs, e.IsKey ? e.Point : MousePosition, ((SubDirTipForm)sender).Handle);
        }

        #endregion


        #region ---------- Settings ----------

        private void ReadSetting() {
            lstItemOrder.Clear();
            lstItemOrder.Add(QTUtility.ValidateMinMax(Config.Desktop.FirstItem, 0, ITEMTYPE_COUNT - 1));
            lstItemOrder.Add(QTUtility.ValidateMinMax(Config.Desktop.SecondItem, 0, ITEMTYPE_COUNT - 1));
            lstItemOrder.Add(QTUtility.ValidateMinMax(Config.Desktop.ThirdItem, 0, ITEMTYPE_COUNT - 1));
            lstItemOrder.Add(QTUtility.ValidateMinMax(Config.Desktop.FourthItem, 0, ITEMTYPE_COUNT - 1));
            for(int i = 0; i < ITEMTYPE_COUNT; i++) {
                if(!lstItemOrder.Contains(i)) {
                    lstItemOrder.Add(i);
                }
            }
            ExpandState[0] = Config.Desktop.GroupExpanded;
            ExpandState[1] = Config.Desktop.RecentTabExpanded;
            ExpandState[2] = Config.Desktop.ApplicationExpanded;
            ExpandState[3] = Config.Desktop.RecentFileExpanded;
        }

        private void SaveSetting() {
            Config.Desktop.FirstItem = lstItemOrder[0];
            Config.Desktop.SecondItem = lstItemOrder[1];
            Config.Desktop.ThirdItem = lstItemOrder[2];
            Config.Desktop.FourthItem = lstItemOrder[3];
            Config.Desktop.GroupExpanded = ExpandState[0];
            Config.Desktop.RecentTabExpanded = ExpandState[1];
            Config.Desktop.ApplicationExpanded = ExpandState[2];
            Config.Desktop.RecentFileExpanded = ExpandState[3];
            Config.Desktop.TaskBarDblClickEnabled = tsmiTaskBar.Checked;
            Config.Desktop.DesktopDblClickEnabled = tsmiDesktop.Checked;
            Config.Desktop.LockMenu = tsmiLockItems.Checked;
            Config.Desktop.TitleBackground = tsmiVSTitle.Checked;
            Config.Desktop.IncludeGroup = tsmiOnGroup.Checked;
            Config.Desktop.IncludeRecentTab = tsmiOnHistory.Checked;
            Config.Desktop.IncludeApplication = tsmiOnUserApps.Checked;
            Config.Desktop.IncludeRecentFile = tsmiOnRecentFile.Checked;
            Config.Desktop.OneClickMenu = tsmiOneClick.Checked;
            Config.Desktop.OneClickMenuOnDesktop = tsmiOneClickDesktop.Checked;
            Config.Desktop.EnableAppShortcuts = tsmiAppKeys.Checked;
            Config.Desktop.Width = Width;
            ConfigManager.WriteConfig(true);
        }

        private void contextMenuForSetting_ItemClicked(object sender, ToolStripItemClickedEventArgs e) {
            if(e.ClickedItem is ToolStripSeparator)
                return;

            if(e.ClickedItem == tsmiTaskBar) {
                tsmiTaskBar.Checked = !tsmiTaskBar.Checked;
            }
            else if(e.ClickedItem == tsmiDesktop) {
                tsmiDesktop.Checked = !tsmiDesktop.Checked;
            }
            else if(e.ClickedItem == tsmiLockItems) {
                tsmiLockItems.Checked = !tsmiLockItems.Checked;

                contextMenu.ReorderEnabled =
                        ddmrGroups.ReorderEnabled = !tsmiLockItems.Checked;
                // todo
                //ddmrUserapps.SetChildrenReorderEnabled(!tsmiLockItems.Checked);
            }

            else if(e.ClickedItem == tsmiOnGroup) {
                tsmiOnGroup.Checked = !tsmiOnGroup.Checked;

                lstRefreshRequired[ITEMINDEX_GROUP] = true;
            }
            else if(e.ClickedItem == tsmiOnHistory) {
                tsmiOnHistory.Checked = !tsmiOnHistory.Checked;

                lstRefreshRequired[ITEMINDEX_RECENTTAB] = true;
            }
            else if(e.ClickedItem == tsmiOnUserApps) {
                tsmiOnUserApps.Checked = !tsmiOnUserApps.Checked;

                lstRefreshRequired[ITEMINDEX_APPLAUNCHER] = true;
            }
            else if(e.ClickedItem == tsmiOnRecentFile) {
                tsmiOnRecentFile.Checked = !tsmiOnRecentFile.Checked;

                lstRefreshRequired[ITEMINDEX_RECENTFILE] = true;
            }

            else if(e.ClickedItem == tsmiVSTitle) {
                tsmiVSTitle.Checked = !tsmiVSTitle.Checked;

                TitleMenuItem.DrawBackground = tsmiVSTitle.Checked;
                ApplySkinRenderer();
            }
            else if(e.ClickedItem == tsmiOneClick) {
                tsmiOneClick.Checked = !tsmiOneClick.Checked;
            }
            else if(e.ClickedItem == tsmiOneClickDesktop) {
                tsmiOneClickDesktop.Checked = !tsmiOneClickDesktop.Checked;
            }
            else if(e.ClickedItem == tsmiTitleImage) {
                // After the menu has closed: the dialog would otherwise sit under it.
                BeginInvoke(new MethodInvoker(ChooseTitleImage));
                return;
            }
            else if(e.ClickedItem == tsmiTitleImageNone) {
                Config.Desktop.TitleImageFile = "";
                TitleMenuItem.SetSkin("", Config.Desktop.TitleImageSizingMargin);
                ApplySkinRenderer();
            }
            else if(e.ClickedItem == tsmiOpacity) {
                return;
            }
            else if(e.ClickedItem == tsmiAppKeys) {
                tsmiAppKeys.Checked = !tsmiAppKeys.Checked;
            }

            SaveSetting();
        }

        // After Options > Apply (ConfigManager.UpdateConfig, in every process).
        internal static void OnConfigUpdated() {
            QTDesktopTool tool = desktopHookOwner;
            if(tool == null || !tool.IsHandleCreated) return;
            try {
                tool.BeginInvoke(new MethodInvoker(tool.ReloadSettings));
            }
            catch(Exception ex) {
                QTUtility2.MakeErrorLog(ex, "QTDesktopTool.OnConfigUpdated");
            }
        }

        private void ReloadSettings() {
            ReadSetting();
            tsmiTaskBar.Checked = Config.Desktop.TaskBarDblClickEnabled;
            tsmiDesktop.Checked = Config.Desktop.DesktopDblClickEnabled;
            tsmiOneClickDesktop.Checked = Config.Desktop.OneClickMenuOnDesktop;
            tsmiLockItems.Checked = Config.Desktop.LockMenu;
            tsmiVSTitle.Checked = Config.Desktop.TitleBackground;
            tsmiOnGroup.Checked = Config.Desktop.IncludeGroup;
            tsmiOnHistory.Checked = Config.Desktop.IncludeRecentTab;
            tsmiOnUserApps.Checked = Config.Desktop.IncludeApplication;
            tsmiOnRecentFile.Checked = Config.Desktop.IncludeRecentFile;
            tsmiOneClick.Checked = Config.Desktop.OneClickMenu;
            tsmiAppKeys.Checked = Config.Desktop.EnableAppShortcuts;
            TitleMenuItem.DrawBackground = tsmiVSTitle.Checked;
            TitleMenuItem.SetSkin(Config.Desktop.TitleImageFile, Config.Desktop.TitleImageSizingMargin);
            ApplyMenuOpacity();
            ApplySkinRenderer();
            for(int i = 0; i < lstRefreshRequired.Count; i++) lstRefreshRequired[i] = true;
        }

        private void tsmiOpacity_DropDownItemClicked(object sender, ToolStripItemClickedEventArgs e) {
            if(!(e.ClickedItem.Tag is int)) return;
            Config.Desktop.MenuOpacity = (int)e.ClickedItem.Tag * 255 / 100;
            ApplyMenuOpacity();
            SaveSetting();
        }

        private void ApplyMenuOpacity() {
            double opacity = Math.Max(0.2, Math.Min(1.0, Config.Desktop.MenuOpacity / 255.0));
            foreach(ToolStripDropDown dropDown in new ToolStripDropDown[] { contextMenu, ddmrGroups, ddmrHistory, ddmrUserapps, ddmrRecentFile }) {
                if(dropDown != null) dropDown.Opacity = opacity;
            }
        }

        // A 2048 desktop tool image. 2048 skin files carry their sizing margin in the name, as in
        // "..._Desktop_{1, 1, 1, 1}.png" (left, top, right, bottom).
        private void ChooseTitleImage() {
            try {
                using(System.Windows.Forms.OpenFileDialog ofd = new System.Windows.Forms.OpenFileDialog()) {
                    ofd.Title = QTUtility.IsJapanese ? "デスクトップ メニューの見出しの画像" : "Image for the desktop menu's title rows";
                    ofd.Filter = (QTUtility.IsJapanese ? "画像" : "Images") + " (*.png;*.bmp;*.gif;*.jpg)|*.png;*.bmp;*.gif;*.jpg";
                    string current = Config.Desktop.TitleImageFile;
                    if(current.Length > 0 && File.Exists(current)) {
                        ofd.InitialDirectory = Path.GetDirectoryName(current);
                        ofd.FileName = Path.GetFileName(current);
                    }
                    else {
                        ofd.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                    }
                    PInvoke.SetForegroundWindow(fHostedWithoutTaskbar ? foregroundHolder.Handle : hwndShellTray);
                    if(ofd.ShowDialog() != DialogResult.OK) return;
                    Padding margin = new Padding(1);
                    Match m = Regex.Match(Path.GetFileNameWithoutExtension(ofd.FileName), @"\{\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\}");
                    if(m.Success) {
                        margin = new Padding(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                                int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value));
                    }
                    if(!TitleMenuItem.SetSkin(ofd.FileName, margin)) {
                        MessageBox.Show(QTUtility.IsJapanese
                                ? "この画像は使えません。2048 のデスクトップ ツール用の画像（左に 16 px の記号の列、右に通常とマウスを乗せたときの背景を上下に並べたもの）を選んでください。"
                                : "This image can't be used. Choose a 2048 desktop tool image: a 16 px column of signs on the left, and the normal and hot backgrounds one above the other on the right.",
                                "QTTabBar");
                        TitleMenuItem.SetSkin(Config.Desktop.TitleImageFile, Config.Desktop.TitleImageSizingMargin);
                        return;
                    }
                    Config.Desktop.TitleImageFile = ofd.FileName;
                    Config.Desktop.TitleImageSizingMargin = margin;
                    if(!tsmiVSTitle.Checked) {
                        // The image is the title rows' background, which this switch turns on.
                        tsmiVSTitle.Checked = true;
                        TitleMenuItem.DrawBackground = true;
                    }
                    ApplySkinRenderer();
                    SaveSetting();
                }
            }
            catch(Exception ex) {
                QTUtility2.MakeErrorLog(ex, "QTDesktopTool.ChooseTitleImage");
            }
        }

        private void RefreshStringResources() {
            string[] ResTaskbar = QTUtility.TextResourcesDic["TaskBar_Menu"];

            tsmiTaskBar.Text = ResTaskbar[0];
            tsmiDesktop.Text = ResTaskbar[1];
            tsmiLockItems.Text = ResTaskbar[2];
            tsmiVSTitle.Text = ResTaskbar[3];
            tsmiOneClick.Text = ResTaskbar[4];
            tsmiOneClickDesktop.Text = QTUtility.IsJapanese ? "デスクトップ (1 クリック)" : "Desktop (one click)";
            tsmiTitleImage.Text = QTUtility.IsJapanese ? "見出しの画像..." : "Title image...";
            tsmiTitleImageNone.Text = QTUtility.IsJapanese ? "見出しの画像を使わない" : "No title image";
            tsmiOpacity.Text = QTUtility.IsJapanese ? "不透明度" : "Opacity";
            tsmiAppKeys.Text = ResTaskbar[5];

            string[] titles = QTUtility.TextResourcesDic["TaskBar_Titles"];

            tsmiOnGroup.Text =
                    tmiLabel_Group.Text =
                            tmiGroup.Text = titles[0];

            tsmiOnHistory.Text =
                    tmiHistory.Text =
                            tmiLabel_History.Text = titles[1];

            tsmiOnUserApps.Text =
                    tmiUserApp.Text =
                            tmiLabel_UserApp.Text = titles[2];

            tsmiOnRecentFile.Text =
                    tmiRecentFile.Text =
                            tmiLabel_RecentFile.Text = titles[3];
        }

        #endregion


        #region ---------- Event Handlers ----------


        private void desktopTool_MouseClick(object sender, MouseEventArgs e) {
            // single click mode
            if(e.Button == MouseButtons.Left && Config.Desktop.OneClickMenu) {
                ShowMenu(MousePosition);
            }
        }

        private void desktopTool_MouseDoubleClick(object sender, MouseEventArgs e) {
            if(e.Button == MouseButtons.Left && !Config.Desktop.OneClickMenu) {
                ShowMenu(MousePosition);
            }
        }


        private void contextMenu_Closing(object sender, ToolStripDropDownClosingEventArgs e) {
            if(fCancelClosing) {
                e.Cancel = true;
                fCancelClosing = false;
            }
            else {
                if(fRootReordered) {
                    fRootReordered = false;

                    List<int> lst = new List<int>();
                    for(int i = 0; i < contextMenu.Items.Count; i++) {
                        if(lst.Count == ITEMTYPE_COUNT)
                            break;

                        ToolStripItem item = contextMenu.Items[i];

                        if(item is TitleMenuItem) {
                            if(item == tmiGroup || item == tmiLabel_Group) {
                                lst.Add(ITEMINDEX_GROUP);
                                continue;
                            }
                            if(item == tmiHistory || item == tmiLabel_History) {
                                lst.Add(ITEMINDEX_RECENTTAB);
                                continue;
                            }
                            if(item == tmiUserApp || item == tmiLabel_UserApp) {
                                lst.Add(ITEMINDEX_APPLAUNCHER);
                                continue;
                            }
                            if(item == tmiRecentFile || item == tmiLabel_RecentFile) {
                                lst.Add(ITEMINDEX_RECENTFILE);
                                continue;
                            }
                        }
                    }
                    if(lst.Count < 4) {
                        foreach(int t in lstItemOrder) {
                            if(!lst.Contains(t)) {
                                lst.Add(t);
                            }
                        }
                    }

                    lstItemOrder.Clear();
                    foreach(int t in lst) {
                        lstItemOrder.Add(t);
                    }

                    SaveSetting();
                }
            }
        }

        private bool fRootReordered;

        private void contextMenu_ReorderFinished(object sender, ToolStripItemClickedEventArgs e) {
            fRootReordered = e.ClickedItem is TitleMenuItem;
            QMenuItem qmi = e.ClickedItem as QMenuItem;
            if(qmi == null) return;

            if(qmi.Genre == MenuGenre.Group) {
                lstGroupItems = contextMenu.Items.Cast<ToolStripItem>().Where(tsi =>
                        (tsi is QMenuItem && ((QMenuItem)tsi).Genre == MenuGenre.Group) ||
                        (tsi is ToolStripSeparator && tsi.Name == TSS_NAME_GRP)).ToList();
                GroupsManager.HandleReorder(lstGroupItems);
            }
            else if(qmi.Genre == MenuGenre.Application) {
                lstUserAppItems = contextMenu.Items.Cast<ToolStripItem>().Where(tsi =>
                    (tsi is QMenuItem && ((QMenuItem)tsi).Genre == MenuGenre.Application) ||
                    (tsi is ToolStripSeparator && tsi.Name == TSS_NAME_APP)).ToList();
                AppsManager.HandleReorder(lstUserAppItems);
            }
        }

        private void dropDowns_ItemClicked(object sender, ToolStripItemClickedEventArgs e) {
            // since menu is created on taskbar thread 
            // this runs on the thread

            TitleMenuItem tmi = e.ClickedItem as TitleMenuItem;
            if(tmi != null) {
                if(tmi.IsOpened) {
                    // Close
                    OnLabelTitleClickedToClose(tmi.Genre);
                }
                else {
                    // Open
                    OnSubMenuTitleClickedToOpen(tmi.Genre);
                }

                return;
            }

            QMenuItem qmi = e.ClickedItem as QMenuItem;
            if(qmi == null) {
                return;
            }
            if(qmi.Target == MenuTarget.VirtualFolder && qmi.HasDropDownItems) {
                return;     // a recent files category: its submenu opens
            }

            if(qmi.Genre == MenuGenre.Group) {
                OpenGroup(qmi.Text);
            }
            else if(qmi.Genre == MenuGenre.History) {
                // MenuUtility.CreateUndoClosedItems gives these a path only.
                using(IDLWrapper idlw = qmi.IDLData != null ? new IDLWrapper(qmi.IDLData) : new IDLWrapper(qmi.Path)) {
                    OpenFolder(idlw);
                }
            }
            else if(qmi.Genre == MenuGenre.Application && qmi.Target == MenuTarget.File) {
                // User apps
                AppsManager.Execute(qmi.MenuItemArguments.App, ShellBrowser);
            }
            else if(qmi.Genre == MenuGenre.RecentFile) {
                // Todo: unify
                try {
                    string toolTipText = e.ClickedItem.ToolTipText ?? "";
                    ProcessStartInfo startInfo = new ProcessStartInfo(toolTipText) {
                        WorkingDirectory = Path.GetDirectoryName(toolTipText),
                        ErrorDialog = true,
                        ErrorDialogParentHandle = Handle
                    };
                    Process.Start(startInfo);
                    RecentFiles.Add(toolTipText);
                }
                catch {
                    QTUtility.SoundPlay();
                }
            }
        }

        private void dropDowns_ItemRightClicked(object sender, ItemRightClickedEventArgs e) {
            QMenuItem qmi = e.ClickedItem as QMenuItem;

            // Is not valid menu item, or Virutal folder, do nothing
            if(qmi == null || qmi.Target == MenuTarget.VirtualFolder) {
                // cancel closing.
                //e.Result = MC.COMMANDID_USERCANCEL; hmm...
                return;
            }

            Point pnt = e.IsKey ? e.Point : MousePosition;

            if(qmi.Genre == MenuGenre.Group) {
                // Group
                MenuUtility.GroupMenu_ItemRightClicked(sender, e);
            }
            else {
                // RecentlyClosed, User apps, Recent files.

                //						menu items can be removed	|	menu items have idl data
                // RecentClosedTab					Y				|				Y
                // User Apps						N				|				N
                // RecentFiles						Y				|				N

                bool fCanRemove = qmi.Genre != MenuGenre.Application;
                const int COMMANDID_REMOVEITEM = 0xffff; // todo: move to const class
                const int COMMANDID_OPENPARENT = 0xfffe;
                // const int COMMANDID_USERCANCEL = 0xfffd;

                using(
                        IDLWrapper idlw = qmi.Genre == MenuGenre.History && qmi.IDLData != null
                                ? new IDLWrapper(qmi.IDLData, false)
                                : new IDLWrapper(qmi.Path)) {
                    e.HRESULT = iContextMenu2.Open(idlw, pnt, ((DropDownMenuReorderable)sender).Handle, fCanRemove);

                    if(e.HRESULT == COMMANDID_OPENPARENT) {
                        using(IDLWrapper idlwParent = idlw.GetParent()) {
                            if(idlwParent.Available) {
                                OpenFolder(idlwParent);
                            }
                        }
                    }
                    else if(e.HRESULT == COMMANDID_REMOVEITEM) {
                        if(qmi.Genre == MenuGenre.History) {
                            StaticReg.ClosedTabHistoryList.Remove(qmi.Path);
                            lstUndoClosedItems.Remove(qmi);
                        }
                        else if(qmi.Genre == MenuGenre.RecentFile) {
                            StaticReg.ExecutedPathsList.Remove(qmi.Path);
                            lstRecentFileItems.Remove(qmi);
                        }
                        qmi.Dispose();
                    }
                }
            }
        }

        private void dropDowns_ReorderFinished(object sender, ToolStripItemClickedEventArgs e) {
            if(sender == ddmrGroups) {
                lstGroupItems.Clear();
                lstGroupItems.AddRange(ddmrGroups.Items.Cast<ToolStripItem>());
                GroupsManager.HandleReorder(lstGroupItems);
            }
            else if(sender == ddmrUserapps) {
                lstUserAppItems.Clear();
                lstUserAppItems.AddRange(ddmrUserapps.Items.Cast<ToolStripItem>());
                AppsManager.HandleReorder(lstUserAppItems);
            }
        }

        private void directoryMenuItems_DoubleClick(object sender, EventArgs e) {
            // DirectoryMenuItem is clicked.
            // It's guaranteed that sender is DirectoryMenuItem.

            string path = ((DirectoryMenuItem)sender).Path;
            if(!Directory.Exists(path)) return;
            try {
                using(var pidl = new IDLWrapper(path)) { // todo: idlize
                    OpenFolder(pidl);    
                }
            }
            catch {
                MessageBox.Show(
                    String.Format(QTUtility.TextResourcesDic["ErrorDialogs"][9], path),
                    QTUtility.TextResourcesDic["ErrorDialogs"][4], 
                    MessageBoxButtons.OK, 
                    MessageBoxIcon.Error
                );
            }
        }


        private void tsmiExperimental_DropDownOpening(object sender, EventArgs e) {
            if(tsmiExperimental.DropDownItems.Count == 1) {
                tsmiExperimental.DropDownItems[0].Dispose();
                tsmiExperimental.DropDownOpening -= tsmiExperimental_DropDownOpening;

                tsmiExperimental.DropDown.SuspendLayout();
                for(int i = 0; i < 4; i++) {
                    tsmiExperimental.DropDown.Items.Add(
                        QTUtility.TextResourcesDic["Desktop"][i]
                    );
                }
                tsmiExperimental.DropDown.ResumeLayout();
            }
        }

        private void tsmiExperimental_DropDownItemClicked(object sender, ToolStripItemClickedEventArgs e) {
            int index = tsmiExperimental.DropDown.Items.IndexOf(e.ClickedItem);
            switch(index) {
                case 0:
                    ShellBrowser.ViewMode = FVM.LIST;
                    break;

                case 1:
                    ShellBrowser.ViewMode = FVM.DETAILS;
                    break;

                case 2:
                    ShellBrowser.ViewMode = FVM.TILE;
                    break;

                case 3:
                    ShellBrowser.ViewMode = FVM.ICON;
                    break;    
            }
        }



        #endregion


        #region ---------- Menu Creation ----------


        private bool[] BuildMenuItems() {
            List<bool> lst = new List<bool> {false, false, false, false};

            // group: rebuilt when the groups changed. They also change outside Options (Create new
            // group, plugins, other processes), and nothing marks that here. Not on every open:
            // the folder checks would block this thread (the taskbar's on Windows 10) each time.
            string groupsNow = GetGroupsSnapshot();
            if(lstRefreshRequired[ITEMINDEX_GROUP] || groupsNow == null || groupsNow != groupsShown) {
                lstRefreshRequired[ITEMINDEX_GROUP] = false;
                groupsShown = null;     // until built

                // clear items
                foreach(ToolStripItem tsi in lstGroupItems) {
                    tsi.Dispose();
                }
                lstGroupItems.Clear();

                if(Config.Desktop.IncludeGroup) {
                    lst[ITEMINDEX_GROUP] = true;
                    lstGroupItems = MenuUtility.CreateGroupItems(null);
                    foreach(var tss in lstGroupItems.OfType<ToolStripSeparator>()) {
                        tss.Name = TSS_NAME_GRP;
                    }
                }
                else {
                    contextMenu.Items.Remove(tmiLabel_Group);
                    contextMenu.Items.Remove(tmiGroup);
                }
                groupsShown = groupsNow;
            }

            // recent tab
            {
                lstRefreshRequired[ITEMINDEX_RECENTTAB] = false;

                // clear items
                foreach(ToolStripItem item in lstUndoClosedItems) {
                    item.Dispose();
                }
                lstUndoClosedItems.Clear();

                if(Config.Desktop.IncludeRecentTab) {
                    lst[ITEMINDEX_RECENTTAB] = true;

                    lstUndoClosedItems = MenuUtility.CreateUndoClosedItems(null);
                }
                else {
                    contextMenu.Items.Remove(tmiLabel_History);
                    contextMenu.Items.Remove(tmiHistory);
                }
            }

            // application launcher
            if(lstRefreshRequired[ITEMINDEX_APPLAUNCHER]) {
                lstRefreshRequired[ITEMINDEX_APPLAUNCHER] = false;

                // clear items
                foreach(ToolStripItem item in lstUserAppItems) {
                    item.Dispose();
                }
                lstUserAppItems.Clear();

                if(Config.Desktop.IncludeApplication) {
                    lst[ITEMINDEX_APPLAUNCHER] = true;

                    lstUserAppItems = MenuUtility.CreateAppLauncherItems(
                            Handle,
                            ShellBrowser,
                            !Config.Desktop.LockMenu,
                            dropDowns_ItemRightClicked,
                            directoryMenuItems_DoubleClick,
                            true);
                }
                else {
                    contextMenu.Items.Remove(tmiLabel_UserApp);
                    contextMenu.Items.Remove(tmiUserApp);
                }
            }

            // recent file: rebuilt when the list changed. RecentFiles.Add (here and in every tab
            // bar) marks nothing here. Not on every open: File.Exists would block this thread each
            // time, and the entries of a drive that is out for the moment would be dropped.
            if(lstRefreshRequired[ITEMINDEX_RECENTFILE] || recentFilesShown == null
                    || GetRecentFilesSnapshot() != recentFilesShown) {
                lstRefreshRequired[ITEMINDEX_RECENTFILE] = false;
                recentFilesShown = null;    // until built

                // clear items
                foreach(ToolStripItem item in lstRecentFileItems) {
                    // a category's submenu is assigned, not auto-generated, so Dispose leaves it
                    ToolStripDropDownItem ddi = item as ToolStripDropDownItem;
                    if(ddi != null && ddi.HasDropDown) ddi.DropDown.Dispose();
                    item.Dispose();
                }
                lstRecentFileItems.Clear();

                if(Config.Desktop.IncludeRecentFile) {
                    lst[ITEMINDEX_RECENTFILE] = true;

                    lstRecentFileItems = MenuUtility.CreateRecentFilesItems(dropDowns_ItemClicked, dropDowns_ItemRightClicked, Handle);
                }
                else {
                    contextMenu.Items.Remove(tmiLabel_RecentFile);
                    contextMenu.Items.Remove(tmiRecentFile);
                }
                recentFilesShown = GetRecentFilesSnapshot();    // after the build, which drops missing files
            }

            return lst.ToArray();
        }

        // What CreateGroupItems builds from: each group's name, startup flag and first folder, and
        // the type of that folder's drive, so that a drive plugged in or out shows or hides its
        // groups. GetDriveType does not touch the media. Null if the groups changed meanwhile.
        private static string GetGroupsSnapshot() {
            try {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach(Group g in GroupsManager.Groups) {
                    sb.Append(g.Name).Append('\n').Append(g.Startup ? '1' : '0');
                    if(g.Paths.Count > 0) {
                        string path = g.Paths[0] ?? "";
                        sb.Append(path).Append('\n');
                        if(path.Length > 1 && path[1] == ':') {
                            try {
                                sb.Append((int)new DriveInfo(path.Substring(0, 1)).DriveType);
                            }
                            catch(ArgumentException) {
                            }
                        }
                    }
                    sb.Append('\0');
                }
                return sb.ToString();
            }
            catch(Exception) {
                return null;
            }
        }

        // What CreateRecentFilesItems builds from: the categories and the recent files.
        // Null if the list changed meanwhile (another thread's RecentFiles.Add).
        private static string GetRecentFilesSnapshot() {
            try {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach(string line in RecentFiles.Lines) {
                    sb.Append(line).Append('\n');
                }
                sb.Append('\0');
                foreach(string path in StaticReg.ExecutedPathsList.ToArray()) {
                    sb.Append(path).Append('\n');
                }
                return sb.ToString();
            }
            catch(Exception) {
                return null;
            }
        }

        private void ShowMenu(Point popUpPoint) {
            // Note:
            //		this method must be executed on Taskbar thread
            //		and set taskbar foreground beforehand.

            contextMenu.SuspendLayout();
            ddmrGroups.SuspendLayout();
            ddmrHistory.SuspendLayout();
            ddmrUserapps.SuspendLayout();
            ddmrRecentFile.SuspendLayout();

            // Off the end while the lists are put in: they go in after the last title item.
            if(tsmiSettings != null) {
                contextMenu.Items.Remove(tssSettings);
                contextMenu.Items.Remove(tsmiSettings);
            }

            // sync texts

            bool[] flags = BuildMenuItems();

            foreach(int index in lstItemOrder) {
                if(flags[index]) {
                    switch(index) {
                        case ITEMINDEX_GROUP:
                            AddMenuItems_Group();
                            break;

                        case ITEMINDEX_RECENTTAB:
                            AddMenuItems_RecentTab();
                            break;

                        case ITEMINDEX_APPLAUNCHER:
                            AddMenuItems_AppLauncher();
                            break;

                        case ITEMINDEX_RECENTFILE:
                            AddMenuItems_RecentFile();
                            break;
                    }
                }
            }

            if(tsmiSettings != null) {
                if(contextMenu.Items.Count > 0) contextMenu.Items.Add(tssSettings);
                contextMenu.Items.Add(tsmiSettings);
            }
            ApplySkinRenderer();

            ddmrUserapps.ResumeLayout();
            ddmrHistory.ResumeLayout();
            ddmrGroups.ResumeLayout();
            ddmrRecentFile.ResumeLayout();
            contextMenu.ResumeLayout();

            if(contextMenu.Items.Count > 0) {
                if(!QTUtility.IsXP) contextMenu.SendToBack();
                contextMenu.Show(popUpPoint);
            }
        }

        private void AddMenuItems_Group() {
            if(ExpandState[ITEMINDEX_GROUP]) {
                // Opened
                contextMenu.Items.Remove(tmiGroup);     // ReloadSettings may have reset ExpandState
                int index = GetInsertionIndex(ITEMINDEX_GROUP);
                contextMenu.InsertItem(index, tmiLabel_Group, MENUKEY_LABEL_GROUP);
                foreach(ToolStripItem item in lstGroupItems) {
                    contextMenu.InsertItem(++index, item, MENUKEY_ITEM_GROUP);
                }
            }
            else {
                // Closed
                contextMenu.Items.Remove(tmiLabel_Group);
                ddmrGroups.AddItemsRange(lstGroupItems.ToArray(), MENUKEY_ITEM_GROUP);
                contextMenu.InsertItem(GetInsertionIndex(ITEMINDEX_GROUP), tmiGroup, MENUKEY_SUBMENUS);
            }
        }

        private void AddMenuItems_RecentTab() {
            if(ExpandState[ITEMINDEX_RECENTTAB]) {
                contextMenu.Items.Remove(tmiHistory);
                int index = GetInsertionIndex(ITEMINDEX_RECENTTAB);
                contextMenu.InsertItem(index, tmiLabel_History, MENUKEY_LABEL_HISTORY);
                foreach(ToolStripItem item in lstUndoClosedItems) {
                    contextMenu.InsertItem(++index, item, MENUKEY_ITEM_HISTORY);
                }
            }
            else {
                contextMenu.Items.Remove(tmiLabel_History);
                ddmrHistory.AddItemsRange(lstUndoClosedItems.ToArray(), MENUKEY_ITEM_HISTORY);
                contextMenu.InsertItem(GetInsertionIndex(ITEMINDEX_RECENTTAB), tmiHistory, MENUKEY_SUBMENUS);
            }
        }

        private void AddMenuItems_AppLauncher() {
            if(ExpandState[ITEMINDEX_APPLAUNCHER]) {
                contextMenu.Items.Remove(tmiUserApp);
                int index = GetInsertionIndex(ITEMINDEX_APPLAUNCHER);
                contextMenu.InsertItem(index, tmiLabel_UserApp, MENUKEY_LABEL_USERAPP);
                foreach(ToolStripItem item in lstUserAppItems) {
                    contextMenu.InsertItem(++index, item, MENUKEY_ITEM_USERAPP);
                }
            }
            else {
                contextMenu.Items.Remove(tmiLabel_UserApp);
                ddmrUserapps.AddItemsRange(lstUserAppItems.ToArray(), MENUKEY_ITEM_USERAPP);
                contextMenu.InsertItem(GetInsertionIndex(ITEMINDEX_APPLAUNCHER), tmiUserApp, MENUKEY_SUBMENUS);
            }
        }

        private void AddMenuItems_RecentFile() {
            if(ExpandState[ITEMINDEX_RECENTFILE]) {
                contextMenu.Items.Remove(tmiRecentFile);
                int index = GetInsertionIndex(ITEMINDEX_RECENTFILE);
                contextMenu.InsertItem(index, tmiLabel_RecentFile, MENUKEY_LABEL_RECENT);
                foreach(ToolStripItem item in lstRecentFileItems) {
                    contextMenu.InsertItem(++index, item, MENUKEY_ITEM_RECENT);
                }
            }
            else {
                contextMenu.Items.Remove(tmiLabel_RecentFile);
                ddmrRecentFile.AddItemsRange(lstRecentFileItems.ToArray(), MENUKEY_ITEM_RECENT);
                contextMenu.InsertItem(GetInsertionIndex(ITEMINDEX_RECENTFILE), tmiRecentFile,
                        MENUKEY_SUBMENUS);
            }
        }

        private int GetInsertionIndex(int ITEMINDEX) {
            int prev = -1;
            for(int i = 0; i < lstItemOrder.Count; i++) {
                if(lstItemOrder[i] == ITEMINDEX) {
                    if(i != 0) {
                        prev = lstItemOrder[i - 1];
                    }
                    break;
                }
            }

            if(prev == -1) {
                return 0;
            }
            else {
                for(int i = 0; i < contextMenu.Items.Count; i++) {
                    TitleMenuItem titleItem = contextMenu.Items[i] as TitleMenuItem;
                    if(titleItem != null) {
                        if(GenreToInt32(titleItem.Genre) == prev) {
                            // previous item found
                            for(int j = i + 1; j < contextMenu.Items.Count; j++) {
                                if(contextMenu.Items[j] is TitleMenuItem) {
                                    return j;
                                }
                            }

                            return contextMenu.Items.Count;
                        }
                    }
                }

                // previsous items not found...
                return GetInsertionIndex(prev);
            }
        }

        private static int GenreToInt32(MenuGenre genre) {
            switch(genre) {
                default:
                case MenuGenre.Group:
                    return ITEMINDEX_GROUP;

                case MenuGenre.History:
                    return ITEMINDEX_RECENTTAB;

                case MenuGenre.Application:
                    return ITEMINDEX_APPLAUNCHER;

                case MenuGenre.RecentFile:
                    return ITEMINDEX_RECENTFILE;
            }
        }



        private void OnLabelTitleClickedToClose(MenuGenre genre) {
            int labelIndex = GenreToInt32(genre);

            ExpandState[labelIndex] = !ExpandState[labelIndex];
            fCancelClosing = true;

            ToolStripMenuItem labelToRemove;
            List<ToolStripItem> listToRemove;
            ToolStripMenuItem itemToAdd;
            string key;

            if(labelIndex == 0) {
                labelToRemove = tmiLabel_Group;
                listToRemove = lstGroupItems;
                itemToAdd = tmiGroup;
                key = MENUKEY_ITEM_GROUP;
            }
            else if(labelIndex == 1) {
                labelToRemove = tmiLabel_History;
                listToRemove = lstUndoClosedItems;
                itemToAdd = tmiHistory;
                key = MENUKEY_ITEM_HISTORY;
            }
            else if(labelIndex == 2) {
                labelToRemove = tmiLabel_UserApp;
                listToRemove = lstUserAppItems;
                itemToAdd = tmiUserApp;
                key = MENUKEY_ITEM_USERAPP;
            }
            else //if( labelIndex == 3 )
            {
                labelToRemove = tmiLabel_RecentFile;
                listToRemove = lstRecentFileItems;
                itemToAdd = tmiRecentFile;
                key = MENUKEY_ITEM_RECENT;
            }

            int index = contextMenu.Items.IndexOf(labelToRemove);

            contextMenu.SuspendLayout();

            contextMenu.Items.Remove(labelToRemove);
            foreach(ToolStripItem tsi in listToRemove) {
                contextMenu.Items.Remove(tsi);
            }

            contextMenu.InsertItem(index, itemToAdd, MENUKEY_SUBMENUS);

            ((DropDownMenuReorderable)itemToAdd.DropDown).AddItemsRange(listToRemove.ToArray(), key);


            contextMenu.ResumeLayout();
            SaveSetting();

        }

        private void OnSubMenuTitleClickedToOpen(MenuGenre genre) {
            int menuIndex = 0;
            switch(genre) {
                case MenuGenre.Group:
                    menuIndex = 0;
                    break;
                case MenuGenre.History:
                    menuIndex = 1;
                    break;
                case MenuGenre.Application:
                    menuIndex = 2;
                    break;
                case MenuGenre.RecentFile:
                    menuIndex = 3;
                    break;
            }

            ExpandState[menuIndex] = !ExpandState[menuIndex];
            fCancelClosing = true;

            ToolStripMenuItem itemToRemove;
            ToolStripMenuItem labelToAdd;
            List<ToolStripItem> listToAdd;
            string key;

            if(menuIndex == 0) {
                itemToRemove = tmiGroup;
                labelToAdd = tmiLabel_Group;
                listToAdd = lstGroupItems;
                key = MENUKEY_ITEM_GROUP;
            }
            else if(menuIndex == 1) {
                itemToRemove = tmiHistory;
                labelToAdd = tmiLabel_History;
                listToAdd = lstUndoClosedItems;
                key = MENUKEY_ITEM_HISTORY;
            }
            else if(menuIndex == 2) {
                itemToRemove = tmiUserApp;
                labelToAdd = tmiLabel_UserApp;
                listToAdd = lstUserAppItems;
                key = MENUKEY_ITEM_USERAPP;
            }
            else //if( menuIndex == 3 )
            {
                itemToRemove = tmiRecentFile;
                labelToAdd = tmiLabel_RecentFile;
                listToAdd = lstRecentFileItems;
                key = MENUKEY_ITEM_RECENT;
            }

            itemToRemove.DropDown.Hide();

            contextMenu.SuspendLayout();

            int index = contextMenu.Items.IndexOf(itemToRemove);
            contextMenu.Items.Remove(itemToRemove);

            contextMenu.InsertItem(index, labelToAdd, MENUKEY_LABELS + menuIndex);

            foreach(ToolStripItem tsi in listToAdd) {
                contextMenu.InsertItem(++index, tsi, key);
            }

            contextMenu.ResumeLayout();
            SaveSetting();

        }

        /* todo: hmm, this looks like it could be useful later.
         * 
        private SubDirTipForm CreateSubDirTip() {
            // creates menu drop down for real folder contained application menu drop down
            // runs on TaskBar thread

            if(subDirTip_TB == null) {
                subDirTip_TB = new SubDirTipForm(Handle, hwndShellTray, false);
                subDirTip_TB.MenuItemClicked += subDirTip_MenuItemClicked;
                subDirTip_TB.MultipleMenuItemsClicked += subDirTip_MultipleMenuItemsClicked;
                subDirTip_TB.MenuItemRightClicked += subDirTip_MenuItemRightClicked;
                subDirTip_TB.MultipleMenuItemsRightClicked += subDirTip_MultipleMenuItemsRightClicked;
            }
            return subDirTip_TB;
        }*/

        #endregion


        #region ---------- Menu actions ----------


        private void OpenGroup(string group) {
            OpenGroup(group, ModifierKeys == Keys.Control);
        }

        private void OpenGroup(string group, bool fForceNewWindow) {
            if(!fForceNewWindow && Config.Window.CaptureNewWindows && InstanceManager.GetTotalInstanceCount() > 0) {
                QTUtility2.log("BeginInvokeMain OpenGroup");
                InstanceManager.BeginInvokeMain(tabbar => tabbar.OpenGroup(@group, false));
            }
            else {
                Group g = GroupsManager.GetGroup(group);
                if(g == null || g.Paths.Count == 0) return;
                StaticReg.CreateWindowGroup = group;
                using(var pidl = new IDLWrapper(g.Paths[0])) {
                    // todo: ensure it gets locked and what not
                    OpenWindow(pidl);
                }                
            }
        }

        private static void OpenWindow(IDLWrapper pidl) {
            const int SW_SHOWNORMAL = 1;
            const int SEE_MASK_IDLIST = 0x00000004;
            SHELLEXECUTEINFO sei = new SHELLEXECUTEINFO {
                cbSize = Marshal.SizeOf(typeof(SHELLEXECUTEINFO)),
                nShow = SW_SHOWNORMAL,
                fMask = SEE_MASK_IDLIST,
                lpIDList = pidl.PIDL
            };
            PInvoke.ShellExecuteEx(ref sei);
        }

        private void OpenFolder(IDLWrapper pidl, bool fForceTab = false) {
            OpenFolders(new List<byte[]> { pidl.IDL }, fForceTab);
        }

        private static void OpenFolders(List<byte[]> lstIDLs, bool fForceTab = false) {
            if(lstIDLs.Count == 0) return;
            // As tabs of the tabbed window used last, in whatever Explorer process it is, the way a
            // folder that another program opens gets there (InstanceManager.SendOpenTab).
            if((fForceTab || Config.Window.CaptureNewWindows) && ModifierKeys != Keys.Control) {
                IntPtr hwndFrame;
                IntPtr hwndTabBar = InstanceManager.FindOtherTabBarWindow(IntPtr.Zero, true, out hwndFrame);
                if(hwndTabBar != IntPtr.Zero) {
                    bool sent = false;
                    foreach(byte[] idl in lstIDLs) {
                        string path;
                        using(IDLWrapper idlw = new IDLWrapper(idl)) {
                            path = idlw.Path;
                        }
                        if(!string.IsNullOrEmpty(path) && InstanceManager.SendOpenTab(hwndTabBar, path, null, false)) {
                            sent = true;
                        }
                    }
                    if(sent) {
                        PInvoke.SetForegroundWindow(hwndFrame);
                        return;
                    }
                }
            }
            if((fForceTab || Config.Window.CaptureNewWindows) && InstanceManager.GetTotalInstanceCount() > 0) {
                InstanceManager.BeginInvokeMain(tabbar => {
                    bool first = true;
                    foreach(byte[] idl in lstIDLs) {
                        using(var idlw = new IDLWrapper(idl)) {
                            tabbar.OpenNewTab(idlw, !first);    
                        }
                        first = false;
                        // todo: bring to front
                    }
                });
            }
            else {
                StaticReg.CreateWindowIDLs.Assign(lstIDLs.Skip(1));
                using(IDLWrapper idlw = new IDLWrapper(lstIDLs[0])) {
                    OpenWindow(idlw);
                }
            }
        }

        private void DoFileTools(int index) {
            // desktop thread

            // 0	copy path
            // 1	copy name
            // 2	copy path current
            // 3	copy name current
            // 4	file hash
            // 5	show SubDirTip for selected folder
            // 6	copy file hash

            try {
                if(index == 2 || index == 3) {
                    // Send desktop path/name to Clipboard.
                    string str = String.Empty;
                    if(index == 2) {
                        str = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    }
                    else {
                        byte[] idl = new byte[] {0, 0};
                        using(IDLWrapper idlw = new IDLWrapper(idl)) {
                            if(idlw.Available) {
                                str = idlw.DisplayName;
                            }
                        }
                    }

                    if(str.Length > 0) {
                        QTUtility2.SetStringClipboard(str);
                    }
                    return;
                }

                // File Hash
                if(index == 4 || index == 6) {
                    List<string> lstPaths = new List<string>();
                    foreach(IDLWrapper idlw in ShellBrowser.GetItems(true)) {
                        if(idlw.IsLink) {
                            string pathLinkTarget = ShellMethods.GetLinkTargetPath(idlw.Path);
                            if(File.Exists(pathLinkTarget)) {
                                lstPaths.Add(pathLinkTarget);
                            }
                        }
                        else if(idlw.IsFileSystemFile) {
                            lstPaths.Add(idlw.Path);
                        }   
                    }

                    /* TODO
                    if(index == 4) {
                        FileHashComputer.ShowForm(lstPaths.ToArray());
                    }
                    else {
                        FileHashComputer.GetForPath(lstPaths, hwndListView);
                    }*/
                    return;
                }


                // Show subdirtip.
                if(index == 5) {
                    slvDesktop.ShowAndClickSubDirTip();
                    return;
                }

                // Copy name/path
                if(index == 0 || index == 1) {
                    string str = ShellBrowser.GetItems(true)
                            .Select(idlw => index == 0 ? idlw.ParseName : idlw.DisplayName)
                            .StringJoin(Environment.NewLine);
                    if(str.Length > 0) QTUtility2.SetStringClipboard(str);
                }
            }
            catch(Exception ex) {
                QTUtility2.MakeErrorLog(ex);
            }
        }


        #endregion


        #region ---------- Inner Classes ----------

        // The item rows of the desktop menus in the skin's colors: its title background a shade
        // lighter (or darker) behind the items, its hot image behind the selected item.
        private sealed class SkinMenuRenderer : ToolStripSystemRenderer {
            private static Color Mix(Color a, Color b, double f) {
                return Color.FromArgb(
                        (int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f), (int)(a.B + (b.B - a.B) * f));
            }

            private static Color Back { get { return Mix(TitleMenuItem.SkinBackColor, TitleMenuItem.SkinTextColor, 0.07); } }

            // Menus that open from these items (folders, application folders) get the same look.
            private void Spread(ToolStripItem item) {
                ToolStripDropDownItem dropDownItem = item as ToolStripDropDownItem;
                if(dropDownItem != null && dropDownItem.HasDropDownItems && dropDownItem.DropDown.Renderer != this
                        && !(dropDownItem.DropDown is ContextMenuStripEx)) {
                    dropDownItem.DropDown.Renderer = this;
                }
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
                using(SolidBrush brush = new SolidBrush(Back)) {
                    e.Graphics.FillRectangle(brush, e.AffectedBounds);
                }
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
                using(Pen pen = new Pen(Mix(TitleMenuItem.SkinBackColor, TitleMenuItem.SkinTextColor, 0.25))) {
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                }
            }

            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) {
                using(SolidBrush brush = new SolidBrush(Back)) {
                    e.Graphics.FillRectangle(brush, e.AffectedBounds);
                }
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
                Spread(e.Item);
                if(e.Item.Selected && e.Item.Enabled) {
                    TitleMenuItem.DrawSkinBackground(e.Graphics, new Rectangle(2, 0, e.Item.Width - 3, e.Item.Height), true);
                }
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
                if(!e.Item.Enabled) {
                    e.TextColor = Mix(TitleMenuItem.SkinBackColor, TitleMenuItem.SkinTextColor, 0.45);
                }
                else {
                    e.TextColor = e.Item.Selected ? TitleMenuItem.SkinTextHotColor : TitleMenuItem.SkinTextColor;
                }
                if(e.Item.RightToLeft == RightToLeft.No) {
                    Rectangle textRectangle = e.TextRectangle;
                    textRectangle.X -= 6;   // as VistaMenuRenderer, so that the rows keep their layout
                    e.TextRectangle = textRectangle;
                }
                e.TextFormat |= TextFormatFlags.NoPrefix;
                base.OnRenderItemText(e);
            }

            protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e) {
                QMenuItem item = e.Item as QMenuItem;
                if(item != null && item.IsCut && e.ImageRectangle != Rectangle.Empty && e.Image != null) {
                    ColorMatrix matrix = new ColorMatrix { Matrix33 = 0.5f };
                    using(ImageAttributes attributes = new ImageAttributes()) {
                        attributes.SetColorMatrix(matrix);
                        Size size = e.Image.Size;
                        e.Graphics.DrawImage(e.Image, e.ImageRectangle, 0, 0, size.Width, size.Height, GraphicsUnit.Pixel, attributes);
                    }
                    return;
                }
                base.OnRenderItemImage(e);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) {
                e.ArrowColor = e.Item.Enabled
                        ? (e.Item.Selected ? TitleMenuItem.SkinTextHotColor : TitleMenuItem.SkinTextColor)
                        : Mix(TitleMenuItem.SkinBackColor, TitleMenuItem.SkinTextColor, 0.45);
                base.OnRenderArrow(e);
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) {
                int y = e.Item.Height / 2;
                using(Pen pen = new Pen(Mix(TitleMenuItem.SkinBackColor, TitleMenuItem.SkinTextColor, 0.2))) {
                    e.Graphics.DrawLine(pen, 4, y, e.Item.Width - 4, y);
                }
            }
        }

        private SkinMenuRenderer skinRenderer;
        private ToolStripRenderer defaultMenuRenderer;

        // The skin renderer on the desktop menus while a title image is in use and drawn.
        private void ApplySkinRenderer() {
            if(contextMenu == null) return;
            if(defaultMenuRenderer == null) defaultMenuRenderer = contextMenu.Renderer;
            bool fSkin = TitleMenuItem.HasSkin && tsmiVSTitle.Checked;
            if(fSkin && skinRenderer == null) skinRenderer = new SkinMenuRenderer();
            ToolStripRenderer renderer = fSkin ? (ToolStripRenderer)skinRenderer : defaultMenuRenderer;
            foreach(ToolStripDropDown dropDown in new ToolStripDropDown[] { contextMenu, ddmrGroups, ddmrHistory, ddmrUserapps, ddmrRecentFile }) {
                if(dropDown != null) SetRenderer(dropDown, renderer, 0);
            }
        }

        private static void SetRenderer(ToolStripDropDown dropDown, ToolStripRenderer renderer, int depth) {
            if(dropDown.Renderer != renderer) dropDown.Renderer = renderer;
            if(depth > 8) return;
            foreach(ToolStripItem item in dropDown.Items) {
                ToolStripDropDownItem dropDownItem = item as ToolStripDropDownItem;
                if(dropDownItem != null && dropDownItem.HasDropDownItems && !(dropDownItem.DropDown is ContextMenuStripEx)) {
                    SetRenderer(dropDownItem.DropDown, renderer, depth + 1);
                }
            }
        }

        private sealed class TitleMenuItem : ToolStripMenuItem {
            private static StringFormat sf;
            private static Bitmap bmpTitle;
            public static bool DrawBackground { private get; set; }

            // 2048 desktop tool image: on the left a 16 px column of signs (top: closed title, below:
            // opened title), on the right the row background, normal above hot, each half the height.
            private const int SkinSignWidth = 16;
            private static Bitmap bmpSkin;
            private static Padding skinMargin;
            private static Color clrSkinText, clrSkinTextHot;
            internal static Color SkinBackColor { get; private set; }
            internal static Color SkinTextColor { get { return clrSkinText; } }
            internal static Color SkinTextHotColor { get { return clrSkinTextHot; } }
            internal static bool HasSkin { get { return bmpSkin != null; } }
            private static bool fSkinSignClosed, fSkinSignOpened;

            // Loads the image; false (and no skin) if the file is missing or not in that layout.
            public static bool SetSkin(string path, Padding margin) {
                Bitmap old = bmpSkin;
                bmpSkin = null;
                if(old != null) old.Dispose();
                if(string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                try {
                    Bitmap bmp;
                    using(FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using(Image img = Image.FromStream(fs)) {
                        bmp = new Bitmap(img);  // a copy: the file stays free
                    }
                    int w = bmp.Width - SkinSignWidth, h = bmp.Height / 2;
                    if(w < 3 || h < 3) {
                        bmp.Dispose();
                        return false;
                    }
                    skinMargin = new Padding(
                            Math.Min(Math.Max(margin.Left, 0), w / 2), Math.Min(Math.Max(margin.Top, 0), h / 2),
                            Math.Min(Math.Max(margin.Right, 0), w / 2), Math.Min(Math.Max(margin.Bottom, 0), h / 2));
                    SkinBackColor = bmp.GetPixel(SkinSignWidth + w / 2, h / 2);
                    clrSkinText = TextColorOn(SkinBackColor);
                    clrSkinTextHot = TextColorOn(bmp.GetPixel(SkinSignWidth + w / 2, h + h / 2));
                    fSkinSignClosed = HasPixels(bmp, new Rectangle(0, 0, SkinSignWidth, Math.Min(16, bmp.Height)));
                    fSkinSignOpened = bmp.Height >= 32 && HasPixels(bmp, new Rectangle(0, 16, SkinSignWidth, 16));
                    bmpSkin = bmp;
                    return true;
                }
                catch(Exception ex) {
                    QTUtility2.MakeErrorLog(ex, "TitleMenuItem.SetSkin");
                    return false;
                }
            }

            private static Color TextColorOn(Color back) {
                return back.R * 299 + back.G * 587 + back.B * 114 < 128000 ? Color.White : Color.Black;
            }

            private static bool HasPixels(Bitmap bmp, Rectangle rct) {
                for(int y = rct.Top; y < rct.Bottom; y++) {
                    for(int x = rct.Left; x < rct.Right; x++) {
                        if(bmp.GetPixel(x, y).A != 0) return true;
                    }
                }
                return false;
            }

            internal static void DrawSkinBackground(Graphics g, Rectangle dst, bool fHot) {
                int w = bmpSkin.Width - SkinSignWidth, h = bmpSkin.Height / 2;
                Rectangle src = new Rectangle(SkinSignWidth, fHot ? h : 0, w, h);
                Padding m = skinMargin;
                int[] sx = { src.Left, src.Left + m.Left, src.Right - m.Right, src.Right };
                int[] sy = { src.Top, src.Top + m.Top, src.Bottom - m.Bottom, src.Bottom };
                int[] dx = { dst.Left, dst.Left + m.Left, dst.Right - m.Right, dst.Right };
                int[] dy = { dst.Top, dst.Top + m.Top, dst.Bottom - m.Bottom, dst.Bottom };
                using(ImageAttributes ia = new ImageAttributes()) {
                    ia.SetWrapMode(WrapMode.TileFlipXY);   // no blurred seams where a part is stretched
                    for(int row = 0; row < 3; row++) {
                        for(int col = 0; col < 3; col++) {
                            int sw = sx[col + 1] - sx[col], sh = sy[row + 1] - sy[row];
                            Rectangle d = Rectangle.FromLTRB(dx[col], dy[row], dx[col + 1], dy[row + 1]);
                            if(sw <= 0 || sh <= 0 || d.Width <= 0 || d.Height <= 0) continue;
                            g.DrawImage(bmpSkin, d, sx[col], sy[row], sw, sh, GraphicsUnit.Pixel, ia);
                        }
                    }
                }
            }

            private Bitmap bmpArrow_Cls, bmpArrow_Opn;
            public MenuGenre Genre { get; private set; }
            public bool IsOpened { get; private set; }

            public TitleMenuItem(MenuGenre genre, bool fOpened) {
                Genre = genre;
                IsOpened = fOpened;

                bmpArrow_Opn = Resources_Image.menuOpen;
                bmpArrow_Cls = Resources_Image.menuClose;

                if(sf == null)
                    Init();
            }

            private static void Init() {
                sf = new StringFormat();
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;

                bmpTitle = Resources_Image.TitleBar;
            }

            protected override void Dispose(bool disposing) {
                if(bmpArrow_Opn != null) {
                    bmpArrow_Opn.Dispose();
                    bmpArrow_Opn = null;
                }
                if(bmpArrow_Cls != null) {
                    bmpArrow_Cls.Dispose();
                    bmpArrow_Cls = null;
                }

                base.Dispose(disposing);
            }

            protected override void OnPaint(PaintEventArgs e) {
                if(DrawBackground && bmpSkin != null) {
                    Rectangle rct = new Rectangle(1, 0, Bounds.Width - 1, Bounds.Height);
                    DrawSkinBackground(e.Graphics, rct, Selected);
                    Color clrText = Selected ? clrSkinTextHot : clrSkinText;
                    if(HasDropDownItems) {
                        int y = Math.Max((rct.Height - 8) / 2, 0);
                        using(SolidBrush sb = new SolidBrush(Color.FromArgb(Selected ? 255 : 160, clrText))) {
                            Point p = new Point(rct.Width - 15, y);
                            e.Graphics.FillPolygon(sb, new[] { p, new Point(p.X, p.Y + 8), new Point(p.X + 4, p.Y + 4) });
                        }
                    }
                    using(SolidBrush sb = new SolidBrush(clrText)) {
                        e.Graphics.DrawString(Text, Font, sb, new RectangleF(34, 2, rct.Width - 34, rct.Height - 2), sf);
                    }
                    // The skin's sign for this state, or none if the skin leaves that place empty.
                    if(IsOpened ? fSkinSignOpened : fSkinSignClosed) {
                        e.Graphics.DrawImage(bmpSkin, new Rectangle(5, 4, 16, 16),
                                new Rectangle(0, IsOpened ? 16 : 0, SkinSignWidth, 16), GraphicsUnit.Pixel);
                    }
                    return;
                }
                if(DrawBackground) {
                    Rectangle rct = new Rectangle(1, 0, Bounds.Width, Bounds.Height);

                    // draw background	100x24
                    e.Graphics.DrawImage(bmpTitle,
                            new Rectangle(new Point(1, 0), new Size(1, Bounds.Height)),
                            new Rectangle(Point.Empty, new Size(1, 24)), GraphicsUnit.Pixel);
                    e.Graphics.DrawImage(bmpTitle,
                            new Rectangle(new Point(2, 0), new Size(Bounds.Width - 3, 1)),
                            new Rectangle(new Point(1, 0), new Size(98, 1)), GraphicsUnit.Pixel);
                    e.Graphics.DrawImage(bmpTitle,
                            new Rectangle(new Point(Bounds.Width - 1, 0), new Size(1, Bounds.Height)),
                            new Rectangle(new Point(99, 0), new Size(1, 24)), GraphicsUnit.Pixel);
                    e.Graphics.DrawImage(bmpTitle,
                            new Rectangle(new Point(2, Bounds.Height - 1), new Size(Bounds.Width - 3, 1)),
                            new Rectangle(new Point(1, 23), new Size(98, 1)), GraphicsUnit.Pixel);
                    e.Graphics.DrawImage(bmpTitle,
                            new Rectangle(new Point(2, 1), new Size(Bounds.Width - 3, Bounds.Height - 2)),
                            new Rectangle(new Point(1, 1), new Size(98, 22)), GraphicsUnit.Pixel);

                    // draw overwrite highlight
                    if(Selected) {
                        SolidBrush sb = new SolidBrush(Color.FromArgb(96, SystemColors.Highlight));
                        e.Graphics.FillRectangle(sb, rct);
                        sb.Dispose();
                    }

                    // draw arrow
                    if(HasDropDownItems) {
                        int y = (rct.Height - 16)/2;
                        if(y < 0)
                            y = 5;
                        else
                            y += 5;

                        using(SolidBrush sb = new SolidBrush(Color.FromArgb(Selected ? 255 : 128, Color.White))) {
                            Point p = new Point(rct.Width - 15, y);
                            Point[] ps = {p, new Point(p.X, p.Y + 8), new Point(p.X + 4, p.Y + 4)};
                            e.Graphics.FillPolygon(sb, ps);
                        }
                    }

                    // draw string
                    e.Graphics.DrawString(Text, Font, Brushes.White,
                            new RectangleF(34, 2, rct.Width - 34, rct.Height - 2), sf);
                }
                else
                    base.OnPaint(e);

                // draw image		//Resources_Image.menuOpen : Resources_Image.menuClose,
                e.Graphics.DrawImage(IsOpened ? bmpArrow_Cls : bmpArrow_Opn, new Rectangle(5, 4, 16, 16));
            }

            protected override Point DropDownLocation {
                get {
                    // show dropdown in the screen where parent dropdown is contained.
                    // multi monitor support...

                    Point pnt = base.DropDownLocation;

                    if(pnt != Point.Empty && HasDropDownItems) {
                        ToolStrip tsOwner = Owner;
                                // this ToolStrip must be ToolStripDropDown. not MenuStrip or something.
                        if(tsOwner != null && !Screen.FromPoint(tsOwner.Bounds.Location).Bounds.Contains(pnt)) {
                            pnt.X = tsOwner.Bounds.X - DropDown.Width;
                        }
                    }

                    return pnt;
                }
            }
        }

        #endregion


        #region ---------- IDeskBand2 members ----------

        public void CanRenderComposited(out bool pfCanRenderComposited) {
            pfCanRenderComposited = true;
        }

        public void SetCompositionState(bool fCompositionEnabled) {
        }

        public void GetCompositionState(out bool pfCompositionEnabled) {
            pfCompositionEnabled = true;
        }

        #endregion


        #region ---------- Register / Unregister ----------


        [ComRegisterFunction]
        private static void Register(Type t) {
            // todo: localize?
            const string strDesktopTool = "QTTab Desktop Tool";

            // CLSID
            using(RegistryKey rkClass = Registry.ClassesRoot.CreateSubKey(@"CLSID\" + t.GUID.ToString("B"))) {
                rkClass.SetValue(null, strDesktopTool);
                rkClass.SetValue("MenuText", strDesktopTool);
                rkClass.SetValue("HelpText", strDesktopTool);
                rkClass.CreateSubKey(@"Implemented Categories\{00021492-0000-0000-C000-000000000046}");
            }
        }

        [ComUnregisterFunction]
        private static void Unregister(Type t) {
            try {
                using(RegistryKey rkClass = Registry.ClassesRoot.CreateSubKey(@"CLSID")) {
                    rkClass.DeleteSubKeyTree(t.GUID.ToString("B"));
                }
            }
            catch (Exception e)
            {
                QTUtility2.MakeErrorLog(e, "Unregister");
            }
        }

        #endregion

    }
}
