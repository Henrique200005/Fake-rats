using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using VerityAudio.Interop;

// Vigia as sessoes de audio do PC:
//   * abafa (mute) todas excepto o proprio programa e o Discord;
//   * detecta quando algum programa COMECA a usar o audio e avisa o
//     programa (evento AudioActivity) para tocar o som UMA vez (sem loop);
//   * guarda o estado original de cada sessao para repor no fim.
namespace VerityAudio.Audio
{
    internal sealed class SessionMuter
    {
        private delegate bool SessionVisitor(
            string key, uint pid, string name, ISimpleAudioVolume volume, int state, float peak);

        private const float PeakThreshold = 0.005f;

        private readonly int _selfPid = Process.GetCurrentProcess().Id;
        private readonly Dictionary<string, bool> _originalMute = new Dictionary<string, bool>();
        private readonly List<string> _mutedByUs = new List<string>();
        private readonly object _sync = new object();
        private readonly Action<string> _log;
        private Thread _thread;
        private volatile bool _stop;
        private bool _errorLogged;

        public SessionMuter(Action<string> log)
        {
            _log = log ?? delegate { };
        }

        /// Disparado quando um programa (que nao o Discord nem nos) usa o audio.
        public event Action AudioActivity;

        /// Disparado quando esse audio deixa de sair (ex.: video em pausa).
        public event Action AudioSilence;

        /// Disparado quando abafamos uma sessao nova (para gravar o estado ja).
        public event Action MuteListChanged;

        // ---- ciclo activo -------------------------------------------------

