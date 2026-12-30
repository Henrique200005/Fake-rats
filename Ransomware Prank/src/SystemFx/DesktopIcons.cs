using System;
using System.Collections.Generic;
using Microsoft.Win32;
using RansomPrank.Interop;

// Esconde / mostra os icones e pastas do ambiente de trabalho (desktop).
// Actua apenas na janela que o Explorer usa para desenhar os icones
// (SysListView32). Nao mexe em ficheiros nem em definicoes do Windows: se o
// programa for morto, basta reiniciar o Explorer (ou correr o Recuperar.bat)
// para os icones voltarem.
namespace RansomPrank.SystemFx
{
    internal static class DesktopIcons
    {
        private const string ExplorerAdvancedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

        public static bool IsVisible()
        {
            List<IntPtr> lists = FindAllListViews();
            for (int i = 0; i < lists.Count; i++)
            {
                if (Native.IsWindowVisible(lists[i]))
                {
                    return true;
                }
            }
            if (lists.Count == 0)
            {
                return !IsRegistryHidden();
            }
            return false;
        }

        public static bool IsRegistryHidden()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ExplorerAdvancedKey, false))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    object value = key.GetValue("HideIcons", null);
                    if (value == null)
                    {
                        return false;
                    }
                    return Convert.ToInt32(value) == 1;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool Hide()
        {
            List<IntPtr> lists = FindAllListViews();
            if (lists.Count == 0)
            {
                return false;
            }
            bool allHidden = true;
            for (int i = 0; i < lists.Count; i++)
            {
                Native.ShowWindow(lists[i], Native.SW_HIDE);
                if (Native.IsWindowVisible(lists[i]))
                {
                    allHidden = false;
                }
            }
            return allHidden;
        }

        public static bool Show()
        {
            List<IntPtr> lists = FindAllListViews();
            if (lists.Count == 0)
            {
                return false;
            }
            bool anyVisible = false;
            for (int i = 0; i < lists.Count; i++)
            {
                IntPtr list = lists[i];
                Native.ShowWindow(list, Native.SW_SHOW);
                Native.InvalidateRect(list, IntPtr.Zero, false);
                Native.UpdateWindow(list);
                if (Native.IsWindowVisible(list))
                {
                    anyVisible = true;
                }
            }
            return anyVisible;
        }

        /// Volta a esconder se o Explorer reiniciou (ou se algo mostrou os icones).
        public static void EnsureHidden()
        {
            List<IntPtr> lists = FindAllListViews();
            for (int i = 0; i < lists.Count; i++)
            {
                if (Native.IsWindowVisible(lists[i]))
                {
                    Native.ShowWindow(lists[i], Native.SW_HIDE);
                }
            }
        }

        private static List<IntPtr> FindAllListViews()
        {
            var results = new List<IntPtr>();
            var seen = new HashSet<IntPtr>();

            IntPtr progman = Native.FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                AddListViewFromParent(progman, results, seen);
                // Windows 11 24H2 pode aninhar WorkerW -> SHELLDLL_DefView dentro do Progman.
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
    }
}
