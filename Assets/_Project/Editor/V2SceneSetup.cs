using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TerritoryIO.V2.EditorTools
{
    /// <summary>
    /// Menu Territory.io > Version 2: makes version 2's three scenes (Boot, Lobby, Round), adds them to the
    /// build, opens version 2, and chooses which version starts when the game is built for a phone.
    /// Runs "Set up scenes" by itself the first time the project opens with version 2 in it.
    /// </summary>
    [InitializeOnLoad]
    public static class V2SceneSetup
    {
        private const string Folder = "Assets/_Project/Scenes";
        private static string PathOf(string scene) => $"{Folder}/{scene}.unity";

        static V2SceneSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(PathOf(Scenes.Boot)) || !File.Exists(PathOf(Scenes.Lobby)) || !File.Exists(PathOf(Scenes.Round)))
                    SetUp(false);
                else
                    RepairAll();
            };
        }

        [MenuItem("Territory.io/Version 2/Set up scenes", false, 1)]
        public static void SetUpMenu() => SetUp(true);

        public static void SetUp(bool tell)
        {
            Directory.CreateDirectory(Folder);
            Make(Scenes.Boot, typeof(BootScene));
            Make(Scenes.Lobby, typeof(LobbyScene));
            Make(Scenes.Round, typeof(RoundScene));
            RepairAll();
            AddToBuild(false);
            AssetDatabase.SaveAssets();
            Debug.Log("Territory.io V2: scenes ready in " + Folder + " and added to the build.");
            if (tell) EditorUtility.DisplayDialog("Territory.io version 2", "The 3 scenes are ready (Assets/_Project/Scenes) and in the build.\n\nTo play: Territory.io > Version 2 > Open version 2, then press Play.", "OK");
        }

        private static void Make(string name, System.Type component)
        {
            string path = PathOf(name);
            if (File.Exists(path)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cam.tag = "MainCamera";
            var c = cam.GetComponent<Camera>();
            c.orthographic = true;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.36f, 0.78f, 0.96f);
            cam.transform.position = new Vector3(0, 0, -10);
            SceneManager.MoveGameObjectToScene(cam, scene);
            var go = new GameObject(name, component);
            SceneManager.MoveGameObjectToScene(go, scene);
            EditorSceneManager.SaveScene(scene, path);
            EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>Fixes scenes that were saved without their script, and puts missing ones back in the build.</summary>
        private static void RepairAll()
        {
            Repair(Scenes.Boot, typeof(BootScene));
            Repair(Scenes.Lobby, typeof(LobbyScene));
            Repair(Scenes.Round, typeof(RoundScene));
            AddToBuild(null);
        }

        /// <summary>
        /// Puts a scene's script back when it is missing (the first V2_Boot was saved without BootScene, so Play
        /// showed only the camera's blue). Does nothing when the scene is fine.
        /// </summary>
        private static void Repair(string name, System.Type component)
        {
            string path = PathOf(name);
            if (!File.Exists(path)) return;
            // a healthy scene file names its script's id
            string guid = AssetDatabase.AssetPathToGUID(ScriptPath(component));
            if (string.IsNullOrEmpty(guid) || File.ReadAllText(path).Contains(guid)) return;

            var scene = SceneManager.GetSceneByPath(path);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen)
            {
                // Unity can't open a second scene next to a new, never saved one; "Open version 2" repairs it later
                if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path)) return;
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }

            GameObject holder = null;
            foreach (var go in scene.GetRootGameObjects()) if (go.name == name) holder = go;
            if (holder == null)
            {
                holder = new GameObject(name);
                SceneManager.MoveGameObjectToScene(holder, scene);
            }
            var old = holder.GetComponent(component);
            if (old != null) Object.DestroyImmediate(old);
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(holder);
            holder.AddComponent(component);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Territory.io V2: repaired scene {name} (its script was missing).");
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        private static string ScriptPath(System.Type component)
        {
            foreach (var guid in AssetDatabase.FindAssets(component.Name + " t:MonoScript"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == component.Name) return p;
            }
            return "";
        }

        /// <summary>Adds the version 2 scenes to File > Build Profiles. versionTwoFirst = version 2 starts on the phone.</summary>
        private static void AddToBuild(bool? versionTwoFirst)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            string[] v2 = { PathOf(Scenes.Boot), PathOf(Scenes.Lobby), PathOf(Scenes.Round) };
            foreach (var p in v2)
                if (!list.Exists(s => s.path == p)) list.Add(new EditorBuildSettingsScene(p, true));
            if (versionTwoFirst.HasValue)
            {
                var boot = list.Find(s => s.path == v2[0]);
                var v1 = list.Find(s => s.path.EndsWith("/" + Scenes.Version1 + ".unity"));
                var first = versionTwoFirst.Value ? boot : v1;
                if (first != null) { list.Remove(first); list.Insert(0, first); }
            }
            if (versionTwoFirst.HasValue || list.Count != EditorBuildSettings.scenes.Length) EditorBuildSettings.scenes = list.ToArray();
        }

        [MenuItem("Territory.io/Version 2/Open version 2 (then press Play)", false, 2)]
        public static void OpenV2()
        {
            if (!File.Exists(PathOf(Scenes.Boot))) SetUp(false);
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(PathOf(Scenes.Boot));
            RepairAll();
        }

        [MenuItem("Territory.io/Version 2/Open version 1", false, 3)]
        public static void OpenV1()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene("Assets/Scenes/" + Scenes.Version1 + ".unity");
        }

        [MenuItem("Territory.io/Version 2/Phone build starts with version 2", false, 20)]
        public static void V2First() { SetUp(false); AddToBuild(true); Debug.Log("Territory.io: the phone build now starts with version 2."); }

        [MenuItem("Territory.io/Version 2/Phone build starts with version 1", false, 21)]
        public static void V1First() { AddToBuild(false); Debug.Log("Territory.io: the phone build starts with version 1."); }

        [MenuItem("Territory.io/Version 2/Create config asset (to tune in the Inspector)", false, 40)]
        public static void CreateConfig()
        {
            const string path = "Assets/_Project/Resources/V2Config.asset";
            var existing = AssetDatabase.LoadAssetAtPath<V2Config>(path);
            if (existing == null)
            {
                var cfg = ScriptableObject.CreateInstance<V2Config>();
                cfg.EnsureDefaults();
                AssetDatabase.CreateAsset(cfg, path);
                AssetDatabase.SaveAssets();
                existing = cfg;
            }
            Selection.activeObject = existing;
            EditorGUIUtility.PingObject(existing);
        }
    }
}
