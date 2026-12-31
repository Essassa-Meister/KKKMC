#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

namespace SamuraiAction.Editor
{
    public static class SamuraiSceneBuilder
    {
        private const string SceneFolder = "Assets/Scenes/SamuraiAction";
        private const string ScenePath = "Assets/Scenes/SamuraiAction/SamuraiDuelScene.unity";
        private const string WeaponAssetFolder = "Assets/Settings/SamuraiAction/Weapons";
        private const string MaterialFolder = "Assets/Prefub/SamuraiAction/Materials";

        [MenuItem("Tools/Samurai Action/Build Duel Scene")]
        public static void BuildDuelScene()
        {
            EnsureFolder("Assets/Scenes", "SamuraiAction");
            EnsureFolder("Assets/Settings", "SamuraiAction");
            EnsureFolder("Assets/Settings/SamuraiAction", "Weapons");
            EnsureFolder("Assets/Prefub", "SamuraiAction");
            EnsureFolder("Assets/Prefub/SamuraiAction", "Materials");

            WeaponData[] weapons = CreateWeaponAssets();
            var mats = CreateArenaMaterials();
            SamuraiModelSetup.ConfigureModelAndAnimator();

            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SamuraiModelSetup.ModelFbxPath);
            RuntimeAnimatorController animCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SamuraiModelSetup.AnimatorControllerPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildAtmosphereAndLighting();
            BuildArenaGeometry(mats);

            // Player (Blender製ハイディテイル侍・藍色羽織)
            var playerGo = new GameObject("Player_Samurai");
            playerGo.transform.position = new Vector3(0f, 0.05f, -3.2f);
            playerGo.transform.rotation = Quaternion.identity;
            var pCC = playerGo.AddComponent<UnityEngine.CharacterController>();
            pCC.height = 1.76f;
            pCC.radius = 0.36f;
            pCC.center = new Vector3(0f, 0.88f, 0f);
            playerGo.AddComponent<HealthSystem>();
            playerGo.AddComponent<StaminaSystem>();
            var player = playerGo.AddComponent<FighterController>();
            AttachBlenderSamuraiModel(playerGo, modelPrefab, animCtrl, false);
            playerGo.AddComponent<PlayerCombatInput>();

            // Enemy (Blender製ハイディテイル侍・赤色羽織バージョン)
            var enemyGo = new GameObject("Enemy_Samurai");
            enemyGo.transform.position = new Vector3(0f, 0.05f, 3.2f);
            enemyGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var eCC = enemyGo.AddComponent<UnityEngine.CharacterController>();
            eCC.height = 1.76f;
            eCC.radius = 0.36f;
            eCC.center = new Vector3(0f, 0.88f, 0f);
            enemyGo.AddComponent<HealthSystem>();
            enemyGo.AddComponent<StaminaSystem>();
            var enemy = enemyGo.AddComponent<FighterController>();
            AttachBlenderSamuraiModel(enemyGo, modelPrefab, animCtrl, true);
            var enemyAI = enemyGo.AddComponent<SamuraiAIController>();

            // 相互参照・初期武器設定
            SetPrivateField(player, "isPlayer", true);
            SetPrivateField(player, "fighterName", "浪人（自機）");
            SetPrivateField(player, "startingWeapon", weapons[0]);
            SetPrivateField(player, "opponent", enemy);

            SetPrivateField(enemy, "isPlayer", false);
            SetPrivateField(enemy, "fighterName", "赤備えの剣士");
            SetPrivateField(enemy, "startingWeapon", weapons[0]);
            SetPrivateField(enemy, "opponent", player);

            // Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.12f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 120f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(1.1f, 2.5f, -7.5f);
            camGo.transform.LookAt(new Vector3(0f, 1.3f, 0f));
            var camCtrl = camGo.AddComponent<DuelCameraController>();
            camCtrl.SetTargets(player, enemy);

            // Manager & HUD
            var mgrGo = new GameObject("DuelGameManager");
            var mgr = mgrGo.AddComponent<DuelGameManager>();
            mgr.SetReferences(player, enemy, enemyAI, weapons);
            mgrGo.AddComponent<DuelHUD>();

            // EventSystem (New Input System UI module)
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[SamuraiSceneBuilder] Built scene successfully: {ScenePath}");
        }

