using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using VerityAudio.Audio;
using VerityAudio.Interop;
using VerityAudio.Recovery;
using VerityAudio.SystemFx;

// VerityAudio - prank de audio (regras: RULES.md).
//   * substitui o audio de todo o PC, menos o do Discord;
//   * desactiva o Gestor de Tarefas so enquanto corre;
//   * arranca com o Windows;
//   * para apenas com a tecla INSERT e depois restaura tudo e auto-apaga-se.
namespace VerityAudio
{
    internal static class Program
    {
        private const string MutexName = "Local\\VerityAudioInstancia";
        private const string StopEventName = "VerityAudioParar";

        private static uint _mainThreadId;
        private static string _exePath;
        private static string _mp3Path;
        private static string _originalTaskMgr;
        private static SessionMuter _muter;
        private static PrankPlayer _player;
        private static TaskManagerBlocker _blocker;
        private static bool _taskMgrChanged;
        private static EventWaitHandle _stopEvent;
        private static readonly Dictionary<string, string> State =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Native.LowLevelKeyboardProc _hookProc;
        private static IntPtr _hook = IntPtr.Zero;
        private static bool _hotkeyRegistered;
        private static volatile bool _stopRequested;
        private static volatile bool _restored;
        private static bool _shortcutBlockLogged;

