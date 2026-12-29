using System;
using UnityEngine;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// Suoni sintetizzati da codice (nessun file audio) e vibrazione. Una sola famiglia di materiali: pietra da go sul legno,
    /// bambu', corda di koto, campana rin. Tutto si spegne dalle impostazioni.
    /// </summary>
    public sealed class Sfx
    {
        const int Rate = 44100;
        readonly AudioSource _fx, _chain, _stone;
        readonly Func<bool> _sound, _haptics;
        readonly System.Random _vary = new System.Random();
        readonly AudioClip _drop, _koto, _dull, _rin, _bamboo, _wind, _win, _lose, _tap, _tick, _coin;

        public Sfx(GameObject host, Func<bool> sound, Func<bool> haptics)
        {
            _sound = sound; _haptics = haptics;
            _fx = Source(host); _chain = Source(host); _stone = Source(host);

            // pietra sul legno: attacco secco, due modi della pietra, corpo della tavola
            _drop = Clip("stone", 0.22f, b => { Noise(b, 0f, 0.5f, 700f); Mode(b, 0f, 2350f, 0.45f, 95f); Mode(b, 0f, 3720f, 0.2f, 140f); Mode(b, 0f, 540f, 0.5f, 42f); Mode(b, 0f, 262f, 0.32f, 34f); }, 0.8f);
            _koto = Clip("koto", 1.1f, b => Pluck(b, 0f, 293.66f, 1f), 0.6f);
            // tempio di legno smorzato: secco e basso, non punitivo
            _dull = Clip("dull", 0.26f, b => { Noise(b, 0f, 0.25f, 420f); Mode(b, 0f, 188f, 0.8f, 26f); Mode(b, 0f, 301f, 0.35f, 38f); }, 0.7f);
            _rin = Clip("rin", 2.6f, b => { Bell(b, 0f, 830f, 1f); Pluck(b, 0.02f, 587.33f, 0.35f); }, 0.6f);
            // shishi-odoshi: due colpi di bambu' vuoto
            _bamboo = Clip("bamboo", 0.5f, b => { Knock(b, 0f, 610f, 1f); Knock(b, 0.17f, 470f, 0.7f); }, 0.65f);
            _wind = Clip("wind", 1f, Wind, 0.4f);
            _win = Clip("win", 2.4f, b => { Pluck(b, 0f, 293.66f, 0.8f); Pluck(b, 0.13f, 440f, 0.8f); Pluck(b, 0.26f, 493.88f, 0.8f); Pluck(b, 0.42f, 587.33f, 1f); Bell(b, 0.44f, 1174.7f, 0.25f); }, 0.65f);
            _lose = Clip("lose", 1.6f, b => { Pluck(b, 0f, 220f, 0.9f); Pluck(b, 0.24f, 164.81f, 0.9f); }, 0.55f);
            _tap = Clip("tap", 0.05f, b => { Noise(b, 0f, 0.4f, 900f); Mode(b, 0f, 1150f, 0.4f, 150f); }, 0.22f);
            _tick = Clip("tick", 0.09f, b => Knock(b, 0f, 980f, 0.8f), 0.4f);
            _coin = Clip("coin", 1.4f, b => { Bell(b, 0f, 1318.5f, 0.8f); Bell(b, 0.09f, 1760f, 0.6f); }, 0.4f);
        }

        static AudioSource Source(GameObject host) { var s = host.AddComponent<AudioSource>(); s.playOnAwake = false; return s; }

        // ---- sintesi ----

        static readonly System.Random Rnd = new System.Random(4);

        /// <summary>Riempie il buffer, porta il picco a `peak` e sfuma la coda (niente click finali).</summary>
        static AudioClip Clip(string name, float seconds, Action<float[]> fill, float peak)
        {
            var b = new float[(int)(seconds * Rate)];
            fill(b);
            float max = 0.0001f; foreach (float v in b) max = Mathf.Max(max, Mathf.Abs(v));
            int tail = Mathf.Min(b.Length / 3, 4000);
            for (int i = 0; i < b.Length; i++) b[i] *= peak / max * Mathf.Clamp01((b.Length - i) / (float)tail);
            var clip = AudioClip.Create(name, b.Length, 1, Rate, false);
            clip.SetData(b, 0);
            return clip;
        }

        /// <summary>Un modo di vibrazione: sinusoide smorzata.</summary>
        static void Mode(float[] b, float at, float hz, float gain, float decay)
        {
            for (int i = (int)(at * Rate), k = 0; i < b.Length; i++, k++)
            {
                float t = k / (float)Rate;
                b[i] += gain * Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-decay * t) * Mathf.Clamp01(t * 3000f);
            }
        }

        /// <summary>Attacco: soffio di rumore brevissimo.</summary>
        static void Noise(float[] b, float at, float gain, float decay)
        {
            for (int i = (int)(at * Rate), k = 0; i < b.Length; i++, k++)
                b[i] += gain * ((float)Rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-decay * k / Rate);
        }

        static void Knock(float[] b, float at, float hz, float gain)
        {
            Noise(b, at, 0.25f * gain, 600f); Mode(b, at, hz, gain, 34f); Mode(b, at, hz * 2.42f, 0.3f * gain, 70f);
        }

        /// <summary>Campana: parziali non armonici, ognuno sdoppiato di poco per il battimento lento.</summary>
        static void Bell(float[] b, float at, float hz, float gain)
        {
            Mode(b, at, hz, 0.5f * gain, 1.7f); Mode(b, at, hz * 1.0025f, 0.4f * gain, 1.8f);
            Mode(b, at, hz * 2.71f, 0.22f * gain, 3.6f); Mode(b, at, hz * 5.1f, 0.08f * gain, 8f);
        }

        /// <summary>Corda pizzicata (Karplus-Strong).</summary>
        static void Pluck(float[] b, float at, float hz, float gain)
        {
            int n = Mathf.RoundToInt(Rate / hz); var ring = new float[n]; float prev = 0f;
            for (int i = 0; i < n; i++) { float v = (float)Rnd.NextDouble() * 2f - 1f; prev = 0.45f * prev + 0.55f * v; ring[i] = prev; }
            for (int i = (int)(at * Rate), k = 0; i < b.Length; i++, k++)
            {
                int j = k % n; float v = ring[j];
                ring[j] = 0.4975f * (v + ring[(j + 1) % n]);
                b[i] += gain * v;
            }
        }

        /// <summary>Un soffio che sale e si posa: accompagna il ribaltamento.</summary>
        static void Wind(float[] b)
        {
            float low = 0f, lower = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length, swell = Mathf.Sin(t * Mathf.PI);
                float cut = 0.03f + 0.12f * swell;
                low += cut * ((float)Rnd.NextDouble() * 2f - 1f - low); lower += 0.02f * (low - lower);
                b[i] = (low - lower) * swell * swell;
            }
        }

        // ---- eventi del gioco ----

        void Play(AudioClip c, float volume) { if (_sound()) _fx.PlayOneShot(c, volume); }

        /// <summary>Pietra posata: piu' grave in fondo alla colonna, un filo piu' scura quella dell'avversario, mai due volte identica.</summary>
        public void Drop(int row, int piece)
        {
            float side = piece == Piece.Hum ? 1f : piece == Piece.Ai ? 0.92f : 0.78f;
            _stone.pitch = side * (0.96f + 0.018f * row) * (0.985f + 0.03f * (float)_vary.NextDouble());
            if (_sound()) _stone.PlayOneShot(_drop, 0.9f);
            Buzz(10, 0);
        }
        public void Tap() { Play(_tap, 1f); }
        public void Tick() { Play(_tick, 0.8f); }
        public void Event() { Play(_bamboo, 0.9f); Buzz(20, 0); }
        public void Flip() { Play(_wind, 1f); Buzz(30, 1); }
        public void Win() { Play(_win, 1f); }
        public void Lose() { Play(_lose, 0.9f); }
        public void Coin() { Play(_coin, 0.9f); }
        public void Break() { Play(_dull, 0.9f); Buzz(35, 1); }
        public void Brilliant() { Play(_rin, 1f); Buzz(60, 2); }

        /// <summary>La stessa corda, un grado piu' su a ogni anello della catena, fino a 10. Scala yo (pentatonica giapponese): nessun salto stona.</summary>
        public void Chain(int chain)
        {
            int[] scale = { 0, 2, 5, 7, 9, 12, 14, 17, 19, 21 };       // semitoni
            int k = Mathf.Clamp(chain - 1, 0, Combo.MaxChain - 1);
            _chain.pitch = Mathf.Pow(2f, scale[k] / 12f);
            if (_sound()) _chain.PlayOneShot(_koto, 0.8f);
            Buzz(12, 0);
        }

        /// <summary>strength: 0 leggera, 1 media, 2 forte.</summary>
        void Buzz(int ms, int strength) { if (_haptics()) Native.Haptic(ms, strength); }
    }
}
