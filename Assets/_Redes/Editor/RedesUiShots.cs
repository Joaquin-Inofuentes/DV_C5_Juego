using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Redes.Core;
using Redes.Views;

namespace Redes.EditorTools
{
    /// <summary>Renders every UI screen at several resolutions to PNG files, so layouts can be audited without playing.</summary>
    public static class RedesUiShots
    {
        private static readonly string[] DefaultSizes = { "1920x1080", "1280x720", "1024x768", "2560x1080", "720x1280" };

        public static void Capture()
        {
            string dir = ReadArg("-shotsdir") ?? "UiShots";
            Directory.CreateDirectory(dir);
            string[] sizes = (ReadArg("-sizes") ?? string.Join(",", DefaultSizes)).Split(',');

            EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity", OpenSceneMode.Single);

            var cameraObject = new GameObject("ShotCamera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.36f, 0.4f, 0.36f);
            camera.orthographic = true;
            var world = GameObject.Find("_Environment");
            if (world != null) world.SetActive(false);

            foreach (string size in sizes)
            {
                string[] parts = size.Split('x');
                int width = int.Parse(parts[0]);
                int height = int.Parse(parts[1]);
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = rt;

                foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    canvas.GetComponent<ResponsiveCanvasScaler>()?.Refresh(width, height);
                }

                foreach (var state in States())
                {
                    ResetVisibility();
                    state.Value();
                    Canvas.ForceUpdateCanvases();
                    Canvas.ForceUpdateCanvases();
                    Save(camera, rt, Path.Combine(dir, $"{size}_{state.Key}.png"));
                }
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
            }
            Debug.Log($"[REDES][TEST] UI shots written to {dir}");
        }

        private static System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, Action>> States()
        {
            var main = UnityEngine.Object.FindFirstObjectByType<MainMenuView>(FindObjectsInactive.Include);
            var lobby = UnityEngine.Object.FindFirstObjectByType<LobbyView>(FindObjectsInactive.Include);
            var hud = UnityEngine.Object.FindFirstObjectByType<GameHudView>(FindObjectsInactive.Include);
            var timer = UnityEngine.Object.FindFirstObjectByType<MatchTimerView>(FindObjectsInactive.Include);
            var result = UnityEngine.Object.FindFirstObjectByType<ResultView>(FindObjectsInactive.Include);
            var loading = UnityEngine.Object.FindFirstObjectByType<LoadingScreenView>(FindObjectsInactive.Include);

            var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, Action>>();
            void Add(string name, Action action) => list.Add(new System.Collections.Generic.KeyValuePair<string, Action>(name, action));

            Add("1_menu", () => main.gameObject.SetActive(true));
            Add("2_lobby", () =>
            {
                lobby.gameObject.SetActive(true);
                lobby.ShowStatus("Rooms available. Create one or join.");
                lobby.ShowPlayerCount(0);
                lobby.SetUsername("Bravo");
                AddFakeRoom(lobby, "Join: Alpha's Room (1/2)");
            });
            Add("3_waiting", () =>
            {
                lobby.gameObject.SetActive(true);
                lobby.ShowStatus("Waiting for another player...");
                lobby.ShowPlayerCount(1);
                lobby.SetUsername("Alpha");
            });
            Add("4_hud", () =>
            {
                hud.SetVisible(true);
                timer.Render(MatchPhase.Playing, 0.3f, 42f);
            });
            Add("5_countdown", () =>
            {
                hud.SetVisible(true);
                timer.Render(MatchPhase.Countdown, 0.4f, 2f);
            });
            Add("6_win", () => result.ShowResult(MatchResult.Win, "Alpha"));
            Add("7_lose", () => result.ShowResult(MatchResult.Lose, "Alpha"));
            Add("8_draw_left", () =>
            {
                result.ShowResult(MatchResult.Draw, "Alpha");
                result.MarkOpponentLeft();
            });
            Add("9_loading", () => loading.ShowLoading("PREPARING REMATCH..."));
            return list;
        }

        private static void AddFakeRoom(LobbyView lobby, string label)
        {
            var container = (Transform)typeof(LobbyView).GetField("_roomListContainer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(lobby);
            var host = (Button)typeof(LobbyView).GetField("_hostButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(lobby);
            foreach (Transform old in container) UnityEngine.Object.DestroyImmediate(old.gameObject, false);
            var room = UnityEngine.Object.Instantiate(host.gameObject, container, false);
            room.name = "RoomButton";
            room.GetComponent<RectTransform>().sizeDelta = new Vector2(480f, 64f);
            room.GetComponentInChildren<Text>().text = label;
        }

        private static void ResetVisibility()
        {
            foreach (string hidden in new[] { "CustomCursorView", "EntityDisplayPanel", "DeathScreenPanel" })
            {
                var go = GameObject.Find(hidden);
                if (go != null) go.SetActive(false);
            }
            foreach (var view in new MonoBehaviour[]
            {
                UnityEngine.Object.FindFirstObjectByType<MainMenuView>(FindObjectsInactive.Include),
                UnityEngine.Object.FindFirstObjectByType<LobbyView>(FindObjectsInactive.Include),
                UnityEngine.Object.FindFirstObjectByType<LoadingScreenView>(FindObjectsInactive.Include)
            }) view.gameObject.SetActive(false);

            UnityEngine.Object.FindFirstObjectByType<GameHudView>(FindObjectsInactive.Include).SetVisible(false);
            var result = UnityEngine.Object.FindFirstObjectByType<ResultView>(FindObjectsInactive.Include);
            result.HideResult();
            var loading = UnityEngine.Object.FindFirstObjectByType<LoadingScreenView>(FindObjectsInactive.Include);
            loading.HideLoading();
        }

        private static void Save(Camera camera, RenderTexture rt, string path)
        {
            camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(texture);
        }

        private static string ReadArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
