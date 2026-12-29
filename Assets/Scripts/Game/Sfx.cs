using System;
using UnityEngine;

namespace Catena4.Game
{
    /// <summary>Suoni sintetizzati da codice (nessun file audio) e vibrazione. Tutto si spegne dalle impostazioni.</summary>
    public sealed class Sfx
    {
        const int Rate = 44100;
        readonly AudioSource _fx, _chain;
        readonly Func<bool> _sound, _haptics;
        readonly AudioClip _drop, _note, _snap, _brilliant, _event, _flip, _win, _lose, _tap, _tick, _coin;

        public Sfx(GameObject host, Func<bool> sound, Func<bool> haptics)
        {
            _sound = sound; _haptics = haptics;
            _fx = host.AddComponent<AudioSource>(); _fx.playOnAwake = false;
            _chain = host.AddComponent<AudioSource>(); _chain.playOnAwake = false;
            _drop = Clip("drop", 0.12f, t => Tone(t, 150f - 500f * t) * Decay(t, 32f) * 0.9f + Noise() * Decay(t, 90f) * 0.25f);
            _note = Clip("note", 0.28f, t => (Tone(t, 440f) + 0.35f * Tone(t, 880f)) * Decay(t, 14f) * 0.5f);
            _snap = Clip("snap", 0.14f, t => (Noise() * 0.7f + Tone(t, 90f)) * Decay(t, 45f) * 0.7f);
            _brilliant = Clip("brilliant", 0.85f, t => (Note(t, 0f, 784f) + Note(t, 0.09f, 988f) + Note(t, 0.18f, 1319f) + Note(t, 0.27f, 1568f)) * 0.3f);
            _event = Clip("event", 0.4f, t => (Note(t, 0f, 523f) + Note(t, 0.14f, 392f)) * 0.4f);
            _flip = Clip("flip", 0.8f, t => Tone(t, 120f + 260f * t) * Mathf.Sin(t / 0.8f * Mathf.PI) * 0.35f + Noise() * Mathf.Sin(t / 0.8f * Mathf.PI) * 0.08f);
            _win = Clip("win", 0.9f, t => (Note(t, 0f, 523f) + Note(t, 0.12f, 659f) + Note(t, 0.24f, 784f) + Note(t, 0.36f, 1047f)) * 0.3f);
            _lose = Clip("lose", 0.7f, t => (Note(t, 0f, 330f) + Note(t, 0.18f, 262f) + Note(t, 0.36f, 208f)) * 0.3f);
            _tap = Clip("tap", 0.05f, t => Tone(t, 660f) * Decay(t, 90f) * 0.3f);
            _tick = Clip("tick", 0.05f, t => Tone(t, 1000f) * Decay(t, 100f) * 0.35f);
            _coin = Clip("coin", 0.4f, t => (Note(t, 0f, 988f) + Note(t, 0.07f, 1319f)) * 0.3f);
        }

        static readonly System.Random Rnd = new System.Random(4);
        static float Noise() { return (float)Rnd.NextDouble() * 2f - 1f; }
        static float Tone(float t, float hz) { return Mathf.Sin(2f * Mathf.PI * hz * t); }
        static float Decay(float t, float k) { return Mathf.Exp(-k * t) * Mathf.Clamp01(t * 400f); }
        static float Note(float t, float at, float hz) { return t < at ? 0f : (Tone(t - at, hz) + 0.25f * Tone(t - at, hz * 2f)) * Decay(t - at, 7f); }

        static AudioClip Clip(string name, float seconds, Func<float, float> wave)
        {
            int n = (int)(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
                data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f) * Mathf.Clamp01((n - i) / 400f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void Play(AudioClip c, float volume) { if (_sound()) _fx.PlayOneShot(c, volume); }

        public void Drop() { Play(_drop, 0.8f); }
        public void Tap() { Play(_tap, 0.6f); }
        public void Tick() { Play(_tick, 0.6f); }
        public void Event() { Play(_event, 0.8f); Buzz(20, 0); }
        public void Flip() { Play(_flip, 0.9f); Buzz(30, 1); }
        public void Win() { Play(_win, 0.9f); }
        public void Lose() { Play(_lose, 0.8f); }
        public void Coin() { Play(_coin, 0.8f); }
        public void Break() { Play(_snap, 0.9f); Buzz(35, 1); }
        public void Brilliant() { Play(_brilliant, 1f); Buzz(60, 2); }

        /// <summary>Stessa nota, piu' acuta di un grado a ogni anello della catena, fino a 10.</summary>
        public void Chain(int chain)
        {
            int[] scale = { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16 };       // maggiore, in semitoni
            int k = Mathf.Clamp(chain - 1, 0, Catena4.Core.Combo.MaxChain - 1);
            _chain.pitch = Mathf.Pow(2f, scale[k] / 12f);
            if (_sound()) _chain.PlayOneShot(_note, 0.8f);
            Buzz(12, 0);
        }

        /// <summary>strength: 0 leggera, 1 media, 2 forte.</summary>
        void Buzz(int ms, int strength) { if (_haptics()) Native.Haptic(ms, strength); }
    }
}
