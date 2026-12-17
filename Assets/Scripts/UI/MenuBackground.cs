using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace Survivors
{
    /// <summary>
    /// Фон меню — нарізка з реальних матчів (StreamingAssets/menu-background.mp4), по колу і без звуку.
    /// Відео лежить у StreamingAssets, а не в Assets: так Unity не перекодовує його при кожній збірці.
    /// Нема файлу — меню просто лишається на темному фоні арени.
    /// </summary>
    public sealed class MenuBackground
    {
        public const string FileName = "menu-background.mp4";

        private readonly VideoPlayer player;

        public MenuBackground(GameObject host)
        {
            string path = Path.Combine(Application.streamingAssetsPath, FileName);
            if (Application.isBatchMode || !File.Exists(path)) return;
            player = host.AddComponent<VideoPlayer>();
            player.source = VideoSource.Url;
            player.url = path;
            player.isLooping = true;
            player.playOnAwake = false;
            player.skipOnDrop = true;
            player.renderMode = VideoRenderMode.APIOnly;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.prepareCompleted += p => p.Play();
            player.Prepare();
        }

        /// <summary>У матчі відео на паузі: декодувати його там нема для кого.</summary>
        public void Update(bool visible)
        {
            if (player == null || !player.isPrepared) return;
            if (visible && !player.isPlaying) player.Play();
            else if (!visible && player.isPlaying) player.Pause();
        }

        /// <summary>Малює кадр на весь екран (з обрізанням країв). false — відео ще нема.</summary>
        public bool Draw()
        {
            Texture frame = player != null && player.isPrepared ? player.texture : null;
            if (frame == null) return false;
            GUI.DrawTexture(new Rect(0, 0, Ui.Width, Ui.Height), frame, ScaleMode.ScaleAndCrop);
            return true;
        }
    }
}
