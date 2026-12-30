using System;
using System.IO;
using System.Text;
using VerityAudio.Interop;

// Toca o som de pranka UMA vez por "evento de audio" (nunca em loop).
//
// IMPORTANTE: neste Windows o alias do MCI so e' reconhecido na thread que
// abriu o dispositivo ("play" noutra thread devolve o erro 263). Por isso o
// ficheiro NAO e' aberto no arranque: e' aberto na thread que dispara o som.
namespace VerityAudio.Audio
{
    internal sealed class PrankPlayer
    {
        private const string Alias = "verityPrankAudio";
        private string _path;
        private bool _opened;
        private bool _paused;

        /// So valida o ficheiro; a abertura real acontece no primeiro Trigger.
        public bool Start(string filePath, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                error = "ficheiro de audio nao encontrado";
                return false;
            }
            _path = filePath;
            _opened = false;
            _paused = false;
            return true;
        }

        public bool IsPlaying
        {
            get
            {
                if (!_opened)
                {
                    return false;
                }
                var buffer = new StringBuilder(64);
                if (Native.mciSendString("status " + Alias + " mode", buffer, buffer.Capacity, IntPtr.Zero) != 0)
                {
                    return false;
                }
                return buffer.ToString().Trim().ToLowerInvariant() == "playing";
            }
        }

        /// Toca o som do inicio, ou retoma-o se estava em pausa.
        /// Devolve false se ja estava a tocar.
        public bool Trigger()
        {
            if (_path == null)
            {
                LastTriggerInfo = "sem ficheiro";
                return false;
            }

            string error;
            if (!_opened && !Open(out error))
            {
                LastTriggerInfo = "abrir falhou: " + error;
                return false;
            }

            // Estava em pausa (o video foi posto em pausa): retoma no mesmo sitio.
            if (_paused)
            {
                int resumed = Native.mciSendString("resume " + Alias, null, 0, IntPtr.Zero);
                if (resumed != 0)
                {
                    resumed = Native.mciSendString("play " + Alias, null, 0, IntPtr.Zero);
                }
                if (resumed == 0)
                {
                    _paused = false;
                    LastTriggerInfo = "retomado";
                    return true;
                }
                _opened = false; // dispositivo perdeu-se: reabre do inicio
            }

            if (IsPlaying)
            {
                LastTriggerInfo = "ja a tocar";
                return false;
            }

            Native.mciSendString("seek " + Alias + " to start", null, 0, IntPtr.Zero);
            int result = Native.mciSendString("play " + Alias, null, 0, IntPtr.Zero);

            if (result != 0)
            {
                // O alias pode ter desaparecido (por exemplo, se o dispositivo
                // foi fechado): reabre e tenta mais uma vez.
                _opened = false;
                if (Open(out error))
                {
                    Native.mciSendString("seek " + Alias + " to start", null, 0, IntPtr.Zero);
                    result = Native.mciSendString("play " + Alias, null, 0, IntPtr.Zero);
                }
            }

            if (result == 0)
            {
                _paused = false;
                LastTriggerInfo = "a tocar";
                return true;
            }
            LastTriggerInfo = "play falhou: " + MciError(result);
            return false;
        }

        /// Pausa o som (ex.: o video que o disparou foi posto em pausa).
        public bool Pause()
        {
            if (!_opened || _paused)
            {
                return false;
            }
            if (!IsPlaying)
            {
                return false;
            }
            int result = Native.mciSendString("pause " + Alias, null, 0, IntPtr.Zero);
            if (result != 0)
            {
                return false;
            }
            _paused = true;
            LastTriggerInfo = "em pausa";
            return true;
        }

        public void Stop()
        {
            if (!_opened)
            {
                return;
            }
            Native.mciSendString("stop " + Alias, null, 0, IntPtr.Zero);
            Native.mciSendString("close " + Alias, null, 0, IntPtr.Zero);
            _opened = false;
            _paused = false;
        }

        /// Ultima informacao do Trigger (para diagnostico).
        public string LastTriggerInfo { get; private set; }

        private bool Open(out string error)
        {
            error = null;
            string quoted = "\"" + _path + "\"";
            int result = Native.mciSendString(
                "open " + quoted + " type mpegvideo alias " + Alias, null, 0, IntPtr.Zero);
            if (result != 0)
            {
                result = Native.mciSendString(
                    "open " + quoted + " alias " + Alias, null, 0, IntPtr.Zero);
            }
            if (result != 0)
            {
                error = MciError(result);
                return false;
            }
            _opened = true;
            return true;
        }

        private static string MciError(int code)
        {
            var buffer = new StringBuilder(256);
            if (Native.mciGetErrorString(code, buffer, buffer.Capacity) != 0)
            {
                return buffer.ToString();
            }
            return "erro MCI " + code;
        }
    }
}
