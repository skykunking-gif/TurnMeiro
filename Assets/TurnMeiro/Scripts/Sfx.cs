using System;
using UnityEngine;

namespace TurnMeiro
{
    /// <summary>効果音をその場で合成して鳴らす（外部アセット不要）。</summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        AudioSource src;
        public AudioClip hit, bump, checkpoint, fail, goal, click, roll, rotate;
        const int SR = 44100;
        static readonly System.Random rnd = new System.Random(7);

        void Awake()
        {
            I = this;
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            hit = Make("hit", 0.07f, t => (Sine(1700, t) * 0.5f + Noise() * 0.5f) * Mathf.Exp(-t * 70f));
            bump = Make("bump", 0.25f, t => Sine(520 + 300 * Mathf.Exp(-t * 20f), t) * Mathf.Exp(-t * 14f));
            click = Make("click", 0.05f, t => Sine(1200, t) * Mathf.Exp(-t * 90f));
            rotate = Make("rotate", 0.12f, t => Sine(300 + 900 * t, t) * 0.4f * Mathf.Sin(Mathf.PI * t / 0.12f));
            checkpoint = Make("cp", 0.6f, t =>
                (t < 0.12f ? Sine(988, t) : Sine(1319, t)) * Mathf.Exp(-((t < 0.12f) ? t : t - 0.12f) * 6f) * 0.6f);
            fail = Make("fail", 0.7f, t => (Square(220 - 140 * t, t) * 0.25f + Noise() * 0.15f * Mathf.Exp(-t * 8f)) * Mathf.Exp(-t * 3f));
            goal = Make("goal", 1.4f, t =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                int i = Mathf.Min(3, (int)(t / 0.12f));
                float lt = t - i * 0.12f;
                float env = i < 3 ? Mathf.Exp(-lt * 8f) : Mathf.Exp(-lt * 2.2f);
                return (Sine(notes[i], t) * 0.5f + Sine(notes[i] * 2f, t) * 0.15f) * env;
            });
            // 転がり音（ローパスしたノイズのループ）
            float lp = 0, lp2 = 0;
            roll = Make("roll", 2f, t =>
            {
                lp += (Noise() - lp) * 0.06f;
                lp2 += (lp - lp2) * 0.15f;
                return lp2 * 3.5f * (0.8f + 0.2f * Mathf.Sin(t * 2f * Mathf.PI * 23f));
            });
        }

        static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Square(float f, float t) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
        static float Noise() => (float)(rnd.NextDouble() * 2.0 - 1.0);

        static AudioClip Make(string name, float dur, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(dur * SR);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)SR), -1f, 1f);
            // 端のプチノイズ防止
            int fade = name == "roll" ? 0 : Mathf.Min(200, n / 4);
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; data[i] *= k; data[n - 1 - i] *= k; }
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static void Play(AudioClip c, float vol = 1f)
        {
            if (I == null || c == null) return;
            I.src.PlayOneShot(c, Mathf.Clamp01(vol));
        }
    }
}
