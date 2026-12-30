using System;
using System.IO;
using System.Media;

// Generates 4 distinct offline WAV audio stings in memory for varied jumpscares.
namespace BonziPrank.SystemFx
{
    internal static class JumpscareAudio
    {
        private static readonly byte[][] Variants =
        {
            BuildVariant(0),
            BuildVariant(1),
            BuildVariant(2),
            BuildVariant(3)
        };

        public static void Play(int variant)
        {
            try
            {
                int idx = Math.Abs(variant) % Variants.Length;
                var stream = new MemoryStream(Variants[idx], false);
                var player = new SoundPlayer(stream);
                player.Play();
            }
            catch (Exception)
            {
            }
        }

        private static byte[] BuildVariant(int variant)
        {
            const int sampleRate = 44100;
            double durationSeconds = variant == 2 ? 0.72 : 0.58;
            int totalSamples = (int)(sampleRate * durationSeconds);
            int dataBytes = totalSamples * 2;

            using (var ms = new MemoryStream(44 + dataBytes))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);

                var rng = new Random(1337 + variant * 97);
                for (int i = 0; i < totalSamples; i++)
                {
                    double t = (double)i / sampleRate;
                    double env = Math.Exp(-t * (variant == 1 ? 2.6 : 3.6));
                    double mixed;

                    if (variant == 0)
                    {
                        double s1 = Math.Sin(2.0 * Math.PI * (760.0 + 340.0 * Math.Sin(t * 95.0)) * t);
                        double s2 = Math.Sign(Math.Sin(2.0 * Math.PI * 195.0 * t));
                        double noise = (rng.NextDouble() * 2.0 - 1.0) * 0.55;
                        mixed = (0.45 * s1 + 0.35 * s2 + 0.35 * noise) * env;
                    }
                    else if (variant == 1)
                    {
                        // Heavy distorted low screech + buzz
                        double bass = Math.Sign(Math.Sin(2.0 * Math.PI * (110.0 + 45.0 * Math.Sin(t * 40.0)) * t));
                        double harsh = Math.Sin(2.0 * Math.PI * (520.0 + 600.0 * t) * t);
                        double noise = (rng.NextDouble() * 2.0 - 1.0) * 0.65;
                        mixed = (0.42 * bass + 0.30 * harsh + 0.38 * noise) * env;
                    }
                    else if (variant == 2)
                    {
                        // Staccato alarm bursts
                        double gate = Math.Sin(2.0 * Math.PI * 14.0 * t) > -0.1 ? 1.0 : 0.15;
                        double tone = Math.Sin(2.0 * Math.PI * 980.0 * t) + 0.6 * Math.Sin(2.0 * Math.PI * 1310.0 * t);
                        double noise = (rng.NextDouble() * 2.0 - 1.0) * 0.45;
                        mixed = (0.42 * tone + 0.35 * noise) * env * gate;
                    }
                    else
                    {
                        // Rising siren shriek
                        double freq = 420.0 + 1450.0 * (t / durationSeconds);
                        double shriek = Math.Sign(Math.Sin(2.0 * Math.PI * freq * t));
                        double sub = Math.Sin(2.0 * Math.PI * 140.0 * t);
                        double noise = (rng.NextDouble() * 2.0 - 1.0) * 0.5;
                        mixed = (0.45 * shriek + 0.25 * sub + 0.35 * noise) * env;
                    }

                    if (mixed > 1.0) mixed = 1.0;
                    if (mixed < -1.0) mixed = -1.0;
                    bw.Write((short)(mixed * 29000));
                }

                return ms.ToArray();
            }
        }
    }
}