        private static void AttachBlenderSamuraiModel(GameObject fighterGo, GameObject modelPrefab, RuntimeAnimatorController animCtrl, bool isEnemyRed)
        {
            if (modelPrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
                inst.name = "SamuraiModel";
                inst.transform.SetParent(fighterGo.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                var animator = inst.GetComponent<Animator>();
                if (animator == null) animator = inst.AddComponent<Animator>();
                animator.runtimeAnimatorController = animCtrl;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                SamuraiModelSetup.ApplyMaterialsToInstance(inst, isEnemyRed);

                fighterGo.AddComponent<SamuraiSpringBone>();
                var view = fighterGo.AddComponent<SamuraiCharacterView>();
                view.AutoBindReferences();
            }
            else
            {
                Debug.LogWarning("[SamuraiSceneBuilder] SamuraiCharacter.fbx not found; falling back to FighterVisuals.");
                var vis = fighterGo.AddComponent<FighterVisuals>();
                vis.ConfigureColors(!isEnemyRed,
                    isEnemyRed ? new Color(0.56f, 0.14f, 0.16f) : new Color(0.22f, 0.31f, 0.44f),
                    new Color(0.87f, 0.85f, 0.79f),
                    isEnemyRed ? new Color(0.32f, 0.08f, 0.10f) : new Color(0.14f, 0.18f, 0.25f));
            }
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static WeaponData[] CreateWeaponAssets()
        {
            WeaponType[] order = { WeaponType.Katana, WeaponType.IaiKatana, WeaponType.DualBlades, WeaponType.OneHanded };
            var list = new WeaponData[order.Length];

            for (int i = 0; i < order.Length; i++)
            {
                WeaponType type = order[i];
                string path = $"{WeaponAssetFolder}/{type}.asset";
                WeaponData asset = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<WeaponData>();
                    WeaponDataFactory.ApplyDefaults(asset, type);
                    AssetDatabase.CreateAsset(asset, path);
                }
                else
                {
                    WeaponDataFactory.ApplyDefaults(asset, type);
                    EditorUtility.SetDirty(asset);
                }
                list[i] = asset;
            }
            return list;
        }

        private class ArenaMaterials
        {
            public Material stoneFloor;
            public Material ringStone;
            public Material darkWood;
            public Material toriiRed;
            public Material lanternStone;
            public Material lanternGlow;
            public Material wallPlaster;
        }

        private static ArenaMaterials CreateArenaMaterials()
        {
            return new ArenaMaterials
            {
                stoneFloor = GetOrCreateMat("StoneFloor.mat", new Color(0.20f, 0.21f, 0.23f), 0.08f, 0.22f),
                ringStone = GetOrCreateMat("RingStone.mat", new Color(0.32f, 0.30f, 0.26f), 0.06f, 0.18f),
                darkWood = GetOrCreateMat("DarkWood.mat", new Color(0.14f, 0.10f, 0.08f), 0.05f, 0.24f),
                toriiRed = GetOrCreateMat("ToriiRed.mat", new Color(0.46f, 0.11f, 0.09f), 0.12f, 0.30f),
                lanternStone = GetOrCreateMat("LanternStone.mat", new Color(0.35f, 0.34f, 0.32f), 0.04f, 0.14f),
                lanternGlow = GetOrCreateEmissiveMat("LanternGlow.mat", new Color(1.0f, 0.72f, 0.36f), new Color(2.4f, 1.4f, 0.55f)),
                wallPlaster = GetOrCreateMat("WallPlaster.mat", new Color(0.28f, 0.27f, 0.25f), 0.02f, 0.12f)
            };
        }

        private static Shader FindLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            return s != null ? s : Shader.Find("Standard");
        }

        private static Material GetOrCreateMat(string fileName, Color color, float metallic, float smoothness)
        {
            string path = $"{MaterialFolder}/{fileName}";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(FindLitShader());
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMat(string fileName, Color baseColor, Color emissionColor)
        {
            Material mat = GetOrCreateMat(fileName, baseColor, 0f, 0.4f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildAtmosphereAndLighting()
        {
            // 月夜の霧と環境光（白い息が映える冷たい空気感）
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.09f, 0.12f, 0.17f);
            RenderSettings.fogDensity = 0.024f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.24f, 0.36f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.14f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.07f);

            var moonGo = new GameObject("Moonlight");
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.76f, 0.84f, 1.0f);
            moon.intensity = 1.45f;
            moon.shadows = LightShadows.Soft;
            moonGo.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
        }

