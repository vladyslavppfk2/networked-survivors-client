using System.Collections.Generic;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Звуки й музика (Resources/Sounds, автори — у CREDITS.txt там само). Звук обирається за
    /// назвою: «swing» грає випадковий із swing_1…swing_3, щоб часті удари не звучали однаково.
    /// Гучність — із налаштувань (GameSettings): загальна, окремо музика й окремо ефекти.
    /// </summary>
    public static class Sound
    {
        private const int Voices = 16;
        /// <summary>Один і той самий звук не частіше: інакше сотня влучань за тік злилась би в гуркіт.</summary>
        private const float MinGap = 0.06f;
        private const string MutedKey = "sound_muted";

        private static readonly Dictionary<string, AudioClip[]> Clips = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>();
        private static AudioSource[] voices;
        private static AudioSource music;
        private static string musicName;
        private static float musicVolume;
        private static int next;

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                ApplyVolumes();
            }
        }

        /// <summary>Повзунки в налаштуваннях діють одразу, і на музику, що вже грає.</summary>
        public static void ApplyVolumes()
        {
            AudioListener.volume = Muted ? 0 : GameSettings.Master;
            if (music != null) music.volume = musicVolume * GameSettings.Music;
        }

        public static void Play(string name, float volume = 1f, float pitchSpread = 0.08f)
        {
            if (Application.isBatchMode) return;
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue(name, out float last) && now - last < MinGap) return;
            AudioClip[] clips = Load(name);
            if (clips.Length == 0) return;
            LastPlayed[name] = now;

            Setup();
            AudioSource voice = voices[next];
            next = (next + 1) % Voices;
            voice.pitch = 1 + Random.Range(-pitchSpread, pitchSpread);
            voice.PlayOneShot(clips[Random.Range(0, clips.Length)], volume * GameSettings.Effects);
        }

        /// <summary>Фонова музика; та сама вже грає — не перезапускається.</summary>
        public static void Music(string name, float volume = 0.5f)
        {
            if (Application.isBatchMode || name == musicName) return;
            Setup();
            musicName = name;
            AudioClip[] clips = Load(name);
            music.Stop();
            if (clips.Length == 0) return;
            music.clip = clips[0];
            musicVolume = volume;
            music.volume = volume * GameSettings.Music;
            music.Play();
        }

        private static AudioClip[] Load(string name)
        {
            if (Clips.TryGetValue(name, out AudioClip[] clips)) return clips;
            var found = new List<AudioClip>();
            AudioClip single = Resources.Load<AudioClip>("Sounds/" + name);
            if (single != null) found.Add(single);
            for (int i = 1; ; i++)
            {
                AudioClip variant = Resources.Load<AudioClip>($"Sounds/{name}_{i}");
                if (variant == null) break;
                found.Add(variant);
            }
            if (found.Count == 0) Debug.LogError("No sound " + name);
            return Clips[name] = found.ToArray();
        }

        private static void Setup()
        {
            if (voices != null) return;
            var holder = new GameObject("Sound");
            Object.DontDestroyOnLoad(holder);
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) voices[i] = holder.AddComponent<AudioSource>();
            music = holder.AddComponent<AudioSource>();
            music.loop = true;
            ApplyVolumes();
        }
    }
}
