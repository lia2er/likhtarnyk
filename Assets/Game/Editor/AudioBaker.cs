using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Likhtarnyk.EditorTools
{
    /// <summary>
    /// Синтезує музику та звуки у WAV. Лад — гармонічний ля мінор з опорою на ре
    /// (так званий український дорійський): ре мі фа соль# ля сі до.
    /// </summary>
    public sealed class AudioBaker
    {
        const int Rate = 44100;

        /// <summary>Стереодоріжка, що замикається в безшовне коло.</summary>
        sealed class Track
        {
            public readonly float[] left, right;
            public readonly int loop;

            public Track(float seconds)
            {
                loop = (int)(seconds * Rate);
                left = new float[loop];
                right = new float[loop];
            }

            public void Add(float[] sound, float at, float gain, float pan = 0f)
            {
                int start = (int)(at * Rate);
                float l = gain * Mathf.Sqrt((1f - pan) / 2f) * 1.414f, r = gain * Mathf.Sqrt((1f + pan) / 2f) * 1.414f;
                for (int i = 0; i < sound.Length; i++)
                {
                    int k = (start + i) % loop; // хвіст переходить на початок кола
                    left[k] += sound[i] * l;
                    right[k] += sound[i] * r;
                }
            }

            /// <summary>Проста просторова луна. Два проходи, щоб хвіст ліг і на початок.</summary>
            public void Reverb(float wet)
            {
                Reverb(left, wet, new[] { 1557, 1617, 1491, 1422 }, new[] { 225, 556 });
                Reverb(right, wet, new[] { 1580, 1640, 1514, 1445 }, new[] { 248, 579 });
            }

            void Reverb(float[] data, float wet, int[] combs, int[] passes)
            {
                var output = new float[loop];
                foreach (int length in combs)
                {
                    var line = new float[length];
                    float low = 0f;
                    for (int i = 0; i < loop * 2; i++)
                    {
                        float echo = line[i % length];
                        low = echo * 0.72f + low * 0.28f;
                        line[i % length] = data[i % loop] * 0.25f + low * 0.82f;
                        if (i >= loop) output[i - loop] += echo;
                    }
                }
                foreach (int length in passes)
                {
                    var line = new float[length];
                    for (int i = 0; i < loop * 2; i++)
                    {
                        float echo = line[i % length], source = output[i % loop];
                        float value = echo - 0.5f * source;
                        line[i % length] = source + echo * 0.5f;
                        if (i >= loop) output[i - loop] = value;
                    }
                }
                for (int i = 0; i < loop; i++) data[i] += output[i] * wet;
            }
        }

        readonly string folder;
        readonly System.Random random = new System.Random(42);

        public AudioBaker(string folder)
        {
            this.folder = folder;
            Directory.CreateDirectory(folder);
        }

        // ---------- Інструменти ----------

        static float Hz(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);
        float Noise() => (float)random.NextDouble() * 2f - 1f;

        /// <summary>
        /// Щипок струни: кобза чи бандура. Обертони складаємо напряму, а не з випадкового шуму:
        /// так кожна нота має повний основний тон і починається з нуля, без клацання.
        /// </summary>
        float[] Pluck(float midi, float seconds, float bright = 0.5f)
        {
            const float Release = 0.18f, Position = 0.19f; // де щипнули: частка довжини струни
            var data = new float[(int)((seconds + Release) * Rate)];
            float hz = Hz(midi) * (1f + 0.0005f * Noise()), touch = 1f + 0.12f * Noise(); // рука щоразу трохи інша
            bright = Mathf.Clamp01(bright + 0.07f * Noise());
            float ring = Mathf.Clamp(5.2f - (midi - 45f) * 0.06f, 1.7f, 5.2f); // за скільки секунд нота стихає
            for (int n = 1; n <= 30; n++)
            {
                float partial = hz * n * Mathf.Sqrt(1f + 0.00009f * n * n); // справжня струна трохи жорстка
                if (partial > 11000f) break;
                float gain = Mathf.Abs(Mathf.Sin(n * Mathf.PI * Position)) / Mathf.Pow(n, 2f - 0.9f * bright) * Body(partial);
                float fade = 6.9f / ring * (1f + 0.22f * (n - 1) + partial / 3500f);
                // Струна коливається у двох площинах: одна згасає швидко, друга довго тягнеться.
                Ring(data, partial, gain * 0.72f, fade * 1.5f);
                Ring(data, partial * 1.0004f, gain * 0.28f, fade * 0.55f);
            }
            float low = 0f;
            for (int i = 0; i < 700 && i < data.Length; i++)
            {
                low += (Noise() - low) * 0.3f;
                data[i] += low * 0.25f * bright * Mathf.Sin(Mathf.PI * i / 700f) * Mathf.Exp(-i / 160f); // палець торкає струну
            }
            Shape(data, 0.0015f, Release);
            return Level(data, 0.13f * touch * (1f - (midi - 60f) * 0.007f));
        }

        /// <summary>Синусоїда, що згасає.</summary>
        static void Ring(float[] data, float hz, float gain, float fade)
        {
            double step = 2.0 * Math.PI * hz / Rate, damp = Math.Exp(-fade / Rate);
            double turnX = Math.Cos(step) * damp, turnY = Math.Sin(step) * damp, x = gain, y = 0;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] += (float)y;
                double next = x * turnX - y * turnY;
                y = x * turnY + y * turnX;
                x = next;
            }
        }

        /// <summary>Дерев'яний корпус підсилює кілька смуг.</summary>
        static float Body(float hz)
        {
            float Peak(float at, float width, float gain) => gain * Mathf.Exp(-(hz - at) * (hz - at) / (width * width));
            return 0.75f + Peak(210f, 90f, 0.5f) + Peak(440f, 150f, 0.45f) + Peak(1100f, 350f, 0.3f) + Peak(2600f, 700f, 0.25f);
        }

        /// <summary>Плавний початок і кінець ноти.</summary>
        static void Shape(float[] data, float attack, float release)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float edge = Mathf.Min(1f, i / (attack * Rate)), tail = Mathf.Min(1f, (data.Length - i) / (release * Rate));
                data[i] *= edge * edge * (3f - 2f * edge) * tail * tail * (3f - 2f * tail);
            }
        }

        /// <summary>Вирівнює гучність ноти за її першою чвертю секунди.</summary>
        static float[] Level(float[] data, float target)
        {
            int count = Mathf.Min(data.Length, Rate / 4);
            float sum = 1e-9f;
            for (int i = 0; i < count; i++) sum += data[i] * data[i];
            float gain = target / Mathf.Sqrt(sum / count);
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
            return data;
        }

        /// <summary>
        /// Смичкові: четверо грають майже в унісон. Кінець ноти накладається на початок наступної,
        /// тож мелодія тягнеться, а не рветься.
        /// </summary>
        float[] Bow(float midi, float seconds, float bright, float attack = 0.06f, float release = 0.22f)
        {
            var data = new float[(int)((seconds + release) * Rate)];
            float[] detune = { 1f, 0.9968f, 1.0029f, 1.0052f }, gains = { 1f, 0.5f, 0.5f, 0.3f }, phases = { 0f, 0.13f, 0.81f, 0.27f }, speed = { 33f, 30f, 35f, 31.5f };
            float hz = Hz(midi), a = 0f, b = 0f, breath = 0f, slow = 0f;
            float top = Mathf.Min(6500f, Mathf.Lerp(900f, 2600f, bright) + hz * 2f);
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate, sum = 0f;
                float depth = 0.0032f * Mathf.Clamp01((t - 0.18f) * 4f); // вібрато лише на довгих нотах
                for (int v = 0; v < 4; v++)
                {
                    float step = hz * detune[v] * (1f + depth * Mathf.Sin(t * speed[v] + v)) / Rate;
                    phases[v] = (phases[v] + step) % 1f;
                    sum += gains[v] * Saw(phases[v], step);
                }
                breath += (Noise() - breath) * 0.25f;
                slow += (breath - slow) * 0.05f;
                sum += (breath - slow) * 0.16f; // шурхіт смичка
                float press = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(t / (attack * 2f)));
                float cutoff = 1f - Mathf.Exp(-2f * Mathf.PI * top * press / Rate);
                a += (sum - a) * cutoff;
                b += (a - b) * cutoff;
                data[i] = b;
            }
            Shape(data, attack, release);
            return Level(data, 0.2f);
        }

        /// <summary>Пилка зі згладженим зломом, щоб високі ноти не скреготіли.</summary>
        static float Saw(float phase, float step)
        {
            float value = phase * 2f - 1f;
            if (phase < step) { float x = phase / step; value -= x + x - x * x - 1f; }
            else if (phase > 1f - step) { float x = (phase - 1f) / step; value -= x * x + x + x + 1f; }
            return value;
        }

        /// <summary>Сопілка: м'який тон, вібрато й трохи подиху.</summary>
        float[] Flute(float midi, float seconds)
        {
            var data = new float[(int)((seconds + 0.12f) * Rate)];
            double phase = 0;
            float breath = 0f, hz = Hz(midi);
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                float vibrato = 1f + 0.006f * Mathf.Sin(t * 33f) * Mathf.Clamp01(t * 3f - 0.4f) - 0.012f * Mathf.Exp(-t * 40f);
                phase += hz * vibrato / Rate;
                float p = (float)(phase % 1.0) * 2f * Mathf.PI;
                breath += (Noise() - breath) * 0.22f;
                float envelope = Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((data.Length - i) / (0.12f * Rate));
                data[i] = envelope * (Mathf.Sin(p) + 0.24f * Mathf.Sin(2f * p) + 0.1f * Mathf.Sin(3f * p) + 0.09f * breath);
            }
            return data;
        }

        /// <summary>Глибока підкладка з розстроєних пилок крізь низькочастотний фільтр.</summary>
        float[] Pad(float midi, float seconds, float cutoff, float attack = 0.7f)
        {
            var data = new float[(int)((seconds + attack) * Rate)];
            float hz = Hz(midi), a = 0f, b = 0f;
            var phases = new float[3];
            float[] detune = { 0.996f, 1f, 1.0045f };
            for (int i = 0; i < data.Length; i++)
            {
                float sum = 0f;
                for (int v = 0; v < 3; v++)
                {
                    phases[v] = (phases[v] + hz * detune[v] / Rate) % 1f;
                    sum += phases[v] * 2f - 1f;
                }
                a += (sum / 3f - a) * cutoff;
                b += (a - b) * cutoff;
                float envelope = Mathf.Clamp01(i / (attack * Rate)) * Mathf.Clamp01((data.Length - i) / (attack * Rate));
                data[i] = b * envelope;
            }
            return data;
        }

        float[] Bass(float midi, float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float phase = 0f, hz = Hz(midi);
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                phase = (phase + hz / Rate) % 1f;
                float triangle = 1f - 4f * Mathf.Abs(phase - 0.5f);
                data[i] = (Mathf.Sin(phase * 2f * Mathf.PI) + 0.3f * triangle) * Mathf.Clamp01(t * 80f) * Mathf.Exp(-t * 1.6f) * Mathf.Clamp01((seconds - t) * 20f);
            }
            return data;
        }

        float[] Drum(float from, float to, float seconds, float noise)
        {
            var data = new float[(int)(seconds * Rate)];
            float phase = 0f, low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length;
                phase += Mathf.Lerp(to, from, Mathf.Exp(-t * 12f)) / Rate;
                low += (Noise() - low) * 0.35f;
                data[i] = Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Exp(-t * 5f) + low * noise * Mathf.Exp(-t * 22f);
            }
            return data;
        }

        float[] Shaker(float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length, n = Noise();
                low += (n - low) * 0.5f;
                data[i] = (n - low) * Mathf.Sin(Mathf.Min(1f, t * 5f) * Mathf.PI / 2f) * Mathf.Exp(-t * 6f);
            }
            return data;
        }

        // ---------- Ноти ----------

        static readonly Dictionary<char, int> NoteBase = new Dictionary<char, int> { ['C'] = 0, ['D'] = 2, ['E'] = 4, ['F'] = 5, ['G'] = 7, ['A'] = 9, ['B'] = 11 };

        /// <summary>«A4», «G#4» → номер MIDI.</summary>
        static int Midi(string note)
        {
            bool sharp = note.Length > 2 && note[1] == '#';
            return (note[note.Length - 1] - '0' + 1) * 12 + NoteBase[note[0]] + (sharp ? 1 : 0);
        }

        static IEnumerable<(float beat, float length, int midi)> Melody(string score)
        {
            float beat = 0f;
            foreach (var token in score.Split(new[] { ' ', '|', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split(':');
                float length = float.Parse(parts[1], CultureInfo.InvariantCulture);
                if (parts[0] != "R") yield return (beat, length, Midi(parts[0]));
                beat += length;
            }
        }

        static int[] Chord(string name)
        {
            switch (name)
            {
                case "Dm": return new[] { 50, 57, 62, 65, 69 };
                case "Am": return new[] { 45, 57, 60, 64, 69 };
                case "E": return new[] { 40, 56, 59, 64, 68 };
                case "F": return new[] { 41, 57, 60, 65, 69 };
                case "C": return new[] { 48, 55, 60, 64, 67 };
                case "G": return new[] { 43, 55, 59, 62, 67 };
                default: throw new ArgumentException(name);
            }
        }

        const string NightChords = "Dm Dm Am Am E E Am Am Dm Dm F Am Dm E Am Am";
        const string NightMelody = @"D5:1.5 E5:.5 F5:1 E5:1 | D5:1 A4:1 D5:2 | C5:1.5 B4:.5 A4:1 C5:1 | E5:3 R:1 |
            E5:1 D5:.5 C5:.5 B4:1 G#4:1 | B4:1 C5:.5 D5:.5 E5:2 | C5:1 B4:.5 A4:.5 B4:1 G#4:1 | A4:3 R:1 |
            F5:1.5 E5:.5 D5:1 F5:1 | A5:2 F5:1 E5:.5 D5:.5 | C5:1 F5:1 A5:1 G5:.5 F5:.5 | E5:3 R:1 |
            D5:.5 E5:.5 F5:1 E5:.5 D5:.5 C5:1 | B4:1 D5:1 C5:.5 B4:.5 G#4:1 | A4:1 C5:1 B4:.5 A4:.5 G#4:1 | A4:3 R:1";

        // ---------- Музика ----------

        public void Music(Art art)
        {
            art.musicMenu = Menu();
            art.musicWorlds = new[] { Night(), SwampNight(), FrostNight(), AshesNight() };
            art.musicTavern = Tavern();
            art.musicDrums = NightDrums();
            art.musicBoss = Boss();
            art.musicDawn = Dawn();
        }

        AudioClip Menu()
        {
            const float beat = 60f / 66f;
            var chords = NightChords.Split(' ');
            var track = new Track(beat * 4f * chords.Length);
            int[] pattern = { 0, 2, 3, 4 };
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * beat;
                for (int i = 0; i < 4; i++) track.Add(Pluck(chord[pattern[i]], 3f, 0.35f), at + i * beat, 0.3f, (i - 1.5f) * 0.25f);
                track.Add(Pad(chord[0], 4f * beat, 0.035f), at, 0.35f);
                track.Add(Pad(chord[2], 4f * beat, 0.04f), at, 0.16f, -0.4f);
                track.Add(Pad(chord[3], 4f * beat, 0.04f), at, 0.14f, 0.4f);
            }
            foreach (var (b, length, midi) in Melody(NightMelody))
                if (b >= 16f) track.Add(Flute(midi, length * beat * 0.96f), b * beat, 0.12f, 0.15f);
            track.Reverb(0.55f);
            return Save("Music Menu", track, 0.5f);
        }

        const float NightBeat = 60f / 92f;

        AudioClip Night()
        {
            var chords = NightChords.Split(' ');
            var track = new Track(NightBeat * 4f * chords.Length);
            int[] pattern = { 0, 2, 1, 3, 4, 3, 2, 3 };
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * NightBeat;
                for (int i = 0; i < 8; i++) track.Add(Pluck(chord[pattern[i]], 1.7f, 0.45f), at + i * NightBeat / 2f, i % 4 == 0 ? 0.3f : 0.2f, (i % 4 - 1.5f) * 0.3f);
                track.Add(Bass(chord[0] - 12, 1.9f * NightBeat), at, 0.3f);
                track.Add(Bass(chord[0] - 12, 1.9f * NightBeat), at + 2.5f * NightBeat, 0.2f);
                track.Add(Pad(chord[1], 4f * NightBeat, 0.03f), at, 0.2f);
            }
            foreach (var (b, length, midi) in Melody(NightMelody)) track.Add(Flute(midi, length * NightBeat * 0.95f), b * NightBeat, 0.13f, -0.1f);
            track.Reverb(0.4f);
            return Save("Music Night", track, 0.5f);
        }

        // Теми світів довжиною й темпом збігаються з нічною: барабани в них спільні.

        /// <summary>Болото: низько, в'язко, з булькотом.</summary>
        AudioClip SwampNight()
        {
            var chords = "Dm Dm Dm E Dm Dm Am E F F Dm Dm E E Am Dm".Split(' ');
            var track = new Track(NightBeat * 4f * chords.Length);
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * NightBeat;
                foreach (float b in new[] { 0f, 1.5f, 3f }) track.Add(Pluck(chord[b > 1f ? 1 : 0], 2.6f, 0.22f), at + b * NightBeat, 0.42f, b - 1.5f > 0f ? 0.35f : -0.25f);
                track.Add(Pad(chord[0] - 12, 4f * NightBeat, 0.05f), at, 0.5f);
                track.Add(Pad(chord[1], 4f * NightBeat, 0.03f), at, 0.24f, 0.3f);
                track.Add(Bass(chord[0] - 12, 3.4f * NightBeat), at, 0.32f);
                for (int i = 0; i < 3; i++)
                {
                    float hz = 190f + (float)random.NextDouble() * 260f;
                    track.Add(Tone(0.13f, hz, hz * 2.1f, 0.5f, 0.05f), at + (float)random.NextDouble() * 3.8f * NightBeat, 0.09f, (float)random.NextDouble() * 1.4f - 0.7f);
                }
            }
            const string theme = @"R:4 | D4:1.5 E4:.5 F4:2 | E4:1 D4:1 C4:1 D4:1 | B3:1 G#3:1 E4:2 | R:4 | F4:1.5 E4:.5 D4:2 | C4:1 E4:1 A4:1 G4:1 | G#4:3 R:1 |
                A4:2 F4:1 C5:1 | A4:1 G4:.5 F4:.5 C4:2 | D4:1 F4:1 A4:2 | D5:1 C5:.5 A4:.5 F4:2 | E4:1 G#4:1 B4:2 | D5:1 C5:.5 B4:.5 G#4:2 | A4:1 C5:.5 B4:.5 A4:1 E4:1 | D4:3 R:1";
            foreach (var (b, length, midi) in Melody(theme)) track.Add(Flute(midi, length * NightBeat * 0.97f), b * NightBeat, 0.17f, 0.12f);
            track.Reverb(0.55f);
            return Save("Music Swamp", track, 0.5f);
        }

        /// <summary>Гори: високі дзвіночки, вітер і багато повітря.</summary>
        AudioClip FrostNight()
        {
            var chords = "Am Am F F C C E E Am Am Dm Dm F E Am Am".Split(' ');
            var track = new Track(NightBeat * 4f * chords.Length);
            int[] pattern = { 1, 3, 2, 4, 3, 2, 4, 3 };
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * NightBeat;
                for (int i = 0; i < 8; i++) track.Add(Chime(chord[pattern[i]] + 24, 1.6f), at + i * NightBeat / 2f, i % 4 == 0 ? 0.13f : 0.08f, (i % 4 - 1.5f) * 0.45f);
                track.Add(Pad(chord[1] + 12, 4f * NightBeat, 0.05f, 1f), at, 0.16f, -0.5f);
                track.Add(Pad(chord[2] + 12, 4f * NightBeat, 0.05f, 1f), at, 0.14f, 0.5f);
                track.Add(Bass(chord[0] - 12, 2.6f * NightBeat), at, 0.26f);
                if (bar % 2 == 0) track.Add(Wind(8f * NightBeat), at, 0.2f, bar % 4 == 0 ? -0.6f : 0.6f);
            }
            const string theme = @"A5:2 E5:1 C5:1 | E5:3 R:1 | F5:1.5 E5:.5 C5:1 A4:1 | C5:3 R:1 | G5:2 E5:1 C5:1 | D5:1 E5:.5 D5:.5 C5:2 | B4:1 E5:1 G#5:2 | E5:3 R:1 |
                A5:1.5 G5:.5 E5:1 C5:1 | E5:2 A4:2 | D5:1 F5:1 A5:2 | G5:.5 F5:.5 E5:1 D5:2 | F5:1 E5:1 C5:1 A4:1 | B4:1 D5:1 G#4:2 | A4:3 R:1 | R:4";
            foreach (var (b, length, midi) in Melody(theme)) track.Add(Flute(midi, length * NightBeat * 0.97f), b * NightBeat, 0.1f, -0.15f);
            track.Reverb(0.8f);
            return Save("Music Frost", track, 0.5f);
        }

        /// <summary>Згарище: напористий низ і тривожна мелодія.</summary>
        AudioClip AshesNight()
        {
            var chords = "Dm Dm F E Dm Dm Am E Dm F Am E F E Dm Dm".Split(' ');
            var track = new Track(NightBeat * 4f * chords.Length);
            int[] riff = { 0, 0, 7, 0, 12, 0, 7, 8 };
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * NightBeat;
                for (int i = 0; i < 8; i++)
                {
                    track.Add(Bow(chord[0] - 12 + (riff[i] == 8 ? 1 : riff[i]), NightBeat * 0.44f, 0.15f, 0.03f, 0.16f), at + i * NightBeat / 2f, i % 4 == 0 ? 1.05f : 0.88f);
                    if (i % 2 == 1) track.Add(Pluck(chord[1 + i / 2 % 4] + 12, 0.9f, 0.85f), at + i * NightBeat / 2f, 0.16f, i % 4 == 1 ? -0.5f : 0.5f);
                }
                track.Add(Pad(chord[1], 4f * NightBeat, 0.06f), at, 0.22f, -0.3f);
                track.Add(Pad(chord[3], 4f * NightBeat, 0.06f), at, 0.18f, 0.3f);
                for (int i = 0; i < 7; i++) track.Add(Tone(0.02f, 2600f, 900f, 0.1f, 1.2f, 0.9f), at + (float)random.NextDouble() * 3.9f * NightBeat, 0.09f, (float)random.NextDouble() * 1.6f - 0.8f);
            }
            const string theme = @"D5:1 D5:.5 E5:.5 F5:2 | E5:1 D5:1 A4:2 | C5:1 F5:1 A5:1.5 G#5:.5 | E5:3 R:1 | D5:1 D5:.5 E5:.5 F5:1 A5:1 | G#5:1 A5:1 F5:2 | E5:1 C5:1 A4:1 B4:1 | G#4:3 R:1 |
                A5:1.5 G#5:.5 F5:1 E5:1 | F5:1 C5:1 A4:2 | E5:1 C5:.5 D5:.5 E5:2 | B4:1 D5:1 G#5:2 | A5:2 F5:1 C5:1 | B4:1 G#4:1 E5:2 | D5:1 F5:.5 E5:.5 D5:2 | D5:3 R:1";
            foreach (var (b, length, midi) in Melody(theme))
            {
                track.Add(Flute(midi, length * NightBeat * 0.93f), b * NightBeat, 0.11f, 0.15f);
                track.Add(Bow(midi - 12, length * NightBeat * 0.97f, 0.35f), b * NightBeat, 0.27f, -0.15f);
            }
            track.Reverb(0.3f);
            return Save("Music Ashes", track, 0.5f);
        }

        /// <summary>Шинок: жвавий козачок на бандурі й сопілці.</summary>
        AudioClip Tavern()
        {
            const float beat = 60f / 116f;
            var chords = "Am Am E Am Am Dm E Am C G Am E Dm Am E Am".Split(' ');
            var track = new Track(beat * 4f * chords.Length);
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * beat;
                for (int i = 0; i < 4; i++)
                {
                    track.Add(Bass(chord[0] + (i == 2 ? 7 : 0) - (chord[0] > 47 ? 12 : 0), 0.55f), at + i * beat, i % 2 == 0 ? 0.36f : 0.2f);
                    // Акорд на слабку долю, струни трохи врозбрід.
                    for (int s = 0; s < 3; s++) track.Add(Pluck(chord[2 + s] + 12, 0.8f, 0.55f), at + (i + 0.5f) * beat + s * 0.012f, 0.15f, 0.35f);
                }
                track.Add(Drum(140f, 58f, 0.3f, 0.3f), at, 0.42f);
                track.Add(Drum(140f, 58f, 0.3f, 0.3f), at + 2f * beat, 0.32f);
                for (int i = 0; i < 4; i++) track.Add(Shaker(0.1f), at + (i + 0.5f) * beat, 0.13f, -0.4f);
            }
            const string theme = @"E5:.5 A5:.5 G#5:.5 A5:.5 E5:1 C5:1 | E5:.5 D5:.5 C5:.5 B4:.5 A4:1 E5:1 | D5:.5 E5:.5 D5:.5 C5:.5 B4:1 G#4:1 | A4:.5 B4:.5 C5:.5 D5:.5 E5:2 |
                E5:.5 A5:.5 G#5:.5 A5:.5 C6:1 A5:1 | F5:.5 E5:.5 D5:.5 E5:.5 F5:1 D5:1 | E5:.5 D5:.5 C5:.5 B4:.5 G#4:.5 A4:.5 B4:1 | A4:1 A4:.5 B4:.5 A4:2 |
                G5:1 G5:.5 A5:.5 G5:.5 E5:.5 C5:1 | D5:1 G5:1 B4:.5 C5:.5 D5:1 | E5:.5 F5:.5 E5:.5 D5:.5 C5:1 A4:1 | B4:.5 C5:.5 D5:.5 B4:.5 G#4:2 |
                F5:1 F5:.5 G5:.5 A5:1 F5:1 | E5:.5 D5:.5 C5:.5 D5:.5 E5:1 A4:1 | B4:.5 C5:.5 D5:.5 C5:.5 B4:.5 A4:.5 G#4:1 | A4:1 E5:1 A4:2";
            foreach (var (b, length, midi) in Melody(theme))
            {
                track.Add(Pluck(midi, 1.1f, 0.65f), b * beat, 0.34f, -0.3f);
                if (b >= 32f) track.Add(Flute(midi + 12, length * beat * 0.85f), b * beat, 0.055f, 0.2f);
            }
            track.Reverb(0.22f);
            return Save("Music Tavern", track, 0.5f);
        }

        float[] Chime(float midi, float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float hz = Hz(midi);
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate, w = t * hz * 2f * Mathf.PI;
                data[i] = (Mathf.Sin(w) * Mathf.Exp(-t * 3f) + 0.35f * Mathf.Sin(w * 2.76f) * Mathf.Exp(-t * 7f)) * Mathf.Min(1f, i / 90f) * Mathf.Clamp01((seconds - t) * 5f);
            }
            return data;
        }

        float[] Wind(float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float a = 0f, b = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length, cutoff = 0.02f + 0.045f * Mathf.Sin(t * Mathf.PI) * (1f + 0.4f * Mathf.Sin(t * 19f));
                a += (Noise() - a) * cutoff;
                b += (a - b) * cutoff;
                data[i] = (a - b) * 4f * Mathf.Sin(t * Mathf.PI);
            }
            return data;
        }

        AudioClip NightDrums()
        {
            const int bars = 16;
            var track = new Track(NightBeat * 4f * bars);
            for (int bar = 0; bar < bars; bar++)
            {
                float at = bar * 4f * NightBeat;
                foreach (float b in new[] { 0f, 1.5f, 2f }) track.Add(Drum(150f, 52f, 0.45f, 0.35f), at + b * NightBeat, b == 1.5f ? 0.45f : 0.75f);
                foreach (float b in new[] { 1f, 3f }) track.Add(Drum(320f, 170f, 0.2f, 1.2f), at + b * NightBeat, 0.38f, 0.25f);
                for (int i = 0; i < 8; i++) track.Add(Shaker(0.13f), at + i * NightBeat / 2f, i % 2 == 0 ? 0.13f : 0.22f, -0.35f);
                if (bar % 4 == 3)
                    for (int i = 0; i < 4; i++) track.Add(Drum(260f - i * 35f, 120f - i * 14f, 0.25f, 0.6f), at + (3f + i * 0.25f) * NightBeat, 0.45f, -0.4f + i * 0.25f);
            }
            track.Reverb(0.18f);
            return Save("Music Drums", track, 0.5f);
        }

        AudioClip Boss()
        {
            const float beat = 60f / 140f;
            var chords = "Dm Dm E E Dm Dm F E Dm Dm Am Am F F E E".Split(' ');
            var track = new Track(beat * 4f * chords.Length);
            int[] riff = { 0, 0, 12, 0, 7, 0, 12, 7 };
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * beat;
                for (int i = 0; i < 8; i++)
                {
                    track.Add(Bow(chord[0] - 12 + riff[i], beat * 0.44f, 0.3f, 0.022f, 0.13f), at + i * beat / 2f, i % 4 == 0 ? 1.1f : 0.92f);
                    track.Add(Pluck(chord[1 + i % 4] + 12, 0.7f, 0.8f), at + i * beat / 2f, 0.12f, i % 2 == 0 ? -0.5f : 0.5f);
                    track.Add(Shaker(0.09f), at + i * beat / 2f, 0.2f, 0.3f);
                }
                foreach (float b in new[] { 0f, 0.75f, 2f, 2.75f }) track.Add(Drum(170f, 48f, 0.4f, 0.5f), at + b * beat, 0.85f);
                foreach (float b in new[] { 1f, 3f }) track.Add(Drum(300f, 150f, 0.22f, 2.2f), at + b * beat, 0.5f);
                track.Add(Pad(chord[2] + 12, 4f * beat, 0.09f, 0.2f), at, 0.16f, -0.3f);
                track.Add(Pad(chord[3] + 12, 4f * beat, 0.09f, 0.2f), at, 0.14f, 0.3f);
            }
            const string theme = @"D5:2 F5:1 E5:1 | D5:1 A4:1 D5:2 | E5:2 G#5:1 F5:1 | E5:3 R:1 | D5:2 F5:1 E5:1 | D5:1 A5:2 F5:1 | A5:1 G5:1 F5:1 E5:1 | G#4:2 B4:2 |
                A5:2 F5:1 D5:1 | F5:1 E5:1 D5:2 | C5:1 E5:1 A5:2 | E5:3 R:1 | F5:1 A5:1 C6:2 | A5:1 G5:1 F5:2 | E5:1 F5:1 E5:1 D5:1 | E5:3 R:1";
            foreach (var (b, length, midi) in Melody(theme))
            {
                track.Add(Bow(midi, length * beat * 0.97f, 0.6f, 0.045f, 0.2f), b * beat, 0.3f, 0.1f);
                track.Add(Bow(midi - 12, length * beat * 0.97f, 0.4f, 0.045f, 0.2f), b * beat, 0.28f, -0.1f);
            }
            track.Reverb(0.22f);
            return Save("Music Boss", track, 0.52f);
        }

        AudioClip Dawn()
        {
            const float beat = 60f / 80f;
            var chords = "F C G Am F C G C".Split(' ');
            var track = new Track(beat * 4f * chords.Length);
            int[] pattern = { 0, 2, 3, 4, 3, 2, 3, 4 };
            for (int bar = 0; bar < chords.Length; bar++)
            {
                var chord = Chord(chords[bar]);
                float at = bar * 4f * beat;
                for (int i = 0; i < 8; i++) track.Add(Pluck(chord[pattern[i]] + (i > 0 ? 12 : 0), 2.4f, 0.5f), at + i * beat / 2f, 0.22f, (i % 4 - 1.5f) * 0.35f);
                track.Add(Pad(chord[0], 4f * beat, 0.04f), at, 0.35f);
                track.Add(Pad(chord[2], 4f * beat, 0.06f), at, 0.2f, -0.4f);
                track.Add(Pad(chord[3], 4f * beat, 0.06f), at, 0.2f, 0.4f);
            }
            const string theme = @"A4:1 C5:1 F5:2 | E5:1.5 D5:.5 C5:2 | D5:1 E5:.5 D5:.5 B4:2 | C5:3 R:1 | A4:1 C5:1 F5:1 G5:1 | G5:1.5 F5:.5 E5:2 | D5:1 G5:1 F5:.5 E5:.5 D5:1 | C5:3 R:1";
            foreach (var (b, length, midi) in Melody(theme)) track.Add(Flute(midi, length * beat * 0.96f), b * beat, 0.15f, 0.1f);
            track.Reverb(0.5f);
            return Save("Music Dawn", track, 0.5f);
        }

        // ---------- Звуки ----------

        /// <summary>Тон із ковзанням і шумом. Обвідна: миттєвий початок, плавний спад.</summary>
        float[] Tone(float seconds, float from, float to, float tone, float noise, float noiseTone = 0.5f, float fade = 2f, float overtone = 0.3f)
        {
            var data = new float[(int)(seconds * Rate)];
            float phase = 0f, low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length;
                phase = (phase + from * Mathf.Pow(to / from, t) / Rate) % 1f;
                low += (Noise() - low) * noiseTone;
                float envelope = Mathf.Min(1f, i / 90f) * Mathf.Pow(1f - t, fade);
                float p = phase * 2f * Mathf.PI;
                data[i] = envelope * (tone * (Mathf.Sin(p) + overtone * Mathf.Sin(2f * p)) + noise * low);
            }
            return data;
        }

        static float[] Mix(params (float[] data, float at)[] parts)
        {
            int length = 0;
            foreach (var (data, at) in parts) length = Mathf.Max(length, (int)(at * Rate) + data.Length);
            var result = new float[length];
            foreach (var (data, at) in parts)
                for (int i = 0; i < data.Length; i++) result[(int)(at * Rate) + i] += data[i];
            return result;
        }

        float[] BellTone(float hz, float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float[] ratios = { 0.5f, 1f, 1.19f, 1.56f, 2f, 2.51f, 3.01f, 4.1f }, gains = { 0.5f, 1f, 0.6f, 0.4f, 0.5f, 0.25f, 0.2f, 0.12f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                for (int k = 0; k < ratios.Length; k++) data[i] += gains[k] * Mathf.Sin(t * hz * ratios[k] * 2f * Mathf.PI) * Mathf.Exp(-t * (1.4f + k * 0.9f));
                data[i] *= Mathf.Min(1f, i / 60f) * Mathf.Clamp01((seconds - t) * 6f);
            }
            return data;
        }

        float[] Notes(float step, float seconds, params string[] notes)
        {
            var parts = new (float[], float)[notes.Length * 2];
            for (int i = 0; i < notes.Length; i++)
            {
                parts[i * 2] = (Pluck(Midi(notes[i]), seconds, 0.7f), i * step);
                parts[i * 2 + 1] = (Tone(seconds * 0.7f, Hz(Midi(notes[i])), Hz(Midi(notes[i])), 0.35f, 0f), i * step);
            }
            return Mix(parts);
        }

        public AudioClip[] Sounds()
        {
            var bank = new Dictionary<Sound, float[]>
            {
                [Sound.Click] = Tone(0.06f, 900f, 600f, 0.5f, 0.3f),
                [Sound.Bolt] = Tone(0.16f, 1250f, 520f, 0.5f, 0.12f),
                [Sound.Slash] = Tone(0.2f, 500f, 160f, 0.06f, 1.2f, 0.45f, 1.6f),
                [Sound.Thunder] = Mix((Tone(0.12f, 2400f, 300f, 0.15f, 1.4f, 0.9f), 0f), (Tone(0.8f, 90f, 38f, 0.7f, 1.6f, 0.07f), 0.03f)),
                [Sound.Splash] = Mix((Tone(0.3f, 700f, 240f, 0.12f, 0.9f, 0.3f), 0f), (Tone(0.12f, 480f, 900f, 0.35f, 0f), 0.05f), (Tone(0.1f, 620f, 1150f, 0.25f, 0f), 0.13f)),
                [Sound.Bell] = BellTone(330f, 1.8f),
                [Sound.Axe] = Mix((Tone(0.11f, 380f, 220f, 0.1f, 0.9f, 0.35f, 1.4f), 0f), (Tone(0.11f, 420f, 240f, 0.1f, 0.7f, 0.35f, 1.4f), 0.12f)),
                [Sound.Hit] = Tone(0.08f, 260f, 120f, 0.6f, 0.9f, 0.5f),
                [Sound.Kill] = Tone(0.24f, 420f, 70f, 0.5f, 0.8f, 0.3f),
                [Sound.Spark] = Tone(0.13f, 1320f, 1760f, 0.5f, 0f, 0.5f, 2f, 0.15f),
                [Sound.Coin] = Mix((Tone(0.08f, 1568f, 1568f, 0.4f, 0f), 0f), (Tone(0.26f, 2093f, 2093f, 0.45f, 0f), 0.06f)),
                [Sound.Heal] = Notes(0.08f, 0.6f, "A4", "C5", "E5"),
                [Sound.LevelUp] = Notes(0.085f, 0.9f, "D5", "F5", "A5", "D6"),
                [Sound.Hurt] = Mix((Tone(0.28f, 230f, 60f, 0.9f, 1.1f, 0.25f), 0f), (Tone(0.1f, 900f, 200f, 0.2f, 0.5f, 0.7f), 0f)),
                [Sound.Dash] = Tone(0.24f, 260f, 720f, 0.05f, 1.1f, 0.25f, 1.3f),
                [Sound.Beacon] = Mix((Tone(0.6f, 140f, 320f, 0.15f, 0.9f, 0.12f), 0f), (Notes(0.1f, 1.2f, "D4", "A4", "D5", "F5"), 0.1f)),
                [Sound.Roar] = Roar(1.5f),
                [Sound.Telegraph] = Mix((Tone(0.9f, 110f, 330f, 0.5f, 0.12f, 0.2f, 0.7f, 0.8f), 0f), (Tone(0.9f, 116f, 349f, 0.4f, 0f, 0.2f, 0.7f, 0.8f), 0f)),
                [Sound.Beam] = Mix((Tone(0.7f, 900f, 110f, 0.5f, 1.2f, 0.6f, 1.2f, 0.9f), 0f), (Tone(0.8f, 70f, 35f, 0.9f, 0.5f, 0.1f), 0f)),
                [Sound.Win] = Notes(0.14f, 2f, "C5", "E5", "G5", "C6", "E6"),
                [Sound.Lose] = Notes(0.24f, 1.6f, "A4", "G#4", "F4", "E4", "D4"),
                [Sound.Chest] = Mix((Tone(0.18f, 180f, 120f, 0.5f, 0.6f, 0.2f), 0f), (Notes(0.07f, 1f, "A4", "D5", "F5", "A5", "D6"), 0.12f)),
                [Sound.Evolve] = Mix((BellTone(294f, 2f), 0f), (Notes(0.09f, 1.6f, "D5", "A5", "D6", "F6", "A6"), 0.1f), (Tone(0.9f, 160f, 900f, 0.1f, 0.5f, 0.2f, 0.8f), 0f)),
                [Sound.Boom] = Tone(0.6f, 130f, 34f, 1f, 1.5f, 0.12f),
                [Sound.Debuff] = Mix((Tone(0.34f, 520f, 210f, 0.4f, 0.25f, 0.3f, 1.6f, 0.7f), 0f), (Tone(0.3f, 551f, 196f, 0.3f, 0f, 0.3f, 1.6f, 0.7f), 0.03f)),
                [Sound.Freeze] = Mix((Tone(0.12f, 3200f, 1400f, 0.2f, 1.1f, 0.95f), 0f), (Chime(96, 0.9f), 0.02f), (Chime(101, 0.8f), 0.07f), (Chime(90, 0.9f), 0.13f), (Tone(0.2f, 900f, 300f, 0.1f, 0.8f, 0.8f), 0.05f)),
                [Sound.Portal] = Mix((Wind(1.7f), 0f), (Tone(1.4f, 90f, 420f, 0.35f, 0.1f, 0.1f, 1.1f, 0.6f), 0f), (Notes(0.11f, 1.5f, "D4", "A4", "E5", "A5"), 0.25f)),
                [Sound.Door] = Mix((Tone(0.35f, 150f, 240f, 0.25f, 0.5f, 0.12f, 1f, 0.9f), 0f), (Tone(0.16f, 110f, 60f, 0.9f, 0.9f, 0.2f), 0.34f)),
                [Sound.Talk] = Mix((Tone(0.09f, 190f, 230f, 0.6f, 0.05f, 0.3f, 0.8f, 0.8f), 0f), (Tone(0.09f, 220f, 180f, 0.6f, 0.05f, 0.3f, 0.8f, 0.8f), 0.11f), (Tone(0.12f, 200f, 160f, 0.6f, 0.05f, 0.3f, 0.8f, 0.8f), 0.22f))
            };
            var clips = new AudioClip[Enum.GetValues(typeof(Sound)).Length];
            foreach (var pair in bank) clips[(int)pair.Key] = Save("Sfx " + pair.Key, pair.Value, 0.8f);
            return clips;
        }

        float[] Roar(float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float phase = 0f, low = 0f, a = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / data.Length;
                float hz = Mathf.Lerp(70f, 118f, Mathf.Sin(t * Mathf.PI)) * (1f + 0.09f * Mathf.Sin(i * 0.0045f));
                phase = (phase + hz / Rate) % 1f;
                low += (Noise() - low) * 0.15f;
                float raw = (phase * 2f - 1f) * (0.7f + 0.3f * Mathf.Sin(i * 0.02f)) + low * 1.6f;
                a += (raw - a) * Mathf.Lerp(0.05f, 0.2f, Mathf.Sin(t * Mathf.PI));
                data[i] = a * Mathf.Clamp01(t * 12f) * Mathf.Pow(1f - t, 1.2f);
            }
            return data;
        }

        // ---------- Файли ----------

        AudioClip Save(string name, float[] mono, float peak) => Write(name, mono, null, peak, false);
        AudioClip Save(string name, Track track, float peak) => Write(name, track.left, track.right, peak, true);

        AudioClip Write(string name, float[] left, float[] right, float peak, bool music)
        {
            float max = 1e-5f;
            foreach (float v in left) max = Mathf.Max(max, Mathf.Abs(v));
            if (right != null) foreach (float v in right) max = Mathf.Max(max, Mathf.Abs(v));
            float gain = peak / max;
            int channels = right == null ? 1 : 2, bytes = left.Length * channels * 2;
            string path = $"{folder}/{name}.wav";
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + bytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(Rate);
                writer.Write(Rate * channels * 2);
                writer.Write((short)(channels * 2));
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(bytes);
                for (int i = 0; i < left.Length; i++)
                {
                    writer.Write((short)(Mathf.Clamp(left[i] * gain, -1f, 1f) * 32000f));
                    if (right != null) writer.Write((short)(Mathf.Clamp(right[i] * gain, -1f, 1f) * 32000f));
                }
            }
            AssetDatabase.ImportAsset(path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            if (music)
            {
                // Браузер інакше робить паузу на стику кола й не тримає барабани в такт.
                // Розпакована тема важить близько 15 МБ, тож у пам'яті лежать лише ті, що грають (див. AudioHub).
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.preloadAudioData = false;
                importer.SetOverrideSampleSettings("WebGL", settings);
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