        private static void BuildArenaGeometry(ArenaMaterials mats)
        {
            var arenaRoot = new GameObject("Arena_MoonlitDojo");

            // 外周の地面
            var ground = CreatePrim("Ground_Courtyard", arenaRoot.transform, PrimitiveType.Plane, Vector3.zero, new Vector3(4.5f, 1f, 4.5f), mats.stoneFloor, true);
            ground.isStatic = true;

            // 円形の決闘舞台
            CreatePrim("DuelRing_Base", arenaRoot.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.02f, 0f), new Vector3(23f, 0.05f, 23f), mats.ringStone, false);
            CreatePrim("DuelRing_Center", arenaRoot.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.01f, 0f), new Vector3(13f, 0.05f, 13f), mats.stoneFloor, false);

            // 外周の木柱と石塀
            const int pillarCount = 12;
            const float radius = 12.2f;
            for (int i = 0; i < pillarCount; i++)
            {
                float angle = (i / (float)pillarCount) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, 1.6f, Mathf.Sin(angle) * radius);
                var pillar = CreatePrim($"Pillar_{i}", arenaRoot.transform, PrimitiveType.Cube, pos, new Vector3(0.45f, 3.2f, 0.45f), mats.darkWood, true);
                pillar.transform.LookAt(new Vector3(0f, pos.y, 0f));

                // 低い土塀
                float midAngle = angle + (Mathf.PI / pillarCount);
                Vector3 wallPos = new Vector3(Mathf.Cos(midAngle) * (radius + 0.1f), 0.72f, Mathf.Sin(midAngle) * (radius + 0.1f));
                var wall = CreatePrim($"Wall_{i}", arenaRoot.transform, PrimitiveType.Cube, wallPos, new Vector3(6.2f, 1.44f, 0.35f), mats.wallPlaster, true);
                wall.transform.LookAt(new Vector3(0f, wallPos.y, 0f));
            }

            // 奥の鳥居シルエット
            var torii = new GameObject("Torii_Horizon").transform;
            torii.SetParent(arenaRoot.transform, false);
            torii.localPosition = new Vector3(0f, 0f, 15.5f);
            CreatePrim("ToriiPillarL", torii, PrimitiveType.Cylinder, new Vector3(-2.6f, 3.4f, 0f), new Vector3(0.48f, 3.4f, 0.48f), mats.toriiRed, false);
            CreatePrim("ToriiPillarR", torii, PrimitiveType.Cylinder, new Vector3(2.6f, 3.4f, 0f), new Vector3(0.48f, 3.4f, 0.48f), mats.toriiRed, false);
            CreatePrim("ToriiKasagi", torii, PrimitiveType.Cube, new Vector3(0f, 6.75f, 0f), new Vector3(8.0f, 0.46f, 0.72f), mats.toriiRed, false);
            CreatePrim("ToriiNuki", torii, PrimitiveType.Cube, new Vector3(0f, 5.45f, 0f), new Vector3(6.6f, 0.32f, 0.40f), mats.toriiRed, false);

            // 石灯籠（4基・暖色の照明で対比を演出）
            Vector3[] lanternPositions =
            {
                new Vector3(-7.8f, 0f, -7.8f),
                new Vector3(7.8f, 0f, -7.8f),
                new Vector3(-7.8f, 0f, 7.8f),
                new Vector3(7.8f, 0f, 7.8f)
            };
            for (int i = 0; i < lanternPositions.Length; i++)
            {
                BuildLantern(arenaRoot.transform, $"StoneLantern_{i}", lanternPositions[i], mats);
            }
        }

        private static void BuildLantern(Transform parent, string name, Vector3 pos, ArenaMaterials mats)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;

            CreatePrim("Base", root, PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(0.8f, 0.4f, 0.8f), mats.lanternStone, true);
            CreatePrim("Post", root, PrimitiveType.Cylinder, new Vector3(0f, 0.85f, 0f), new Vector3(0.32f, 0.55f, 0.32f), mats.lanternStone, true);
            CreatePrim("Firebox", root, PrimitiveType.Cube, new Vector3(0f, 1.52f, 0f), new Vector3(0.46f, 0.42f, 0.46f), mats.lanternGlow, false);
            CreatePrim("Roof", root, PrimitiveType.Cube, new Vector3(0f, 1.88f, 0f), new Vector3(0.92f, 0.18f, 0.92f), mats.lanternStone, false);

            var lightGo = new GameObject("LanternLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.68f, 0.32f);
            pt.intensity = 10f;
            pt.range = 14f;
        }

        private static GameObject CreatePrim(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = mat;
            return go;
        }

        private static void SetPrivateField(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[SamuraiSceneBuilder] Field not found: {target.GetType().Name}.{fieldName}");
                return;
            }
            if (value is bool b) prop.boolValue = b;
            else if (value is string s) prop.stringValue = s;
            else if (value is Object obj) prop.objectReferenceValue = obj;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool exists = list.Exists(s => s.path == scenePath);
            if (!exists)
            {
                list.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
        }
    }
}
#endif