        [STAThread]
        private static int Main(string[] args)
        {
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

            // Modo consola (diagnostico/recuperacao): liga-se a consola de quem
            // chamou, porque o exe corre sem janela ("winexe").
            if (mode != "prank")
            {
                Native.AttachToParentConsole();
            }

            try
            {
                if (mode == "--list" || mode == "--play-test")
                {
                    return RunDiagnostics(mode);
                }
                if (mode == "--parar")
                {
                    return RunParar();
                }
                if (mode == "--dessilenciar")
                {
                    return RunUnmuteAll();
                }
                if (mode == "--testar-taskmgr")
                {
                    return RunTestTaskMgr();
                }
                if (mode == "--testar-medidor")
                {
                    return RunMeterTest();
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
                    // Nunca mexer no estado do sistema a partir dos modos de
                    // diagnostico/recuperacao.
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
                    Console.WriteLine("O VerityAudio ja esta ativo. Carrega em INSERT para parar.");
                    return 0;
                }

                // So a instancia que corre o prank e' que restaura ao sair.
                // (Os modos --list/--parar/etc. nunca mexem no estado.)
                AppDomain.CurrentDomain.ProcessExit += delegate { OnProcessExit(); };

                string error;
                _mp3Path = SoundSource.Prepare(out error);
                if (_mp3Path == null)
                {
                    return 2;
                }

                Console.WriteLine("================================================");
                Console.WriteLine("   VERITY - o teu amigo pessoal");
                Console.WriteLine("================================================");
                Console.WriteLine(" Audio do PC -> " + Path.GetFileName(_mp3Path) + " (sem loop)");
                Console.WriteLine(" Discord ..... protegido (continua a ouvir-se)");
                Console.WriteLine(" Gestor de Tarefas ... BLOQUEADO (so enquanto eu correr)");
                Console.WriteLine(" Arranque com o Windows .. ATIVADO");
                Console.WriteLine(" Para parar ............. tecla INSERT");
                Console.WriteLine("================================================");
                Console.WriteLine();

                // Guarda o estado original ANTES de mexer em qualquer coisa.
                Dictionary<string, string> saved = StateStore.Load();
                string original;
                if (!saved.TryGetValue("taskmgr", out original))
                {
                    original = TaskManagerGuard.ReadCurrent();
                }
                _originalTaskMgr = original;

                // Se uma execucao anterior morreu a meio, repoe primeiro o audio.
                List<string> staleMuted = StateStore.LoadMuted();
                if (staleMuted.Count > 0)
                {
                    var recovery = new SessionMuter(
                        delegate(string message) { Console.WriteLine(message); });
                    recovery.RestoreKeys(staleMuted);
                }

                _taskMgrChanged = TaskManagerGuard.TryDisable();
                Console.WriteLine(_taskMgrChanged
                    ? " > Gestor de Tarefas desactivado por politica de registo."
                    : " > Gestor de Tarefas sera fechado ao abrir.");
                bool taskCreated = AutostartManager.Enable(_exePath);

                State.Clear();
                foreach (KeyValuePair<string, string> pair in saved)
                {
                    State[pair.Key] = pair.Value;
                }
                State["taskmgr"] = original;
                State["taskmgr_changed"] = _taskMgrChanged ? "1" : "0";
                State["exe"] = _exePath;
                State["mp3"] = _mp3Path;
                SaveState();

                _player = new PrankPlayer();
                string playError;
                if (!_player.Start(_mp3Path, out playError))
                {
                    Console.WriteLine("[aviso] Nao deu para reproduzir o audio: " + playError);
                }

                _muter = new SessionMuter(delegate(string message) { Console.WriteLine(message); });
                // Grava o estado mal abafamos uma sessao nova: se o programa
                // morrer a forca, o estado.ini ja tem a lista para recuperar.
                _muter.MuteListChanged += delegate
                {
                    try
                    {
                        SaveState();
                    }
                    catch (Exception)
                    {
                    }
                };
                _muter.AudioActivity += delegate
                {
                    bool played = _player != null && _player.Trigger();
                    if (played)
                    {
                        Console.WriteLine(_player.LastTriggerInfo == "retomado"
                            ? " > O audio voltou: som do Verity retomado."
                            : " > Alguem usou o audio: som do Verity disparado.");
                    }
                    else if (_player == null || _player.LastTriggerInfo != "ja a tocar")
                    {
                        Console.WriteLine(" > [audio] " +
                            (_player == null ? "sem leitor" : _player.LastTriggerInfo));
                    }
                };
                _muter.AudioSilence += delegate
                {
                    if (_player != null && _player.Pause())
                    {
                        Console.WriteLine(" > Audio parado: som do Verity em pausa.");
                    }
                };
                _muter.Start();

                _blocker = new TaskManagerBlocker(delegate(string message) { Console.WriteLine(message); });
                _blocker.Start();

                // Cria a fila de mensagens desta thread ANTES de qualquer sinal.
                Native.MSG winMsg;
                Native.PeekMessage(out winMsg, IntPtr.Zero, 0, 0, Native.PM_NOREMOVE);

                _hotkeyRegistered = Native.RegisterHotKey(
                    IntPtr.Zero, Native.HOTKEY_ID, Native.MOD_NOREPEAT, Native.VK_INSERT);
                if (!_hotkeyRegistered)
                {
                    Console.WriteLine("[aviso] Registo da tecla INSERT falhou; uso o hook.");
                }

                // Hook sempre ativo: engole Ctrl+Shift+Esc (atalho do Gestor de
                // Tarefas) enquanto o prank corre. Se o INSERT nao foi registado,
                // o hook tambem apanha o INSERT.
                _hookProc = LowLevelKeyboardProc;
                _hook = Native.SetWindowsHookEx(
                    Native.WH_KEYBOARD_LL, _hookProc, Native.GetModuleHandle(null), 0);
                if (_hook == IntPtr.Zero)
                {
                    Console.WriteLine("[aviso] Nao consegui instalar o hook do teclado.");
                    Console.WriteLine("        Usa o Recuperar.bat para parar.");
                }

                _stopEvent = new EventWaitHandle(
                    false, EventResetMode.ManualReset, StopEventName);
                var stopThread = new Thread(delegate()
                {
                    while (!_stopRequested)
                    {
                        if (_stopEvent.WaitOne(400))
                        {
                            RequestStop();
                            return;
                        }
                    }
                });
                stopThread.IsBackground = true;
                stopThread.Start();

                var stateThread = new Thread(StateSyncLoop);
                stateThread.IsBackground = true;
                stateThread.Start();

                Console.WriteLine("A abafar o audio do PC (excepto Discord)... carrega em INSERT para parar.");
                Console.WriteLine();

                while (Native.GetMessage(out winMsg, IntPtr.Zero, 0, 0) > 0)
                {
                    if (winMsg.message == Native.WM_HOTKEY &&
                        (int)winMsg.wParam.ToInt64() == Native.HOTKEY_ID)
                    {
                        break;
                    }
                    Native.TranslateMessage(ref winMsg);
                    Native.DispatchMessage(ref winMsg);
                }

                _stopRequested = true;
                bool ok = TryRestoreAll();
                if (!ok)
                {
                    Console.WriteLine("[erro] Nem tudo foi restaurado.");
                    Console.WriteLine("        Corre o Recuperar.bat desta pasta.");
                    return 1;
                }

                _restored = true;
                try
                {
                    StateStore.Delete();
                }
                catch (Exception)
                {
                }

                Console.WriteLine();
                Console.WriteLine("Tudo restaurado. Obrigado e ate logo!");
                if (selfDelete)
                {
                    LaunchSelfDelete();
                }
                return 0;
            }
        }

        // ------------------------------------------------------------------
        // Paragem externa (--parar) e recuperacao sem instancia activa
        // ------------------------------------------------------------------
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
                return RestoreFromFileState();
            }
            catch (UnauthorizedAccessException)
            {
                return RestoreFromFileState();
            }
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

