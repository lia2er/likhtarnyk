using System;
using UnityEngine;

namespace Likhtarnyk
{
    public enum Track { Menu, Tavern, Night, Boss, Dawn }

    /// <summary>Музика шарами та звуки з обмеженням частоти, щоб натовп не перетворювався на шум.</summary>
    public sealed class AudioHub : MonoBehaviour
    {
        const int Voices = 14;
        const int Worlds = 4; // перші чотири доріжки — теми світів, за ними барабани
        const int Drums = Worlds;

        public Art art;
        public float musicVolume = 0.7f;
        public float soundVolume = 0.8f;

        readonly AudioSource[] voices = new AudioSource[Voices];
        AudioSource[] music;
        float[] targets;
        float[] lastPlayed;
        int nextVoice;

        /// <summary>0..1: наскільки гучні барабани під час ночі.</summary>
        public float Intensity { get; set; }

        public void Init(Art library)
        {
            art = library;
            lastPlayed = new float[Enum.GetValues(typeof(Sound)).Length];
            for (int i = 0; i < Voices; i++) voices[i] = NewSource("Voice " + i, false);
            var clips = new[]
            {
                art.musicWorlds[0], art.musicWorlds[1], art.musicWorlds[2], art.musicWorlds[3], art.musicDrums,
                art.musicMenu, art.musicTavern, art.musicBoss, art.musicDawn
            };
            music = new AudioSource[clips.Length];
            targets = new float[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                music[i] = NewSource("Music " + i, true);
                music[i].clip = clips[i];
                music[i].volume = 0f;
            }
        }

        public void PlayMusic(Track track, BiomeId biome = BiomeId.Forest)
        {
            Array.Clear(targets, 0, targets.Length);
            switch (track)
            {
                case Track.Night:
                    targets[(int)biome] = targets[Drums] = 1f;
                    break;
                case Track.Menu: targets[Drums + 1] = 1f; break;
                case Track.Tavern: targets[Drums + 2] = 1f; break;
                case Track.Boss: targets[Drums + 3] = 1f; break;
                default: targets[Drums + 4] = 1f; break;
            }
        }

        public void Play(Sound sound, float volume = 1f, float pitch = 1f, float minInterval = 0.05f)
        {
            float now = Time.unscaledTime;
            if (now - lastPlayed[(int)sound] < minInterval && lastPlayed[(int)sound] > 0f) return;
            lastPlayed[(int)sound] = now;
            var clip = art.sounds[(int)sound];
            if (!clip || soundVolume <= 0f) return;
            var voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            voice.pitch = pitch * UnityEngine.Random.Range(0.95f, 1.05f);
            voice.volume = volume * soundVolume;
            voice.clip = clip;
            voice.Play();
        }

        void Update()
        {
            for (int i = 0; i < music.Length; i++)
            {
                var source = music[i];
                float target = targets[i] * musicVolume * (i == Drums ? Intensity : 1f);
                source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * 0.45f);
                if (targets[i] > 0f && !source.isPlaying) Begin(i);
                else if (targets[i] <= 0f && source.volume <= 0f && source.isPlaying)
                {
                    source.Stop();
#if UNITY_WEBGL && !UNITY_EDITOR
                    source.clip.UnloadAudioData();
#endif
                }
            }
        }

        void Begin(int index)
        {
            var source = music[index];
            if (source.clip.loadState != AudioDataLoadState.Loaded)
            {
                if (source.clip.loadState == AudioDataLoadState.Unloaded) source.clip.LoadAudioData();
                return; // спробуємо наступного кадру
            }
            source.Play();
            // Барабани мають іти в такт із темою світу. Усі теми однієї довжини,
            // тож нову підхоплюємо з того місця, де вже грає пара.
            for (int other = 0; other <= Drums; other++)
                if (index <= Drums && other != index && (other == Drums || index == Drums) && music[other].isPlaying && targets[other] > 0f)
                    source.timeSamples = Mathf.Min(music[other].timeSamples, source.clip.samples - 1);
        }

        AudioSource NewSource(string name, bool loop)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
