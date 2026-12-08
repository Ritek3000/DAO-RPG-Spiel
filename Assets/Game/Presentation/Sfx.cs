using System;
using UnityEngine;

namespace DAO.Game
{
    /// <summary>Kleine, zur Laufzeit erzeugte Geräusche, bis es richtige Tondateien gibt.</summary>
    sealed class Sfx
    {
        const int Rate = 22050;
        readonly AudioSource source;
        public readonly AudioClip Step, Swing, Hit, Block, Fall, Click, Win, Lose, Twang, Reload;

        public Sfx(AudioSource source)
        {
            this.source = source;
            var random = new System.Random(7);
            float Noise() => (float)(random.NextDouble() * 2 - 1);

            Step = Make("Schritt", 0.08f, t => Noise() * 0.16f * Decay(t, 40));
            Swing = Make("Hieb", 0.18f, t => Noise() * 0.2f * Mathf.Sin(Mathf.PI * t / 0.18f));
            Hit = Make("Treffer", 0.22f, t => (Sine(95, t) * 0.7f + Noise() * 0.4f) * Decay(t, 18));
            Block = Make("Parade", 0.35f, t =>
                (Sine(1250, t) + Sine(1870, t) * 0.6f + Sine(2630, t) * 0.4f) * 0.2f * Decay(t, 11));
            Fall = Make("Sturz", 0.4f, t => (Sine(60, t) * 0.8f + Noise() * 0.2f) * Decay(t, 9));
            Click = Make("Klick", 0.04f, t => Sine(700, t) * 0.2f * Decay(t, 60));
            Win = Make("Sieg", 0.9f, t => Sine(t < 0.2f ? 392 : t < 0.4f ? 494 : 587, t) * 0.25f * Decay(t, 2));
            Lose = Make("Niederlage", 0.9f, t => Sine(t < 0.3f ? 220 : t < 0.6f ? 185 : 147, t) * 0.3f * Decay(t, 2));
            Twang = Make("Sehne", 0.25f, t => (Sine(240 - 180 * t, t) * 0.4f + Noise() * 0.1f) * Decay(t, 14));
            Reload = Make("Laden", 0.3f, t => Noise() * (Mathf.Sin(t * 75) > 0.7f ? 0.18f : 0.02f) * Decay(t, 5));
        }

        public void Play(AudioClip clip) => source.PlayOneShot(clip);

        static float Sine(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);
        static float Decay(float t, float rate) => Mathf.Exp(-rate * t);

        static AudioClip Make(string name, float seconds, Func<float, float> wave)
        {
            var data = new float[(int)(seconds * Rate)];
            for (var i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1, 1);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