        private static int RestoreFromFileState()
        {
            Dictionary<string, string> state = StateStore.Load();
            string original;
            state.TryGetValue("taskmgr", out original);
            string changed;
            state.TryGetValue("taskmgr_changed", out changed);

            bool ok = true;
            if (changed == "1" && !TaskManagerGuard.TryRestore(original))
            {
                ok = false;
            }
            try
            {
                AutostartManager.Disable();
            }
            catch (Exception)
            {
                ok = false;
            }

            List<string> muted = StateStore.LoadMuted();
            if (muted.Count > 0)
            {
                var muter = new SessionMuter(delegate(string message) { Console.WriteLine(message); });
                try
                {
                    muter.RestoreKeys(muted);
                }
                catch (Exception)
                {
                    ok = false;
                }
            }

            SoundSource.CleanupLeftovers();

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

        // ------------------------------------------------------------------
        // Diagnostico (--list / --play-test): nao mexe em nada do sistema
        // ------------------------------------------------------------------
        private static int RunDiagnostics(string mode)
        {
            Console.WriteLine("== Diagnostico do VerityAudio ==");
            PrankPlayer player = null;
            try
            {
                if (mode == "--play-test")
                {
                    string error;
                    _mp3Path = SoundSource.Prepare(out error);
                    if (_mp3Path == null)
                    {
                        Console.WriteLine("[erro] " + error);
                        return 2;
                    }
                    player = new PrankPlayer();
                    if (!player.Start(_mp3Path, out error))
                    {
                        Console.WriteLine("[erro] nao deu para tocar: " + error);
                        return 2;
                    }
                    Console.WriteLine("A tocar: " + Path.GetFileName(_mp3Path) + " (4 segundos)");
                    bool ok = player.Trigger();
                    Console.WriteLine("Trigger -> " + ok + " (" + player.LastTriggerInfo + ")");
                    Thread.Sleep(4000);
                    Console.WriteLine("Ainda a tocar? " + player.IsPlaying);
                }

                var muter = new SessionMuter(delegate(string message) { Console.WriteLine(message); });
                muter.Sweep(true, false); // so lista, nao abafa nada
                Console.WriteLine("== fim da lista ==");
                return 0;
            }
            finally
            {
                if (player != null)
                {
                    player.Stop();
                }
                SoundSource.Cleanup();
            }
        }

        // ------------------------------------------------------------------
        // Ferramentas de recuperacao / teste
        // ------------------------------------------------------------------
        private static int RunUnmuteAll()
        {
            var muter = new SessionMuter(delegate(string message) { Console.WriteLine(message); });
            int restored = muter.UnmuteAllExceptDiscord();
            Console.WriteLine("Sessoes desbloqueadas: " + restored);
            return 0;
        }

        private static int RunMeterTest()
        {
            var muter = new SessionMuter(delegate(string message) { Console.WriteLine(message); });
            Console.WriteLine("== ANTES (nada alterado) ==");
            muter.Sweep(true, false);
            Console.WriteLine("== a abafar tudo... ==");
            muter.Sweep(false, true);
            Thread.Sleep(700);
            Console.WriteLine("== DURANTE (abafado) ==");
            muter.Sweep(true, false);
            Console.WriteLine("== a repor ==");
            int restored = muter.UnmuteAllExceptDiscord();
            Console.WriteLine("sessoes repostas: " + restored);
            return 0;
        }

        private static int RunTestTaskMgr()
        {
            Console.WriteLine("Vou tentar fechar o Gestor de Tarefas durante 20 segundos.");
            Console.WriteLine("Abre o taskmgr agora (Ctrl+Shift+Esc)...");
            var blocker = new TaskManagerBlocker(delegate(string message) { Console.WriteLine(message); });
            blocker.Start();
            Thread.Sleep(20000);
            blocker.Stop();
            Console.WriteLine("Fim do teste.");
            return 0;
        }

        // ------------------------------------------------------------------
        // Restauracao
        // ------------------------------------------------------------------
        private static bool TryRestoreAll()
        {
            bool ok = true;
            try
            {
                if (_player != null) _player.Stop();
            }
            catch (Exception)
            {
                ok = false;
            }
            SoundSource.Cleanup();
            try
            {
                if (_muter != null) _muter.Restore();
            }
            catch (Exception)
            {
                ok = false;
            }
            try
            {
                if (_blocker != null) _blocker.Stop();
            }
            catch (Exception)
            {
                ok = false;
            }
            try
            {
                if (_taskMgrChanged && _originalTaskMgr != null &&
                    !TaskManagerGuard.TryRestore(_originalTaskMgr))
                {
                    ok = false;
                }
            }
            catch (Exception)
            {
                ok = false;
            }
            try
            {
                AutostartManager.Disable();
            }
            catch (Exception)
            {
                ok = false;
            }

            if (_hotkeyRegistered)
            {
                try
                {
                    Native.UnregisterHotKey(IntPtr.Zero, Native.HOTKEY_ID);
                }
                catch (Exception)
                {
                }
                _hotkeyRegistered = false;
            }
            if (_hook != IntPtr.Zero)
            {
                try
                {
                    Native.UnhookWindowsHookEx(_hook);
                }
                catch (Exception)
                {
                }
                _hook = IntPtr.Zero;
            }
            return ok;
        }

        private static void OnProcessExit()
        {
            if (_restored)
            {
                return;
            }
            if (TryRestoreAll())
            {
                _restored = true;
                try
                {
                    StateStore.Delete();
                }
                catch (Exception)
                {
                }
            }
        }

        // ------------------------------------------------------------------
        // Sinais de paragem
        // ------------------------------------------------------------------
        private static void RequestStop()
        {
            for (int i = 0; i < 50; i++)
            {
                if (Native.PostThreadMessage(_mainThreadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero))
                {
                    return;
                }
                Thread.Sleep(100);
            }
        }

        private static IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                long msg = wParam.ToInt64();
                if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN)
                {
                    var info = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                        lParam, typeof(Native.KBDLLHOOKSTRUCT));

