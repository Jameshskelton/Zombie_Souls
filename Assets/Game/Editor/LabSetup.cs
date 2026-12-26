using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LastBlock.Editor
{
    public static partial class LabSetup
    {
        const string Root = "Assets/Game/Generated";
        const string ScenePath = "Assets/Game/Scenes/CombatLab.unity";
        const string PlayerPath = Root + "/Survivor.prefab";

        [MenuItem("Tools/Zombie Soulslike/Setup Prototype")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode first.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory("Assets/Game/Scenes");
            AssetDatabase.Refresh();
            Configure();
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var lotRoot = BuildLot();
                BuildDummyMarkers(lotRoot);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
                if (!prefab)
                {
                    var model = BuildSurvivor();
                    prefab = PrefabUtility.SaveAsPrefabAsset(model, PlayerPath);
                    UnityEngine.Object.DestroyImmediate(model);
                }
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                actor.transform.position = new Vector3(0,.04f,-8);
                var player = actor.GetComponent<Survivor>();
                var eye = new GameObject("Follow camera", typeof(Camera),typeof(AudioListener),typeof(OrbitRig));
                eye.tag = "MainCamera";
                var camera = eye.GetComponent<Camera>();
                camera.nearClipPlane = .05f;
                camera.farClipPlane = 120;
                camera.fieldOfView = 62;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.51f,.62f,.68f);
                player.cameraRig = eye.GetComponent<OrbitRig>();
                player.cameraRig.target = actor.transform;
                player.cameraRig.Snap();
                PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
                var hud = new GameObject("Status").AddComponent<LabHud>();
                hud.player = player;
                hud.vitals = actor.GetComponent<Vitals>();
                EnsurePlayerHurtboxes(player);
                player.dummy = hud.dummy = BuildDummy().GetComponent<TrainingDummy>();
                player.zombie = hud.zombie = BuildZombie().GetComponent<Zombie>();
                PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("Could not save CombatLab");
            }
            else
            {
                if (SceneManager.GetActiveScene().path != ScenePath)
                    EditorSceneManager.OpenScene(ScenePath);
                var player = UnityEngine.Object.FindAnyObjectByType<Survivor>();
                var hud = UnityEngine.Object.FindAnyObjectByType<LabHud>();
                if (!player || !hud) throw new InvalidOperationException("Missing survivor or HUD.");
                var dummy = UnityEngine.Object.FindAnyObjectByType<TrainingDummy>();
                if (!dummy) dummy = BuildDummy().GetComponent<TrainingDummy>();
                if (!GameObject.Find("Reach markers") && !GameObject.Find("Reach mark 1 m"))
                    BuildDummyMarkers(new GameObject("Reach markers").transform);
                EnsurePlayerHurtboxes(player);
                var zombie = UnityEngine.Object.FindAnyObjectByType<Zombie>();
                if (!zombie) zombie = BuildZombie().GetComponent<Zombie>();
                player.dummy = hud.dummy = dummy;
                player.zombie = hud.zombie = zombie;
                hud.player = player;
                hud.vitals = player.GetComponent<Vitals>();
                PrefabUtility.RecordPrefabInstancePropertyModifications(player);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene()))
                    throw new IOException("Could not save migrated CombatLab.");
            }

            var other = EditorBuildSettings.scenes.Where(s => s.path != ScenePath);
            EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(ScenePath,true)}.Concat(other).ToArray();
            AssetDatabase.SaveAssets();
            Verify();
        }

        static void Configure()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets.Length == 0) throw new InvalidOperationException("Save project settings and rerun setup.");
            var settings = new SerializedObject(assets[0]);
            var handler = settings.FindProperty("activeInputHandler");
            if (handler != null && handler.intValue == 0)
            {
                handler.intValue = 1;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Debug.LogWarning("Input System enabled. Restart Unity before playing.");
            }
            if (GraphicsSettings.defaultRenderPipeline != null) return;
            string path = Root + "/LabPipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (!pipeline)
            {
                var data = LoadOrCreateRenderer();
                pipeline = UniversalRenderPipelineAsset.Create(data);
                pipeline.shadowDistance = 55;
                AssetDatabase.CreateAsset(pipeline,path);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
        }
        static UniversalRendererData LoadOrCreateRenderer()
        {
            var path = Root + "/LabRenderer.asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data,path);
            }
            return data;
        }

        [MenuItem("Tools/Zombie Soulslike/Verify Prototype")]
        public static void Verify()
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath);
            var actors = UnityEngine.Object.FindObjectsByType<Survivor>();
            if (actors.Length != 1 || !actors[0].cameraRig || actors[0].cameraRig.target != actors[0].transform
                || !actors[0].pose || actors[0].pose.feet.Length != 2 || !Camera.main
                || !UnityEngine.Object.FindAnyObjectByType<LabHud>())
                throw new InvalidOperationException("CombatLab scene wiring incomplete");
            var dummies = UnityEngine.Object.FindObjectsByType<TrainingDummy>();
            if (dummies.Length != 1 || dummies[0].GetComponentsInChildren<Hurtbox>().Length < 6)
                throw new InvalidOperationException("CombatLab dummy missing hurtboxes.");
            var fists = FistMoves.Defaults();
            if (fists.Length != 3 || fists.Any(m => m.TotalTicks <= 0 || m.staminaCost <= 0))
                throw new InvalidOperationException("Fist move data incomplete.");
            if (!CombatMath.RollInvulnerableAt(CombatMath.RollProtectedFirstTick)
                || CombatMath.RollInvulnerableAt(CombatMath.RollProtectedFirstTick - 1)
                || !CombatMath.RollInvulnerableAt(CombatMath.RollProtectedLastTick)
                || CombatMath.RollInvulnerableAt(CombatMath.RollProtectedLastTick + 1))
                throw new InvalidOperationException("Roll i-frame window misconfigured.");
            var zombies = UnityEngine.Object.FindObjectsByType<Zombie>();
            if (zombies.Length != 1 || zombies[0].GetComponentsInChildren<Hurtbox>().Length < 6
                || actors[0].GetComponentsInChildren<Hurtbox>().Length < 6)
                throw new InvalidOperationException("CombatLab zombie/player hurtboxes missing.");
            var hud = UnityEngine.Object.FindAnyObjectByType<LabHud>();
            if (hud.player != actors[0] || hud.vitals != actors[0].GetComponent<Vitals>()
                || hud.dummy != dummies[0] || hud.zombie != zombies[0]
                || actors[0].dummy != hud.dummy || actors[0].zombie != hud.zombie
                || new Component[] { actors[0], hud.dummy, hud.zombie }.Any(
                    actor => actor.GetComponents<Vitals>().Length != 1))
                throw new InvalidOperationException("Invalid actor references or duplicate Vitals.");
            var zombieMoves = ZombieMoves.Defaults();
            if (zombieMoves.Length != 4 || zombieMoves.Any(m => m.TotalTicks <= 0)
                || zombieMoves[0].startupTicks != 36 || zombieMoves[1].startupTicks != 24
                || zombieMoves[2].startupTicks != 58 || !zombieMoves[2].stagger)
                throw new InvalidOperationException("Zombie move data incomplete.");
            Physics.SyncTransforms();
            Vector3 spawn = zombies[0].transform.position;
            if (Physics.CheckCapsule(spawn + Vector3.up*.38f, spawn + Vector3.up*1.5f, .32f, 1))
                throw new InvalidOperationException("Zombie spawns inside cover.");
            if (Physics.CheckCapsule(new Vector3(0,.45f,3), new Vector3(0,1.54f,3),.32f,1))
                throw new InvalidOperationException("Doorway is blocked.");
            for (int i = 0; i < 8; i++)
            {
                var origin = new Vector3(7,3,-1+i*.5f);
                if (!Physics.Raycast(origin, Vector3.down, out var hit, 4, 1)
                    || Mathf.Abs(hit.point.y - .18f*(i+1)) > .01f)
                    throw new InvalidOperationException("Invalid stair " + i);
            }
            var probe = new GameObject("Test vitals");
            try
            {
                var v = probe.AddComponent<Vitals>();
                v.Restore();
                for (int i = 0; i < 4; i++) if (!v.Spend(24)) throw new Exception("Unexpected roll rejection");
                if (v.Spend(12)) throw new Exception("Overspending");
                v.Tick(.5f);
                if (v.Stamina != 4) throw new Exception("Regen delay");
                v.Tick(1);
                if (v.Stamina != 29) throw new Exception("Regen rate");
                v.Damage(120);
                if (v.Health != 0) throw new Exception("Health clamp");
                v.Restore();
                if (v.Health != 100 || v.Stamina != 100) throw new Exception("Reset");
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
            Debug.Log("CombatLab wiring and vitals checks passed. Play Mode tests still required.");
        }
    }
}
