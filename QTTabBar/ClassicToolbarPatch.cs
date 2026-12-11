//    This file is part of QTTabBar, a shell extension for Microsoft
//    Windows Explorer.
//    Copyright (C) 2007-2026  Quizo, Paul Accisano, indiff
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
using System.Runtime.InteropServices;
using System.Text;
using BandObjectLib;
using Microsoft.Win32;
using QTTabBarLib.Interop;
using SHDocVw;

namespace QTTabBarLib {
    // Windows 11 build 26300.10248 (December 2026) stopped creating Explorer's classic Internet
    // toolbar, the rebar QTTabBar's bars dock into. CShellBrowser::_InitializeBrowserState creates it
    // only when ExplorerFrame!ShouldHideITBar() returns false. Up to 26300.9974 that function hid the
    // toolbar only while feature 55063786 was on; in 10248 that feature is retired and the function
    // hides it everywhere except in the Control Panel host. No feature flag brings it back.
    //
    // This patches that one decision in the current Explorer process: the function's final
    // "mov al,1" becomes "xor al,al", so it returns false as it did with 55063786 off. It is applied
    // only when the whole function matches the 10248 code exactly once in ExplorerFrame.dll; any
    // other build is left untouched. HKCU\Software\QTTabBar PatchClassicToolbar = 0 turns it off.
    //
    // It is applied by the desktop menu in the shell process at sign-in, before the first folder
    // window, and by AutoLoader in every window. A window whose toolbar was decided before the patch
    // has none; once shown it is opened again in a new window and closed (ReopenIfNoToolbar).
    internal static class ClassicToolbarPatch {
        // ShouldHideITBar in ExplorerFrame.dll 10.0.26100.10248; -1 masks relative addresses.
        private static readonly int[] Pattern = {
            0x40, 0x53, 0x48, 0x83, 0xEC, 0x20, 0x48, 0x8D, 0x0D, -1, -1, -1, -1, 0xE8, -1, -1, -1, -1,
            0x84, 0xC0, 0x74, -1, 0xE8, -1, -1, -1, -1, 0x80, 0x3D, -1, -1, -1, -1, 0x00, 0x8A, 0xD8,
            0x88, 0x44, 0x24, 0x30, 0x75, -1, 0x48, 0x8D, 0x4C, 0x24, 0x30, 0xC6, 0x05, -1, -1, -1, -1,
            0x01, 0xE8, -1, -1, -1, -1, 0x84, 0xDB, 0x74, -1, 0x32, 0xC0, 0xEB, 0x02, 0xB0, 0x01,
            0x48, 0x83, 0xC4, 0x20, 0x5B, 0xC3
        };
        private const int PatchOffset = 67;     // "mov al,1" (B0 01) -> "xor al,al" (32 C0)
        private const uint PAGE_EXECUTE_READWRITE = 0x40;

        private const int MaxReopens = 5;
        private static readonly long CheckTicks = TimeSpan.FromSeconds(10).Ticks;

        private static readonly object sync = new object();
        private static bool tried, applied;
        private static long appliedAt;
        private static int reopens;
        private static long lastReopenAt;

