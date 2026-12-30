using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using BonziPrank.Interop;

// Helps reveal the Windows Desktop and locate exact screen bounds of Desktop
// folder icons inside Explorer's SysListView32.
namespace BonziPrank.SystemFx
{
    internal static class DesktopLocator
    {
        public static void MinimizeWindowsToShowDesktop()
        {
            uint selfPid = (uint)Process.GetCurrentProcess().Id;
            bool reachedDesktop = false;

            Native.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (reachedDesktop)
                {
                    return false;
                }
                if (hwnd == IntPtr.Zero || !Native.IsWindowVisible(hwnd))
                {
                    return true;
                }

                string cls = GetWindowClass(hwnd);
                if (string.Equals(cls, "Progman", StringComparison.Ordinal) ||
                    (string.Equals(cls, "WorkerW", StringComparison.Ordinal) &&
                     Native.FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero))
                {
                    reachedDesktop = true;
                    return false;
                }

                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == selfPid)
                {
                    return true;
                }

                if (ShouldSkipWindow(hwnd, cls))
                {
                    return true;
                }

                if (!Native.IsIconic(hwnd))
                {
                    Native.ShowWindowAsync(hwnd, Native.SW_MINIMIZE);
                }
                return true;
            }, IntPtr.Zero);
        }

        public static bool TryGetDesktopItemBounds(string itemName, out Rectangle screenBounds)
        {
            screenBounds = Rectangle.Empty;
            if (string.IsNullOrEmpty(itemName))
            {
                return false;
            }

            List<IntPtr> listViews = FindAllListViews();
            for (int i = 0; i < listViews.Count; i++)
            {
                if (TryGetItemBoundsFromListView(listViews[i], itemName, out screenBounds))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryGetItemBoundsFromListView(
            IntPtr listView, string itemName, out Rectangle screenBounds)
        {
            screenBounds = Rectangle.Empty;

            int count = Native.SendMessage(listView, Native.LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero).ToInt32();
            if (count <= 0 || count > 2000)
            {
                return false;
            }

            uint explorerPid;
            Native.GetWindowThreadProcessId(listView, out explorerPid);
            if (explorerPid == 0)
            {
                return false;
            }

            IntPtr hProcess = Native.OpenProcess(
                Native.PROCESS_VM_OPERATION | Native.PROCESS_VM_READ | Native.PROCESS_VM_WRITE,
                false,
                explorerPid);
            if (hProcess == IntPtr.Zero)
            {
                return false;
            }

            const int maxChars = 260;
            int lvItemSize = Marshal.SizeOf(typeof(Native.LVITEMW));
            int textBytes = maxChars * 2;
            int rectSize = Marshal.SizeOf(typeof(Native.RECT));

            IntPtr remoteLvItem = IntPtr.Zero;
            IntPtr remoteText = IntPtr.Zero;
            IntPtr remoteRect = IntPtr.Zero;
            IntPtr localLvItemPtr = Marshal.AllocHGlobal(lvItemSize);
            IntPtr localTextPtr = Marshal.AllocHGlobal(textBytes);
            IntPtr localRectPtr = Marshal.AllocHGlobal(rectSize);

            try
            {
                remoteLvItem = Native.VirtualAllocEx(
                    hProcess, IntPtr.Zero, (UIntPtr)lvItemSize,
                    Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);
                remoteText = Native.VirtualAllocEx(
                    hProcess, IntPtr.Zero, (UIntPtr)textBytes,
                    Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);
                remoteRect = Native.VirtualAllocEx(
                    hProcess, IntPtr.Zero, (UIntPtr)rectSize,
                    Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_READWRITE);

                if (remoteLvItem == IntPtr.Zero || remoteText == IntPtr.Zero || remoteRect == IntPtr.Zero)
                {
                    return false;
                }

                for (int idx = 0; idx < count; idx++)
                {
                    var lvItem = new Native.LVITEMW();
                    lvItem.mask = Native.LVIF_TEXT;
                    lvItem.iItem = idx;
                    lvItem.iSubItem = 0;
                    lvItem.pszText = remoteText;
                    lvItem.cchTextMax = maxChars;
                    Marshal.StructureToPtr(lvItem, localLvItemPtr, false);

                    UIntPtr written;
                    if (!Native.WriteProcessMemory(
                        hProcess, remoteLvItem, localLvItemPtr, (UIntPtr)lvItemSize, out written))
                    {
                        continue;
                    }

                    Native.SendMessage(listView, Native.LVM_GETITEMTEXTW, (IntPtr)idx, remoteLvItem);

                    UIntPtr read;
                    if (!Native.ReadProcessMemory(
                        hProcess, remoteText, localTextPtr, (UIntPtr)textBytes, out read))
                    {
                        continue;
                    }

                    string label = Marshal.PtrToStringUni(localTextPtr);
                    if (!string.Equals(label, itemName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var itemRect = new Native.RECT();
                    itemRect.Left = Native.LVIR_BOUNDS;
                    Marshal.StructureToPtr(itemRect, localRectPtr, false);

                    if (!Native.WriteProcessMemory(
                        hProcess, remoteRect, localRectPtr, (UIntPtr)rectSize, out written))
                    {
                        continue;
                    }

                    IntPtr gotRect = Native.SendMessage(
                        listView, Native.LVM_GETITEMRECT, (IntPtr)idx, remoteRect);
                    if (gotRect == IntPtr.Zero)
                    {
                        continue;
                    }

                    if (!Native.ReadProcessMemory(
                        hProcess, remoteRect, localRectPtr, (UIntPtr)rectSize, out read))
                    {
                        continue;
                    }

                    itemRect = (Native.RECT)Marshal.PtrToStructure(localRectPtr, typeof(Native.RECT));
                    var pt = new Native.POINT { x = itemRect.Left, y = itemRect.Top };
                    Native.ClientToScreen(listView, ref pt);
                    int w = Math.Max(48, itemRect.Right - itemRect.Left);
                    int h = Math.Max(48, itemRect.Bottom - itemRect.Top);
                    screenBounds = new Rectangle(pt.x, pt.y, w, h);
                    return true;
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                Marshal.FreeHGlobal(localLvItemPtr);
                Marshal.FreeHGlobal(localTextPtr);
                Marshal.FreeHGlobal(localRectPtr);
                if (remoteLvItem != IntPtr.Zero)
                    Native.VirtualFreeEx(hProcess, remoteLvItem, UIntPtr.Zero, Native.MEM_RELEASE);
                if (remoteText != IntPtr.Zero)
                    Native.VirtualFreeEx(hProcess, remoteText, UIntPtr.Zero, Native.MEM_RELEASE);
                if (remoteRect != IntPtr.Zero)
                    Native.VirtualFreeEx(hProcess, remoteRect, UIntPtr.Zero, Native.MEM_RELEASE);
                Native.CloseHandle(hProcess);
            }

            return false;
        }

        private static List<IntPtr> FindAllListViews()
        {
            var results = new List<IntPtr>();
            var seen = new HashSet<IntPtr>();

            IntPtr progman = Native.FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                AddListViewFromParent(progman, results, seen);
                Native.EnumChildWindows(progman, delegate(IntPtr child, IntPtr lParam)
                {
                    AddListViewFromParent(child, results, seen);
                    return true;
                }, IntPtr.Zero);
            }

            Native.EnumWindows(delegate(IntPtr window, IntPtr lParam)
            {
                AddListViewFromParent(window, results, seen);
                return true;
            }, IntPtr.Zero);

            return results;
        }

        private static void AddListViewFromParent(IntPtr parent, List<IntPtr> results, HashSet<IntPtr> seen)
        {
            IntPtr defView = Native.FindWindowEx(parent, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView == IntPtr.Zero)
            {
                return;
            }
            IntPtr list = Native.FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
            if (list != IntPtr.Zero && seen.Add(list))
            {
                results.Add(list);
            }
        }

        private static bool ShouldSkipWindow(IntPtr hwnd, string cls)
        {
            switch (cls)
            {
                case "":
                case "Progman":
                case "WorkerW":
                case "Shell_TrayWnd":
                case "Shell_SecondaryTrayWnd":
                case "NotifyIconOverflowWindow":
                case "TaskListThumbnailWnd":
                case "MultitaskingViewFrame":
                case "Windows.UI.Core.CoreWindow":
                case "EdgeUiInputTopWndClass":
                case "Shell_InputSwitchTopLevelWindow":
                case "IME":
                case "MSCTFIME UI":
                case "tooltips_class32":
                    return true;
            }

            int exStyle = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            if ((exStyle & Native.WS_EX_TOOLWINDOW) != 0 || (exStyle & Native.WS_EX_NOACTIVATE) != 0)
            {
                return true;
            }

            int cloaked = 0;
            if (Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
            {
                return true;
            }

            Native.RECT rect;
            if (!Native.GetWindowRect(hwnd, out rect) ||
                (rect.Right - rect.Left) <= 1 ||
                (rect.Bottom - rect.Top) <= 1)
            {
                return true;
            }

            return false;
        }

        private static string GetWindowClass(IntPtr hwnd)
        {
            var sb = new StringBuilder(128);
            int len = Native.GetClassName(hwnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString() : string.Empty;
        }
    }
}
