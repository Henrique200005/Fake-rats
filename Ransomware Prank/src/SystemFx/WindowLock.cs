using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using RansomPrank.Interop;

// Mantem o PC bloqueado no ambiente de trabalho com a janela do prank por cima:
//   * fecha janelas do Explorador de Ficheiros (CabinetWClass / ExploreWClass);
//   * minimiza outras aplicacoes visiveis para mostrar apenas o ambiente de trabalho;
//   * impede que qualquer outra aplicacao fique por cima da janela do prank;
//   * ao desbloquear, restaura as janelas que foram minimizadas.
namespace RansomPrank.SystemFx
{
    internal sealed class WindowLock
    {
        private readonly uint _selfPid = Native.GetCurrentProcessId();
        private readonly List<IntPtr> _minimized = new List<IntPtr>();
        private readonly HashSet<IntPtr> _minimizedSet = new HashSet<IntPtr>();
        private readonly Dictionary<IntPtr, int> _lastExplorerCloseTick = new Dictionary<IntPtr, int>();

        public void LockDesktop(IntPtr formHandle)
        {
            SweepWindows(formHandle);
            ForceFocus(formHandle);
        }

        public void Enforce(IntPtr formHandle)
        {
            if (formHandle == IntPtr.Zero || !Native.IsWindow(formHandle))
            {
                return;
            }

            SweepWindows(formHandle);

            // Reafirma HWND_TOPMOST para nenhuma outra janela TopMost passar a frente.
            Native.SetWindowPos(
                formHandle,
                Native.HWND_TOPMOST,
                0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);

            IntPtr fg = Native.GetForegroundWindow();
            if (fg != formHandle)
            {
                ForceFocus(formHandle);
            }
        }

        public void ForceFocus(IntPtr formHandle)
        {
            if (formHandle == IntPtr.Zero || !Native.IsWindow(formHandle))
            {
                return;
            }

            Native.SetWindowPos(
                formHandle,
                Native.HWND_TOPMOST,
                0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_SHOWWINDOW);

            IntPtr fg = Native.GetForegroundWindow();
            if (fg == formHandle)
            {
                return;
            }

            uint fgPid;
            uint fgThread = fg != IntPtr.Zero ? Native.GetWindowThreadProcessId(fg, out fgPid) : 0;
            uint myThread = Native.GetCurrentThreadId();
            bool attached = false;

            try
            {
                if (fgThread != 0 && fgThread != myThread)
                {
                    attached = Native.AttachThreadInput(myThread, fgThread, true);
                }
                Native.BringWindowToTop(formHandle);
                Native.SetForegroundWindow(formHandle);
            }
            catch (Exception)
            {
            }
            finally
            {
                if (attached)
                {
                    Native.AttachThreadInput(myThread, fgThread, false);
                }
            }
        }

        public void RestoreMinimized()
        {
            for (int i = _minimized.Count - 1; i >= 0; i--)
            {
                IntPtr hwnd = _minimized[i];
                try
                {
                    if (Native.IsWindow(hwnd) && Native.IsIconic(hwnd))
                    {
                        Native.ShowWindowAsync(hwnd, Native.SW_RESTORE);
                    }
                }
                catch (Exception)
                {
                }
            }
            _minimized.Clear();
            _minimizedSet.Clear();
            _lastExplorerCloseTick.Clear();
        }

        private void SweepWindows(IntPtr formHandle)
        {
            int now = Environment.TickCount;
            bool reachedDesktopLayer = false;

            Native.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (reachedDesktopLayer)
                {
                    return false;
                }

                if (hwnd == IntPtr.Zero || hwnd == formHandle)
                {
                    return true;
                }

                string cls = GetWindowClass(hwnd);
                if (string.Equals(cls, "Progman", StringComparison.Ordinal) ||
                    (string.Equals(cls, "WorkerW", StringComparison.Ordinal) &&
                     Native.FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero))
                {
                    // Tudo abaixo da camada do desktop pertence ao papel de parede.
                    reachedDesktopLayer = true;
                    return false;
                }

                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == _selfPid)
                {
                    return true;
                }

                if (!Native.IsWindowVisible(hwnd))
                {
                    return true;
                }

                if (IsFileExplorerClass(cls))
                {
                    int lastTick;
                    if (!_lastExplorerCloseTick.TryGetValue(hwnd, out lastTick) || unchecked(now - lastTick) > 350)
                    {
                        _lastExplorerCloseTick[hwnd] = now;
                        Native.PostMessage(hwnd, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    }
                    return true;
                }

                if (ShouldSkipWindow(hwnd, cls, pid))
                {
                    return true;
                }

                if (!Native.IsIconic(hwnd))
                {
                    if (_minimizedSet.Add(hwnd))
                    {
                        _minimized.Add(hwnd);
                    }
                    Native.ShowWindowAsync(hwnd, Native.SW_MINIMIZE);
                }
                return true;
            }, IntPtr.Zero);
        }

        private static bool IsFileExplorerClass(string cls)
        {
            return string.Equals(cls, "CabinetWClass", StringComparison.Ordinal) ||
                   string.Equals(cls, "ExploreWClass", StringComparison.Ordinal);
        }

        private static bool ShouldSkipWindow(IntPtr hwnd, string cls, uint pid)
        {
            if (IsShellOrSystemClass(cls) || IsDesktopWallpaperProcess(pid))
            {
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

        private static bool IsDesktopWallpaperProcess(uint pid)
        {
            try
            {
                using (Process proc = Process.GetProcessById((int)pid))
                {
                    string name = proc.ProcessName;
                    if (string.IsNullOrEmpty(name))
                    {
                        return false;
                    }
                    return name.Equals("wallpaper32", StringComparison.OrdinalIgnoreCase) ||
                           name.Equals("wallpaper64", StringComparison.OrdinalIgnoreCase) ||
                           name.Equals("lively", StringComparison.OrdinalIgnoreCase) ||
                           name.Equals("rainmeter", StringComparison.OrdinalIgnoreCase) ||
                           name.Equals("translucenttb", StringComparison.OrdinalIgnoreCase) ||
                           name.Equals("deskscapes", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsShellOrSystemClass(string cls)
        {
            if (string.IsNullOrEmpty(cls))
            {
                return true;
            }

            switch (cls)
            {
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
                default:
                    return false;
            }
        }

        private static string GetWindowClass(IntPtr hwnd)
        {
            var sb = new StringBuilder(128);
            int len = Native.GetClassName(hwnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString() : string.Empty;
        }
    }
}