                    // Ctrl+Shift+Esc = abrir o Gestor de Tarefas -> engolir.
                    if (info.vkCode == Native.VK_ESCAPE &&
                        (Native.GetAsyncKeyState((int)Native.VK_CONTROL) & 0x8000) != 0 &&
                        (Native.GetAsyncKeyState((int)Native.VK_SHIFT) & 0x8000) != 0)
                    {
                        if (!_shortcutBlockLogged)
                        {
                            _shortcutBlockLogged = true;
                            Console.WriteLine(" > Gestor de Tarefas: atalho bloqueado.");
                        }
                        return (IntPtr)1;
                    }

                    if (!_hotkeyRegistered && info.vkCode == Native.VK_INSERT)
                    {
                        RequestStop();
                        return (IntPtr)1; // engole a tecla enquanto o prank corre
                    }
                }
            }
            return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        // ------------------------------------------------------------------
        // Estado persistido (recuperacao apos crash)
        // ------------------------------------------------------------------
        private static void SaveState()
        {
            List<string> muted = _muter != null
                ? _muter.MutedByUsSnapshot()
                : new List<string>();
            StateStore.Save(State, muted);
        }

        private static void StateSyncLoop()
        {
            int lastCount = -1;
            while (!_stopRequested)
            {
                Thread.Sleep(1000);
                if (_stopRequested || _muter == null)
                {
                    return;
                }
                List<string> muted = _muter.MutedByUsSnapshot();
                if (muted.Count != lastCount)
                {
                    lastCount = muted.Count;
                    try
                    {
                        SaveState();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Utilitarios
        // ------------------------------------------------------------------
        private static void LaunchSelfDelete()
        {
            // O cmd e' criado com CreateProcess (Unicode), por isso os caminhos
            // com acentos ("Ratinhos engraçados") nao tem problema.
            // So apaga os ficheiros DO PROGRAMA: o teu mp3 nunca e' tocado.
            string stateFile = StateStore.FilePath;
            string command = "ping -n 3 127.0.0.1 >nul & del /f /q \"" +
                _exePath + "\" \"" + stateFile + "\"" +
                " & del /f /q \"%TEMP%\\VerityAudio\\*.mp3\" & rmdir \"%TEMP%\\VerityAudio\"";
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
                Console.WriteLine("        Podes apagar o VerityAudio.exe a mao.");
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine("VerityAudio - prank de audio");
            Console.WriteLine("  (sem argumentos)  corre o prank");
            Console.WriteLine("  --list           lista as sessoes de audio (nao muda nada)");
            Console.WriteLine("  --play-test      toca 4s e lista as sessoes");
            Console.WriteLine("  --parar          para e restaura tudo (ou recupera apos crash)");
            Console.WriteLine("  --dessilenciar   tira o mute de tudo menos o Discord");
            Console.WriteLine("  --testar-taskmgr testa o bloqueio do Gestor de Tarefas");
            Console.WriteLine("  --testar-medidor testa a deteccao de audio (abafa e repoe)");
            Console.WriteLine("  --sem-apagar     nao se auto-apaga ao parar (para testes)");
            Console.WriteLine("  --ajuda          esta ajuda");
            Console.WriteLine();
            Console.WriteLine("Recuperar.bat restaura o PC mesmo se o programa falhar.");
        }
    }
}
