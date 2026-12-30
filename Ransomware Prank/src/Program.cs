using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using RansomPrank.Interop;
using RansomPrank.Recovery;
using RansomPrank.SystemFx;
using RansomPrank.Ui;
using System.Reflection;

// RansomPrank - prank de "ransomware" (regras: RULES.md).
//   * mostra uma interface falsa a pedir bitcoins;
//   * esconde os icones/pastas do ambiente de trabalho;
//   * desactiva o Gestor de Tarefas enquanto corre;
//   * para apenas com a chave 123 na interface (ou com o Recuperar.bat).
// Nada e' encriptado nem apagado.
namespace RansomPrank
{
    internal static class Program
    {
        private const string MutexName = "Local\\RansomPrankInstancia";
        private const string StopEventName = "RansomPrankParar";
        private const string ProcessName = "RansomPrank";

        private static uint _mainThreadId;
        private static string _exePath;
        private static string _originalTaskMgr;
        private static TaskManagerBlocker _blocker;
        private static bool _taskMgrChanged;
        private static bool _iconsWereVisible = true;
        private static EventWaitHandle _stopEvent;
        private static Native.LowLevelKeyboardProc _hookProc;
        private static IntPtr _hook = IntPtr.Zero;
        private static Native.LowLevelMouseProc _mouseHookProc;
        private static IntPtr _mouseHook = IntPtr.Zero;
        private static volatile bool _stopRequested;
        private static volatile bool _restored;
        private static bool _restoreOk = true;
        private static RansomForm _form;
        private static System.Windows.Forms.Timer _watchdog;
        private static WindowLock _windowLock;

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            _mainThreadId = Native.GetCurrentThreadId();
            _exePath = Assembly.GetExecutingAssembly().Location;

            bool selfDelete = true;
            string mode = "prank";
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                if (arg == "--sem-apagar")
                {
                    selfDelete = false;
                }
                else
                {
                    mode = arg;
                }
            }

            if (mode != "prank")
            {
                Native.AttachToParentConsole();
            }

