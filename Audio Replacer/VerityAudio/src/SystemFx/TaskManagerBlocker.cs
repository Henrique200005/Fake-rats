using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;

// "Vigia" do Gestor de Tarefas: enquanto o prank corre, se o taskmgr abrir
// e fechado logo de seguida. Nao modifica NENHUMA definicao do Windows -
// por isso nao ha nada a restaurar: basta parar o programa.
// (A chave HKCU\...\Policies e' de leitura sem elevacao, por isso a politica
//  de registo so e' usada como extra quando o programa corre como admin.)
namespace VerityAudio.SystemFx
{
    internal sealed class TaskManagerBlocker
    {
        private readonly Action<string> _log;
        private readonly HashSet<int> _askedToClose = new HashSet<int>();
        private readonly HashSet<int> _warned = new HashSet<int>();
        private Thread _thread;
        private volatile bool _stop;

        public TaskManagerBlocker(Action<string> log)
        {
            _log = log ?? delegate { };
        }

        public void Start()
        {
            _stop = false;
            _thread = new Thread(Loop);
            _thread.IsBackground = true;
            _thread.Name = "verity-taskmgr";
            _thread.Start();
        }

        public void Stop()
        {
            _stop = true;
            if (_thread != null && _thread.IsAlive)
            {
                _thread.Join(2000);
            }
        }

        private void Loop()
        {
            while (!_stop)
            {
                try
                {
                    BlockOnce();
                }
                catch (Exception)
                {
                }
                for (int i = 0; i < 5 && !_stop; i++)
                {
                    Thread.Sleep(50); // ~4 verificacoes por segundo
                }
            }
        }

        private void BlockOnce()
        {
            Process[] running;
            try
            {
                running = Process.GetProcessesByName("taskmgr");
            }
            catch (Exception)
            {
                return;
            }

            var alive = new HashSet<int>();
            foreach (Process process in running)
            {
                int pid;
                try
                {
                    pid = process.Id;
                }
                catch (Exception)
                {
                    process.Dispose();
                    continue;
                }

                alive.Add(pid);
                try
                {
                    if (process.HasExited)
                    {
                        continue;
                    }

                    if (!_askedToClose.Contains(pid))
                    {
                        // 1.o pedido: fecho "educado"
                        _askedToClose.Add(pid);
                        try
                        {
                            process.CloseMainWindow();
                        }
                        catch (Exception)
                        {
                        }
                        continue;
                    }

                    // continuou aberto -> fecha a forceta
                    process.Kill();
                    _askedToClose.Remove(pid);
                    _log("Gestor de Tarefas: bloqueado.");
                }
                catch (Win32Exception ex)
                {
                    if (_warned.Add(pid))
                    {
                        _log("Gestor de Tarefas: sem permissao para fechar (pid " +
                            pid + "): " + ex.Message);
                    }
                }
                catch (InvalidOperationException)
                {
                    // terminou entretanto
                }
                catch (NotSupportedException)
                {
                }
                finally
                {
                    process.Dispose();
                }
            }

            var gone = new List<int>();
            foreach (int pid in _askedToClose)
            {
                if (!alive.Contains(pid))
                {
                    gone.Add(pid);
                }
            }
            for (int i = 0; i < gone.Count; i++)
            {
                _askedToClose.Remove(gone[i]);
                _warned.Remove(gone[i]);
            }
        }
    }
}
