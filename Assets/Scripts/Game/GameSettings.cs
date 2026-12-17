using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Налаштування гравця. Усе лежить у PlayerPrefs, тож переживає перезапуск. Розмір і режим вікна
    /// Unity запам'ятовує сама, тут їх лише міняємо.
    /// </summary>
    public static class GameSettings
    {
        /// <summary>Обмеження кадрів на вибір; 0 — без обмеження.</summary>
        public static readonly int[] FrameLimits = { 60, 120, 144, 240, 0 };

        // Музика за замовчуванням тиха: вона грає весь час і не має заглушати бій.
        public static float Master { get => PlayerPrefs.GetFloat("sound_master", 1f); set => SetVolume("sound_master", value); }
        public static float Music { get => PlayerPrefs.GetFloat("sound_music", 0.3f); set => SetVolume("sound_music", value); }
        public static float Effects { get => PlayerPrefs.GetFloat("sound_effects", 0.8f); set => SetVolume("sound_effects", value); }

        /// <summary>Мережева статистика в кутку під час матчу (те саме, що F3).</summary>
        public static bool NetworkStats
        {
            get => PlayerPrefs.GetInt("network_stats", 0) == 1;
            set => PlayerPrefs.SetInt("network_stats", value ? 1 : 0);
        }

        public static bool VSync
        {
            get => PlayerPrefs.GetInt("vsync", 0) == 1;
            set
            {
                PlayerPrefs.SetInt("vsync", value ? 1 : 0);
                ApplyFrameRate();
            }
        }

        public static int FrameLimit
        {
            get => PlayerPrefs.GetInt("frame_limit", 120);
            set
            {
                PlayerPrefs.SetInt("frame_limit", value);
                ApplyFrameRate();
            }
        }

        public static void ApplyFrameRate()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync || FrameLimit == 0 ? -1 : FrameLimit;
        }

        private static void SetVolume(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            Sound.ApplyVolumes();
        }

        /// <summary>Роздільні здатності монітора без повторів (частоти оновлення не розрізняємо).</summary>
        public static List<Vector2Int> Resolutions()
        {
            var sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height))
                .Where(s => s.x >= 960 && s.y >= 540).Distinct().OrderBy(s => s.x).ThenBy(s => s.y).ToList();
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!sizes.Contains(current)) sizes.Add(current); // вікно, розтягнуте мишею
            return sizes.OrderBy(s => s.x).ThenBy(s => s.y).ToList();
        }

        public static void SetResolution(Vector2Int size) => Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);

        public static void SetMode(FullScreenMode mode)
        {
            Resolution native = Screen.currentResolution;
            if (mode == FullScreenMode.Windowed)
            {
                // З повного екрана — у вікно на дві третини монітора, а не на весь (тоді його не видно).
                bool wasFull = Screen.fullScreenMode != FullScreenMode.Windowed;
                Screen.SetResolution(wasFull ? native.width * 2 / 3 : Screen.width, wasFull ? native.height * 2 / 3 : Screen.height, mode);
                return;
            }
            if (mode == FullScreenMode.ExclusiveFullScreen)
            {
                Screen.SetResolution(Screen.width, Screen.height, mode);
                return;
            }
            // Без рамки — на весь монітор, у його рідній роздільній здатності.
            Screen.SetResolution(native.width, native.height, mode);
        }
    }
}