            try
            {
                if (mode == "--parar")
                {
                    return RunParar();
                }
                if (mode == "--restaurar")
                {
                    return RunRestaurar();
                }
                if (mode == "--ajuda" || mode == "--help")
                {
                    PrintHelp();
                    return 0;
                }
                return RunPrank(selfDelete);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[erro] " + ex.Message);
                if (mode == "prank")
                {
                    TryRestoreAll();
                }
                return 1;
            }
        }

        // ------------------------------------------------------------------
        // Modo normal (o prank)
        // ------------------------------------------------------------------
        private static int RunPrank(bool selfDelete)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    Console.WriteLine("O RansomPrank ja esta ativo.");
                    return 0;
                }

                AppDomain.CurrentDomain.ProcessExit += delegate { TryRestoreAll(); };

                // Guarda o estado original ANTES de mexer em nada.
                Dictionary<string, string> saved = StateStore.Load();
                string original;
                if (!saved.TryGetValue("taskmgr", out original))
                {
                    original = TaskManagerGuard.ReadCurrent();
                }
                _originalTaskMgr = original;

                string visible;
                if (saved.TryGetValue("icons_visible", out visible))
                {
                    _iconsWereVisible = visible != "0";
                }
                else
                {
                    _iconsWereVisible = DesktopIcons.IsVisible() || !DesktopIcons.IsRegistryHidden();
                }

                // Guarda pessimista primeiro (se morrermos a meio, a recuperacao
                // repoe o valor original do Gestor de Tarefas).
                _taskMgrChanged = true;
                SaveState();
                _taskMgrChanged = TaskManagerGuard.TryDisable();
                SaveState();

                _blocker = new TaskManagerBlocker(delegate(string message) { Console.WriteLine(message); });
                _blocker.Start();

                if (_iconsWereVisible)
                {
                    DesktopIcons.Hide();
                }

                // Engole atalhos de troca de janela / Gestor de Tarefas e cliques fora da janela.
                _hookProc = KeyboardProc;
                _hook = Native.SetWindowsHookEx(
                    Native.WH_KEYBOARD_LL, _hookProc, Native.GetModuleHandle(null), 0);

                _mouseHookProc = MouseProc;
                _mouseHook = Native.SetWindowsHookEx(
                    Native.WH_MOUSE_LL, _mouseHookProc, Native.GetModuleHandle(null), 0);

                Console.WriteLine("RansomPrank ativo. Escreve 123 na interface para sair.");

                _windowLock = new WindowLock();
                _form = new RansomForm(BeginStop, OnFormFocusLost);
                _form.Shown += delegate
                {
                    if (_windowLock != null && _form != null)
                    {
                        _windowLock.LockDesktop(_form.Handle);
                    }
                };

                _watchdog = new System.Windows.Forms.Timer();
                _watchdog.Interval = 120;
                _watchdog.Tick += delegate { WatchdogTick(); };
                _watchdog.Start();

                _stopEvent = new EventWaitHandle(
                    false, EventResetMode.ManualReset, StopEventName);
                var stopThread = new Thread(delegate()
                {
                    while (!_stopRequested)
                    {
                        if (_stopEvent.WaitOne(400))
                        {
                            if (_form != null)
                            {
                                try
                                {
                                    _form.BeginInvoke(new Action(BeginStop));
                                }
                                catch (Exception)
                                {
                                }
                            }
                            return;
                        }
                    }
                });
                stopThread.IsBackground = true;
                stopThread.Start();

                Application.Run(_form);

                _stopRequested = true;
                bool ok = TryRestoreAll();
                try
                {
                    StateStore.Delete();
                }
                catch (Exception)
                {
                }

                if (!ok)
                {
                    Console.WriteLine("[erro] Nem tudo foi restaurado. Corre o Recuperar.bat.");
                    return 1;
                }
                if (selfDelete)
                {
                    LaunchSelfDelete();
                }
                return 0;
            }
        }

        private static void OnFormFocusLost()
        {
            if (_stopRequested || _form == null || _windowLock == null)
            {
                return;
            }
            _windowLock.Enforce(_form.Handle);
        }

        private static void WatchdogTick()
        {
            if (_stopRequested || _form == null)
            {
                return;
            }
            DesktopIcons.EnsureHidden();
            if (!_form.Visible)
            {
                _form.Show();
            }
            if (_form.WindowState == FormWindowState.Minimized)
            {
                _form.WindowState = FormWindowState.Normal;
            }
            _form.TopMost = true;
            if (_windowLock != null)
            {
                _windowLock.Enforce(_form.Handle);
            }
        }

        private static IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                long message = wParam.ToInt64();
                if (message == Native.WM_KEYDOWN || message == Native.WM_SYSKEYDOWN)
                {
                    var info = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    bool altDown = (info.flags & Native.LLKHF_ALTDOWN) != 0 ||
                                   (Native.GetAsyncKeyState((int)Native.VK_MENU) & 0x8000) != 0;
                    bool ctrlDown = (Native.GetAsyncKeyState((int)Native.VK_CONTROL) & 0x8000) != 0;
                    bool shiftDown = (Native.GetAsyncKeyState((int)Native.VK_SHIFT) & 0x8000) != 0;

                    if (info.vkCode == Native.VK_LWIN || info.vkCode == Native.VK_RWIN)
                    {
                        return (IntPtr)1;
                    }
                    if (altDown && (info.vkCode == Native.VK_TAB ||
                                    info.vkCode == Native.VK_ESCAPE ||
                                    info.vkCode == Native.VK_F4 ||
                                    info.vkCode == Native.VK_SPACE))
                    {
                        return (IntPtr)1;
                    }
                    if (ctrlDown && info.vkCode == Native.VK_ESCAPE)
                    {
                        return (IntPtr)1; // Ctrl+Esc / Ctrl+Shift+Esc bloqueados
                    }
                    if (info.vkCode == Native.VK_ESCAPE && ctrlDown && shiftDown)
                    {
                        return (IntPtr)1;
                    }
                }
            }
            return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        private static IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_stopRequested && _form != null && _form.IsHandleCreated && _form.Visible)
            {
                uint message = (uint)wParam.ToInt64();
                if (message == Native.WM_LBUTTONDOWN ||
                    message == Native.WM_RBUTTONDOWN ||
                    message == Native.WM_MBUTTONDOWN ||
                    message == Native.WM_XBUTTONDOWN ||
                    message == Native.WM_MOUSEWHEEL ||
                    message == Native.WM_MOUSEHWHEEL)
                {
                    var info = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(Native.MSLLHOOKSTRUCT));
                    Native.RECT rect;
                    if (Native.GetWindowRect(_form.Handle, out rect))
                    {
                        bool inside = info.pt.x >= rect.Left && info.pt.x < rect.Right &&
                                      info.pt.y >= rect.Top && info.pt.y < rect.Bottom;
                        if (!inside)
                        {
                            Native.PostMessage(_form.Handle, RansomForm.WmAppRefocus, IntPtr.Zero, IntPtr.Zero);
                            return (IntPtr)1;
                        }
                    }
                }
            }
            return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        // ------------------------------------------------------------------
        // Paragem / recuperacao
        // ------------------------------------------------------------------
        private static void BeginStop()
        {
            if (_stopRequested)
            {
                return;
            }
            _stopRequested = true;
            StopAndClose();
        }

        private static void StopAndClose()
        {
            TryRestoreAll();
            if (_form != null)
            {
                _form.AllowClose = true;
                _form.Close();
            }
        }

        private static bool TryRestoreAll()
        {
            if (_restored)
            {
                return _restoreOk;
            }
            _restored = true;
            bool ok = true;

            if (_watchdog != null)
            {
                try
                {
                    _watchdog.Stop();
                }
                catch (Exception)
                {
                }
            }

            if (_hook != IntPtr.Zero)
            {
                try
                {
                    Native.UnhookWindowsHookEx(_hook);
                }
                catch (Exception)
                {
                    ok = false;
                }
                _hook = IntPtr.Zero;
            }

            if (_mouseHook != IntPtr.Zero)
            {
                try
                {
                    Native.UnhookWindowsHookEx(_mouseHook);
                }
                catch (Exception)
                {
                    ok = false;
                }
                _mouseHook = IntPtr.Zero;
            }

            if (_blocker != null)
            {
                try
                {
                    _blocker.Stop();
                }
                catch (Exception)
                {
                    ok = false;
                }
            }

            if (_taskMgrChanged &&
                !TaskManagerGuard.TryRestore(_originalTaskMgr))
            {
                ok = false;
            }

            if (_iconsWereVisible && !DesktopIcons.Show())
            {
                // O Explorer pode estar a reiniciar; o Recuperar.bat repoe.
                ok = false;
            }

            if (_windowLock != null)
            {
                _windowLock.RestoreMinimized();
            }

            _restoreOk = ok;
            return ok;
        }

        private static int RunParar()
        {
            try
            {
                EventWaitHandle handle = EventWaitHandle.OpenExisting(StopEventName);
                handle.Set();
                handle.Close();
                Console.WriteLine("Sinal de paragem enviado...");

                for (int i = 0; i < 40; i++)
                {
                    Thread.Sleep(250);
                    if (!OtherInstanceRunning())
                    {
                        Console.WriteLine("Parado. Tudo restaurado.");
                        return 0;
                    }
                }
                Console.WriteLine("Ainda nao parou - corre o Recuperar.bat outra vez.");
                return 1;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Console.WriteLine("Nenhuma instancia activa. A restaurar pelo ficheiro de estado...");
                return RestoreFromFileState(false);
            }
            catch (UnauthorizedAccessException)
            {
                return RestoreFromFileState(false);
            }
        }

        private static int RunRestaurar()
        {
            return RestoreFromFileState(true);
        }

        private static int RestoreFromFileState(bool forceShowIcons)
        {
            Dictionary<string, string> state = StateStore.Load();
            if (state.Count == 0)
            {
                if (forceShowIcons)
                {
                    DesktopIcons.Show();
                }
                Console.WriteLine("Nada a restaurar.");
                return 0;
            }

            bool ok = true;
            string original;
            state.TryGetValue("taskmgr", out original);
            string changed;
            state.TryGetValue("taskmgr_changed", out changed);

            if (changed == "1" && !TaskManagerGuard.TryRestore(original))
            {
                ok = false;
            }

            string visible;
            bool show = true;
            if (!forceShowIcons && state.TryGetValue("icons_visible", out visible) && visible == "0")
            {
                show = false;
            }
            if (show)
            {
                DesktopIcons.Show();
            }

            if (ok)
            {
                try
                {
                    StateStore.Delete();
                }
                catch (Exception)
                {
                }
                Console.WriteLine("Restaurado.");
                return 0;
            }
            Console.WriteLine("Restauracao incompleta - corre o Recuperar.bat outra vez.");
            return 1;
        }

        private static bool OtherInstanceRunning()
        {
            Process self = Process.GetCurrentProcess();
            Process[] all;
            try
            {
                all = Process.GetProcessesByName(self.ProcessName);
            }
            catch (Exception)
            {
                return false;
            }
            foreach (Process p in all)
            {
                try
                {
                    if (p.Id != self.Id)
                    {
                        return true;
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
            return false;
        }

        // ------------------------------------------------------------------
        // Estado persistido (recuperacao apos crash)
        // ------------------------------------------------------------------
        private static void SaveState()
        {
            var state = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            state["taskmgr"] = _originalTaskMgr;
            state["taskmgr_changed"] = _taskMgrChanged ? "1" : "0";
            state["icons_visible"] = _iconsWereVisible ? "1" : "0";
            state["exe"] = _exePath;
            try
            {
                StateStore.Save(state);
            }
            catch (Exception)
            {
            }
        }

        private static void LaunchSelfDelete()
        {
            string stateFile = StateStore.FilePath;
            string command = "ping -n 3 127.0.0.1 >nul & del /f /q \"" +
                _exePath + "\" \"" + stateFile + "\"";
            try
            {
                var info = new ProcessStartInfo("cmd.exe", "/c " + command);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[aviso] auto-apagamento falhou: " + ex.Message);
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine("RansomPrank - prank de ransomware (nada e' encriptado)");
            Console.WriteLine("  (sem argumentos)  corre o prank");
            Console.WriteLine("  --parar           para e restaura tudo (ou recupera apos crash)");
            Console.WriteLine("  --restaurar       forca a reposicao (icones + Gestor de Tarefas)");
            Console.WriteLine("  --sem-apagar      nao se auto-apaga ao parar (para testes)");
            Console.WriteLine("  --ajuda           esta ajuda");
            Console.WriteLine();
            Console.WriteLine("Para parar o prank: escreve 123 na interface e clica em VALIDAR.");
            Console.WriteLine("Recuperar.bat restaura o PC mesmo se o programa falhar.");
        }
    }
}
