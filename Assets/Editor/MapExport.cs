using System.Collections.Generic;
using System.IO;
using System.Linq;
using Survivors.Protocol;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Survivors.EditorTools
{
    /// <summary>
    /// Записує намальовані стіни й місця сундуків у текстовий файл, який читають і клієнт, і сервер.
    /// Сервер Unity-сцен не розуміє, а зіткнення рахує саме він, тож файл у них має бути однаковий.
    /// </summary>
    public sealed class MapExport : IPreprocessBuildWithReport
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string MapPath = "Assets/Resources/Maps/dungeon.txt";
        private const string ServerFolderKey = "Survivors.ServerFolder";
        private const int HalfSize = 50;

        public int callbackOrder => 0;

        [MenuItem("Survivors/Export map")]
        public static void Export()
        {
            string[] rows = ReadScene();
            List<(string Problem, int X, int Y)> problems = GameMap.Parse(rows).FindProblems();
            if (problems.Count > 0)
            {
                foreach ((string problem, int x, int y) in problems.Take(20))
                    Debug.LogError($"Клітинка ({x}, {y}): {problem}");
                EditorUtility.DisplayDialog("Карту не записано",
                    $"Проблем: {problems.Count}. Перша — клітинка ({problems[0].X}, {problems[0].Y}): {problems[0].Problem}.\nУсі — у вікні Console.", "Гаразд");
                return;
            }
            Write(MapPath, rows);
            AssetDatabase.ImportAsset(MapPath);

            string server = EditorPrefs.GetString(ServerFolderKey);
            if (!Directory.Exists(MapsIn(server)))
            {
                server = EditorUtility.OpenFolderPanel("Папка проєкту сервера", "", "");
                if (!Directory.Exists(MapsIn(server)))
                {
                    EditorUtility.DisplayDialog("Карту записано лише в клієнт",
                        "Скопіюйте " + MapPath + " у src/main/resources/maps сервера, інакше сервер не пустить у матч.", "Гаразд");
                    return;
                }
                EditorPrefs.SetString(ServerFolderKey, server);
            }
            Write(Path.Combine(MapsIn(server), Path.GetFileName(MapPath)), rows);
            Debug.Log("Карту записано в клієнт і сервер. Перезапустіть ігровий сервер, щоб він її прочитав.");
        }

        private static string MapsIn(string server) => Path.Combine(server, "src/main/resources/maps");

        private static void Write(string path, string[] rows) => File.WriteAllText(path, string.Join("\n", rows) + "\n");

        /// <summary>Рядки карти зі сцени: те, що намальовано на Obstacles і Chests у межах арени.</summary>
        private static string[] ReadScene()
        {
            if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
            Tilemap[] maps = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include);
            Tilemap obstacles = maps.Single(m => m.name == "Obstacles"), chests = maps.Single(m => m.name == "Chests");
            var rows = new string[2 * HalfSize];
            for (int line = 0; line < rows.Length; line++)
            {
                int y = HalfSize - 1 - line;
                rows[line] = string.Concat(Enumerable.Range(-HalfSize, 2 * HalfSize).Select(x =>
                    obstacles.HasTile(new Vector3Int(x, y, 0)) ? '#' : chests.HasTile(new Vector3Int(x, y, 0)) ? 'C' : '.'));
            }
            return rows;
        }

        /// <summary>Забутий експорт дав би гру, де видно одні стіни, а діють інші. Таку збірку зупиняємо.</summary>
        public void OnPreprocessBuild(BuildReport report)
        {
            if (!ReadScene().SequenceEqual(File.ReadAllText(MapPath).Replace("\r", "").TrimEnd('\n').Split('\n')))
                throw new BuildFailedException("Стіни в сцені змінено, а карту не записано: меню Survivors → Export map");
        }
    }
}