        internal const int NotApplied = 0, AppliedNow = 1, AppliedBefore = 2;

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string lpFileName);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtect(IntPtr lpAddress, UIntPtr dwSize, uint flNewProtect, out uint lpflOldProtect);
        [DllImport("kernel32.dll")]
        private static extern bool FlushInstructionCache(IntPtr hProcess, IntPtr lpBaseAddress, UIntPtr dwSize);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        // Applies the patch once per process: AppliedNow for the call that applied it, AppliedBefore
        // after that, NotApplied when it doesn't apply here (other build, turned off, failed).
        internal static int Apply() {
            lock(sync) {
                if(tried) return applied ? AppliedBefore : NotApplied;
                tried = true;
                try {
                    if(IntPtr.Size != 8 || !IsEnabled()) return NotApplied;
                    IntPtr module = GetModuleHandle("ExplorerFrame.dll");
                    if(module == IntPtr.Zero) module = LoadLibrary("ExplorerFrame.dll");
                    IntPtr text;
                    int size;
                    if(module == IntPtr.Zero || !FindTextSection(module, out text, out size)) return NotApplied;
                    byte[] code = new byte[size];
                    Marshal.Copy(text, code, 0, size);
                    int found = -1, count = 0;
                    for(int i = 0; i <= code.Length - Pattern.Length && count < 2; i++) {
                        if(code[i] == 0x40 && Matches(code, i)) {
                            found = i;
                            count++;
                        }
                    }
                    if(count != 1) {
                        QTUtility2.flog("ClassicToolbarPatch: not applied, " + count + " matches");
                        return NotApplied;
                    }
                    IntPtr site = new IntPtr(text.ToInt64() + found + PatchOffset);
                    uint oldProtect;
                    if(!VirtualProtect(site, (UIntPtr)2, PAGE_EXECUTE_READWRITE, out oldProtect)) {
                        QTUtility2.flog("ClassicToolbarPatch: VirtualProtect failed " + Marshal.GetLastWin32Error());
                        return NotApplied;
                    }
                    // Both "hide" paths jump to this instruction, so other threads see either the old or
                    // the new instruction, never half of each.
                    Marshal.WriteInt16(site, unchecked((short)0xC032));   // bytes 32 C0 in one store
                    applied = true;
                    appliedAt = DateTime.UtcNow.Ticks;
                    VirtualProtect(site, (UIntPtr)2, oldProtect, out oldProtect);
                    FlushInstructionCache(GetCurrentProcess(), site, (UIntPtr)2);
                }
                catch(Exception ex) {
                    QTUtility2.MakeErrorLog(ex, "ClassicToolbarPatch");
                }
            }
            if(!applied) return NotApplied;
            QTUtility2.flog("ClassicToolbarPatch: applied");
            return AppliedNow;
        }

        // Within a few seconds of the patch: windows whose toolbar was decided just before it (the one
        // that applied it, and any that opened at the same time) may have none.
        internal static bool AppliedRecently {
            get { lock(sync) return applied && DateTime.UtcNow.Ticks - appliedAt < CheckTicks; }
        }

        // The Control Panel host gets the classic toolbar from Windows itself (feature 62691688).
        internal static bool IsControlPanelHost {
            get { return Environment.CommandLine.IndexOf("5BD95610-9434-43C2-886C-57852CC8A120", StringComparison.OrdinalIgnoreCase) >= 0; }
        }

        private static bool IsEnabled() {
            using(RegistryKey key = Registry.CurrentUser.OpenSubKey(RegConst.Root)) {
                object v = key == null ? null : key.GetValue("PatchClassicToolbar");
                return !(v is int) || (int)v != 0;
            }
        }

        private static bool Matches(byte[] code, int at) {
            for(int k = 0; k < Pattern.Length; k++) {
                if(Pattern[k] >= 0 && code[at + k] != Pattern[k]) return false;
            }
            return true;
        }

        private static bool FindTextSection(IntPtr module, out IntPtr text, out int size) {
            text = IntPtr.Zero;
            size = 0;
            long b = module.ToInt64();
            int nt = Marshal.ReadInt32(new IntPtr(b + 0x3C));
            if(Marshal.ReadInt32(new IntPtr(b + nt)) != 0x4550) return false;          // "PE\0\0"
            int sections = Marshal.ReadInt16(new IntPtr(b + nt + 6));
            int optSize = Marshal.ReadInt16(new IntPtr(b + nt + 20));
            long sec = b + nt + 24 + optSize;
            for(int i = 0; i < sections; i++, sec += 40) {
                byte[] name = new byte[8];
                Marshal.Copy(new IntPtr(sec), name, 0, 8);
                if(Encoding.ASCII.GetString(name).TrimEnd('\0') != ".text") continue;
                size = Marshal.ReadInt32(new IntPtr(sec + 8));
                text = new IntPtr(b + Marshal.ReadInt32(new IntPtr(sec + 12)));
                return size > 0;
            }
            return false;
        }

        private static string ClassOf(IntPtr hwnd) {
            StringBuilder cls = new StringBuilder(64);
            GetClassName(hwnd, cls, cls.Capacity);
            return cls.ToString();
        }

