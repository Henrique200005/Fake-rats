using System;
using System.Speech.Synthesis;

// Speaks lines aloud via Windows TTS (SpeechSynthesizer) and updates the
// speech bubble on the UI thread.
namespace BonziPrank.SystemFx
{
    internal sealed class VoiceEngine : IDisposable
    {
        private readonly SpeechSynthesizer _synth;
        private readonly Action<string> _onSpeakUi;
        private bool _disposed;

        public VoiceEngine(Action<string> onSpeakUi)
        {
            _onSpeakUi = onSpeakUi;
            try
            {
                _synth = new SpeechSynthesizer();
                _synth.SetOutputToDefaultAudioDevice();
                _synth.Volume = 100;
                _synth.Rate = 0;
            }
            catch (Exception)
            {
                _synth = null;
            }
        }

        public bool IsSpeaking
        {
            get
            {
                if (_synth == null || _disposed)
                {
                    return false;
                }
                try
                {
                    return _synth.State == SynthesizerState.Speaking;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        public void Speak(string text, int stage, bool interrupt)
        {
            if (string.IsNullOrEmpty(text) || _disposed)
            {
                return;
            }

            if (_onSpeakUi != null)
            {
                try
                {
                    _onSpeakUi(text);
                }
                catch (Exception)
                {
                }
            }

            if (_synth == null)
            {
                return;
            }

            try
            {
                if (interrupt)
                {
                    _synth.SpeakAsyncCancelAll();
                }
                else if (_synth.State == SynthesizerState.Speaking)
                {
                    return;
                }

                // Gets slightly slower and heavier as the prank escalates
                int rate = 0;
                if (stage == 1) rate = -1;
                else if (stage == 2) rate = -2;
                else if (stage >= 3) rate = -3;

                _synth.Rate = rate;
                _synth.SpeakAsync(text);
            }
            catch (Exception)
            {
            }
        }

        public void StopAll()
        {
            if (_synth == null || _disposed)
            {
                return;
            }
            try
            {
                _synth.SpeakAsyncCancelAll();
            }
            catch (Exception)
            {
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            if (_synth != null)
            {
                try
                {
                    _synth.SpeakAsyncCancelAll();
                    _synth.Dispose();
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
