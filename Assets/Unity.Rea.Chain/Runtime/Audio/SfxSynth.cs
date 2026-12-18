using UnityEngine;

namespace MindAttic.Chain
{
    /// <summary>
    /// U.CHN-T194: procedural clips for the sounds the original's wav set never had (angel hurt, heart pickup, game
    /// over, pause, resume, round start). Built once and shared by every seat's <see cref="ChainAudio"/>.
    /// </summary>
    public static class SfxSynth
    {
        private const int Rate = 44100;

        private static AudioClip _hurt, _heart, _gameOver, _pause, _resume, _roundStart;

        /// <summary>The built-in clip for <paramref name="sound"/>, or null if it has one from the wav set.</summary>
        public static AudioClip For(ChainSound sound)
        {
            switch (sound)
            {
                case ChainSound.AngelHurt: return _hurt ?? (_hurt = Hurt());
                case ChainSound.HeartPickup: return _heart ?? (_heart = Notes("heart_pickup", 0.09f, 0.35f, 1047f, 1319f, 1568f, 2093f));
                case ChainSound.GameOver: return _gameOver ?? (_gameOver = Notes("game_over", 0.32f, 0.45f, 392f, 330f, 262f, 196f));
                case ChainSound.Paused: return _pause ?? (_pause = Notes("pause", 0.07f, 0.3f, 880f, 587f));
                case ChainSound.Resumed: return _resume ?? (_resume = Notes("resume", 0.07f, 0.3f, 587f, 880f));
                case ChainSound.RoundStart: return _roundStart ?? (_roundStart = RoundStart());
                default: return null;
            }
        }

        /// <summary>A low, falling thud with a little grit: something hit the angel.</summary>
        private static AudioClip Hurt()
        {
            const float length = 0.22f;
            var samples = new float[(int)(Rate * length)];
            var random = new System.Random(194);
            var phase = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)Rate;
                var frequency = Mathf.Lerp(260f, 90f, t / length);
                phase += 2f * Mathf.PI * frequency / Rate;
                var envelope = Mathf.Exp(-t * 14f) * Mathf.Clamp01(t * 400f);
                var noise = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 40f);
                samples[i] = (Mathf.Sin(phase) * 0.7f + noise * 0.3f) * envelope * 0.6f;
            }

            return Clip("angel_hurt", samples);
        }

        /// <summary>A bright rising sweep with a shimmer on top: a new round.</summary>
        private static AudioClip RoundStart()
        {
            const float length = 0.6f;
            var samples = new float[(int)(Rate * length)];
            var phase = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)Rate;
                var frequency = Mathf.Lerp(330f, 990f, Mathf.Sqrt(t / length));
                phase += 2f * Mathf.PI * frequency / Rate;
                var envelope = Mathf.Clamp01(t * 60f) * Mathf.Clamp01((length - t) * 5f);
                samples[i] = (Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2f)) * envelope * 0.35f;
            }

            return Clip("round_start", samples);
        }

        /// <summary>One soft bell-like note after another, each <paramref name="noteLength"/> seconds.</summary>
        private static AudioClip Notes(string name, float noteLength, float gain, params float[] frequencies)
        {
            var tail = noteLength * 2f;
            var samples = new float[(int)(Rate * (noteLength * (frequencies.Length - 1) + tail))];
            for (var n = 0; n < frequencies.Length; n++)
            {
                var start = (int)(Rate * noteLength * n);
                var count = (int)(Rate * tail);
                for (var i = 0; i < count && start + i < samples.Length; i++)
                {
                    var t = i / (float)Rate;
                    var envelope = Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * 4f / tail);
                    var w = 2f * Mathf.PI * frequencies[n] * t;
                    samples[start + i] += (Mathf.Sin(w) + 0.25f * Mathf.Sin(w * 2f)) * envelope * gain;
                }
            }

            return Clip(name, samples);
        }

        private static AudioClip Clip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
