using System;
using System.Collections.Generic;
using System.Diagnostics;
using BonziPrank.Interop;

// Monitors:
//   1) Roblox processes (roblox / RobloxPlayerBeta): closes them 15s after launch.
//   2) Diagnostic/termination tools (cmd, powershell, taskmgr, wt, etc.): only
//      triggers when the tool actually has a visible window so silent background
//      helpers (e.g. Desktop right-click context menu extensions) are ignored.
namespace BonziPrank.SystemFx
{
    internal sealed class ProcessWatcher
    {
        private readonly Dictionary<int, DateTime> _robloxFirstSeen = new Dictionary<int, DateTime>();
        private readonly HashSet<int> _seenInspectors = new HashSet<int>();
        private readonly int _selfPid = Process.GetCurrentProcess().Id;
        private bool _initialized;

        public event Action<string> OnToolOpened;
        public event Action OnRobloxClosed;

        public void Poll()
        {
            Process[] all;
            try
            {
                all = Process.GetProcesses();
            }
            catch (Exception)
            {
                return;
            }

            var alivePids = new HashSet<int>();
            DateTime now = DateTime.UtcNow;

            for (int i = 0; i < all.Length; i++)
            {
                Process p = all[i];
                try
                {
                    int pid = p.Id;
                    if (pid == _selfPid)
                    {
                        continue;
                    }
                    alivePids.Add(pid);

                    string name = p.ProcessName;
                    if (string.IsNullOrEmpty(name))
                    {
                        continue;
                    }

                    if (IsRobloxProcess(name))
                    {
                        DateTime seenAt;
                        if (!_robloxFirstSeen.TryGetValue(pid, out seenAt))
                        {
                            _robloxFirstSeen[pid] = now;
                        }
                        else if ((now - seenAt).TotalSeconds >= 15.0)
                        {
                            if (TryCloseProcess(p))
                            {
                                _robloxFirstSeen.Remove(pid);
                                if (OnRobloxClosed != null)
                                {
                                    OnRobloxClosed();
                                }
                            }
                        }
                    }
                    else if (IsInspectorTool(name) && !_seenInspectors.Contains(pid))
                    {
                        IntPtr mainWnd = p.MainWindowHandle;
                        Native.RECT rect;
                        if (mainWnd != IntPtr.Zero &&
                            Native.IsWindowVisible(mainWnd) &&
                            Native.GetWindowRect(mainWnd, out rect) &&
                            (rect.Right - rect.Left) > 50 &&
                            (rect.Bottom - rect.Top) > 50)
                        {
                            _seenInspectors.Add(pid);
                            if (_initialized && OnToolOpened != null)
                            {
                                string reported = ResolveToolLabel(name, p.MainWindowTitle);
                                OnToolOpened(reported);
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }
                finally
                {
                    p.Dispose();
                }
            }

            _initialized = true;

            var staleRoblox = new List<int>();
            foreach (int pid in _robloxFirstSeen.Keys)
            {
                if (!alivePids.Contains(pid))
                {
                    staleRoblox.Add(pid);
                }
            }
            for (int i = 0; i < staleRoblox.Count; i++)
            {
                _robloxFirstSeen.Remove(staleRoblox[i]);
            }

            var staleInspectors = new List<int>();
            foreach (int pid in _seenInspectors)
            {
                if (!alivePids.Contains(pid))
                {
                    staleInspectors.Add(pid);
                }
            }
            for (int i = 0; i < staleInspectors.Count; i++)
            {
                _seenInspectors.Remove(staleInspectors[i]);
            }
        }

        private static string ResolveToolLabel(string processName, string windowTitle)
        {
            if (processName.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(windowTitle))
            {
                if (windowTitle.IndexOf("PowerShell", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "powershell";
                }
                if (windowTitle.IndexOf("Command Prompt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    windowTitle.IndexOf("cmd", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "cmd";
                }
            }
            return processName;
        }

        private static bool IsRobloxProcess(string name)
        {
            return name.Equals("RobloxPlayerBeta", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Roblox", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInspectorTool(string name)
        {
            return name.Equals("cmd", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("powershell", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("pwsh", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("taskmgr", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("procexp", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("procexp64", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("ProcessHacker", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryCloseProcess(Process p)
        {
            try
            {
                if (p.HasExited)
                {
                    return true;
                }
                try
                {
                    p.CloseMainWindow();
                }
                catch (Exception)
                {
                }
                if (!p.WaitForExit(350))
                {
                    p.Kill();
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