        // The classic toolbar is a rebar whose first band is the (hidden) menu bar, a ToolbarWindow32.
        // The address bar's rebar holds TravelBand, Address Band Root and the like instead.
        private static bool HasClassicToolbar(IntPtr frame) {
            bool found = false;
            EnumChildWindows(frame, (hwnd, l) => {
                if(ClassOf(hwnd) == "ToolbarWindow32" && ClassOf(GetParent(hwnd)) == "ReBarWindow32") {
                    found = true;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        // Windows 11's own tabs share the frame; closing it would close all of them.
        private static int CountShellTabs(IntPtr frame) {
            int n = 0;
            IntPtr child = IntPtr.Zero;
            while((child = PInvoke.FindWindowEx(frame, child, "ShellTabWindowClass", null)) != IntPtr.Zero) n++;
            return n;
        }

        // Once the window is shown, checks it for the classic toolbar; a window without one gets its
        // folder opened in a new window of this process, which has it, and is closed. A window that is
        // created hidden (Explorer preloads one) is waited for as long as it exists.
        internal static void ReopenIfNoToolbar(IWebBrowser2 wb) {
            IntPtr hwnd;
            try {
                hwnd = (IntPtr)wb.HWND;
            }
            catch {
                return;
            }
            if(hwnd == IntPtr.Zero) return;
            lock(sync) {
                // Most likely the window just opened in place of one without toolbar.
                if(DateTime.UtcNow.Ticks - lastReopenAt < TimeSpan.FromSeconds(5).Ticks) return;
            }
            int shownTicks = 0;
            ActionDelayer.Add(() => {
                try {
                    if(!PInvoke.IsWindow(hwnd)) return true;
                    if(!PInvoke.IsWindowVisible(hwnd)) {
                        shownTicks = 0;
                        return false;
                    }
                    if(ClassOf(hwnd) != "CabinetWClass" || HasClassicToolbar(hwnd)) return true;
                    if(++shownTicks < 6) return false;      // give Explorer time to build the toolbar
                    if(CountShellTabs(hwnd) > 1) {
                        QTUtility2.flog("ClassicToolbarPatch: a window without toolbar has several tabs, not reopened");
                        return true;
                    }
                    lock(sync) {
                        if(reopens >= MaxReopens) return true;
                        reopens++;
                        lastReopenAt = DateTime.UtcNow.Ticks;
                    }
                    Reopen(wb, hwnd);
                }
                catch(Exception ex) {
                    QTUtility2.MakeErrorLog(ex, "ClassicToolbarPatch.Reopen");
                }
                return true;
            }, 300, 300, int.MaxValue);
        }

        private static void Reopen(IWebBrowser2 wb, IntPtr hwnd) {
            _IServiceProvider sp = wb as _IServiceProvider;
            if(sp == null) return;
            object o;
            sp.QueryService(ExplorerGUIDs.IID_IShellBrowser, ExplorerGUIDs.IID_IUnknown, out o);
            IShellBrowser browser = o as IShellBrowser;
            IShellView view = null;
            IPersistFolder2 folder = null;
            IntPtr pidl = IntPtr.Zero;
            try {
                if(browser == null || browser.QueryActiveShellView(out view) != 0 || view == null) return;
                IFolderView folderView = view as IFolderView;
                Guid riid = ExplorerGUIDs.IID_IPersistFolder2;
                if(folderView == null || folderView.GetFolder(ref riid, out folder) != 0 || folder == null) return;
                if(folder.GetCurFolder(out pidl) != 0 || pidl == IntPtr.Zero) return;
                // The new window takes this one's place (read by its tab bar, see MoveToRequestedPlace).
                RECT rect;
                if(!PInvoke.IsZoomed(hwnd) && PInvoke.GetWindowRect(hwnd, out rect)) {
                    StaticReg.NextWindowPlace = DateTime.UtcNow.Ticks + "|R|" + rect.left + "|" + rect.top + "|0";
                }
                if(browser.BrowseObject(pidl, SBSP.NEWBROWSER) == 0) {
                    PInvoke.PostMessage(hwnd, WM.CLOSE, IntPtr.Zero, IntPtr.Zero);
                    QTUtility2.flog("ClassicToolbarPatch: reopened a window that had no toolbar");
                }
            }
            finally {
                if(pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
                if(folder != null) Marshal.ReleaseComObject(folder);
                if(view != null) Marshal.ReleaseComObject(view);
                if(browser != null) Marshal.ReleaseComObject(browser);
            }
        }
    }
}