        public void Start()
        {
            _stop = false;
            _thread = new Thread(Loop);
            _thread.IsBackground = true;
            _thread.Name = "verity-audio";
            // STA: o MCI (mp3) so carrega o controlador numa thread STA, e o
            // alias so existe na thread que abriu o dispositivo.
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        private void Loop()
        {
            // O audio conta como "a tocar" enquanto houver som. So damos a
            // sessao por terminada depois de ~1s de silencio, para nao pausar
            // o som do Verity nas pausas naturais entre frases.
            bool active = false;
            int silentTicks = 0;

            while (!_stop)
            {
                bool nowActive = false;
                try
                {
                    nowActive = Sweep(false, true);
                }
                catch (Exception ex)
                {
                    // sessoes podem morrer a meio da enumeracao; tentar de novo
                    if (!_errorLogged)
                    {
                        _errorLogged = true;
                        _log(" > [audio] erro na varredura: " + ex.GetType().Name +
                            ": " + ex.Message);
                    }
                }

                if (nowActive)
                {
                    silentTicks = 0;
                    if (!active)
                    {
                        active = true;
                        Raise(AudioActivity);
                    }
                }
                else
                {
                    if (active)
                    {
                        silentTicks++;
                        if (silentTicks >= 4) // ~1s de silencio
                        {
                            active = false;
                            Raise(AudioSilence);
                        }
                    }
                }

                for (int i = 0; i < 5 && !_stop; i++)
                {
                    Thread.Sleep(50); // ciclo de ~250ms
                }
            }
        }

        private static void Raise(Action handler)
        {
            if (handler == null)
            {
                return;
            }
            try
            {
                handler();
            }
            catch (Exception)
            {
            }
        }

        // ---- varredura -----------------------------------------------------

        /// <param name="verbose">imprime cada sessao encontrada</param>
        /// <param name="apply">false = apenas simular (diagnostico), sem mudar nada</param>
        /// <returns>true se algum programa (fora Discord/nos) estiver a usar o audio</returns>
        public bool Sweep(bool verbose, bool apply)
        {
            bool active = false;

            ForEachSession(delegate(string key, uint pid, string name,
                ISimpleAudioVolume volume, int state, float peak)
            {
                bool isSelf = pid == 0 || pid == _selfPid;
                bool isDiscord = name != null &&
                    name.StartsWith("discord", StringComparison.OrdinalIgnoreCase);

                bool isMuted;
                if (volume.GetMute(out isMuted) != 0)
                {
                    return false;
                }

                if (verbose)
                {
                    string tag;
                    if (isSelf) tag = "PROPRIO (nao sera abafado)";
                    else if (isDiscord) tag = "DISCORD (protegido)";
                    else if (isMuted) tag = "abafado";
                    else tag = "SERA ABAFADO";
                    _log("  pid " + pid + " | " + (name ?? "?") +
                        " | pico " + peak.ToString("0.000") +
                        " | " + (state == 0 ? "a tocar" : "parado") +
                        " | " + tag);
                }

                if (isSelf || isDiscord)
                {
                    return false;
                }

                // "a usar o audio" = nivel de som audivel nesta sessao.
                // O medidor de pico mostra o som real mesmo com o audio abafado,
                // por isso e' o sinal certo (o "estado" da sessao e' pouco fiavel).
                if (peak > PeakThreshold)
                {
                    active = true;
                }

                if (isMuted || !apply)
                {
                    return false;
                }

                lock (_sync)
                {
                    if (!_originalMute.ContainsKey(key))
                    {
                        _originalMute.Add(key, false);
                    }
                }

                if (volume.SetMute(true, Guid.Empty) == 0)
                {
                    bool added = false;
                    lock (_sync)
                    {
                        if (!_mutedByUs.Contains(key))
                        {
                            _mutedByUs.Add(key);
                            added = true;
                        }
                    }
                    if (added)
                    {
                        Action handler = MuteListChanged;
                        if (handler != null)
                        {
                            try
                            {
                                handler();
                            }
                            catch (Exception)
                            {
                            }
                        }
                    }
                }
                return false;
            });

            return active;
        }

        // ---- paragem / recuperacao ----------------------------------------

        public void Restore()
        {
            _stop = true;
            if (_thread != null && _thread.IsAlive)
            {
                _thread.Join(3000);
            }

            HashSet<string> keys;
            lock (_sync)
            {
                keys = new HashSet<string>(_mutedByUs);
                _mutedByUs.Clear();
                _originalMute.Clear();
            }
            Unmute(keys);
        }

        /// Recupera sessoes abafadas a partir de uma lista persistida (apos crash).
        public void RestoreKeys(IList<string> keys)
        {
            if (keys == null || keys.Count == 0)
            {
                return;
            }
            Unmute(new HashSet<string>(keys));
        }

        /// Recuperacao de emergencia: tira o mute de tudo menos o Discord.
        public int UnmuteAllExceptDiscord()
        {
            int restored = 0;
            ForEachSession(delegate(string key, uint pid, string name,
                ISimpleAudioVolume volume, int state, float peak)
            {
                if (pid == 0 || pid == _selfPid)
                {
                    return false;
                }
                if (name != null && name.StartsWith("discord", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                bool isMuted;
                if (volume.GetMute(out isMuted) != 0 || !isMuted)
                {
                    return false;
                }
                if (volume.SetMute(false, Guid.Empty) == 0)
                {
                    restored++;
                }
                return false;
            });
            return restored;
        }

        public List<string> MutedByUsSnapshot()
        {
            lock (_sync)
            {
                return new List<string>(_mutedByUs);
            }
        }

        private void Unmute(HashSet<string> keys)
        {
            if (keys == null || keys.Count == 0)
            {
                return;
            }
            int restored = 0;
            ForEachSession(delegate(string key, uint pid, string name,
                ISimpleAudioVolume volume, int state, float peak)
            {
                if (!keys.Contains(key))
                {
                    return false;
                }
                bool isMuted;
                if (volume.GetMute(out isMuted) != 0 || !isMuted)
                {
                    return false;
                }
                if (volume.SetMute(false, Guid.Empty) == 0)
                {
                    restored++;
                }
                return false;
            });
            _log("Audio reposto em " + restored + " sessao(oes).");
        }

        // ---- enumeracao Core Audio ----------------------------------------

        private void ForEachSession(SessionVisitor visitor)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            object managerObject = null;
            IAudioSessionEnumerator sessions = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorObject();
                if (enumerator.GetDefaultAudioEndpoint(Native.E_RENDER, Native.E_MULTIMEDIA, out device) != 0
                    || device == null)
                {
                    return;
                }

                Guid iidManager = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
                if (device.Activate(ref iidManager, Native.CLSCTX_ALL, IntPtr.Zero, out managerObject) != 0
                    || managerObject == null)
                {
                    return;
                }

                var manager = (IAudioSessionManager2)managerObject;
                if (manager.GetSessionEnumerator(out sessions) != 0 || sessions == null)
                {
                    return;
                }

                int count;
                if (sessions.GetCount(out count) != 0)
                {
                    return;
                }

                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl control = null;
                    try
                    {
                        if (sessions.GetSession(i, out control) != 0 || control == null)
                        {
                            continue;
                        }

                        var control2 = control as IAudioSessionControl2;
                        var volume = control as ISimpleAudioVolume;
                        if (control2 == null || volume == null)
                        {
                            continue;
                        }

                        uint pid;
                        if (control2.GetProcessId(out pid) != 0)
                        {
                            continue;
                        }

                        string key;
                        if (control2.GetSessionInstanceIdentifier(out key) != 0 || string.IsNullOrEmpty(key))
                        {
                            key = "pid:" + pid;
                        }

                        int state;
                        if (control.GetState(out state) != 0)
                        {
                            state = 1;
                        }

                        float peak = 0f;
                        var meter = control as IAudioMeterInformation;
                        if (meter != null && meter.GetPeakValue(out peak) != 0)
                        {
                            peak = 0f;
                        }

                        visitor(key, pid, GetProcessName(pid), volume, state, peak);
                    }
                    catch (COMException)
                    {
                        // sessao invalida / processo terminou entretanto
                    }
                    catch (ArgumentException)
                    {
                    }
                    finally
                    {
                        if (control != null)
                        {
                            Marshal.ReleaseComObject(control);
                        }
                    }
                }
            }
            finally
            {
                if (sessions != null) Marshal.ReleaseComObject(sessions);
                if (managerObject != null) Marshal.ReleaseComObject(managerObject);
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        private static string GetProcessName(uint pid)
        {
            if (pid == 0)
            {
                return null;
            }
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
