#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

namespace HamamatsuRPG.Editor
{
    public static class HamamatsuSceneBuilder
    {
        private const string SceneFolder = "Assets/Scenes/HamamatsuRPG";
        private const string ScenePath = "Assets/Scenes/HamamatsuRPG/HamamatsuHandayamaScene.unity";
        private const string ModelFolder = "Assets/Prefub/HamamatsuRPG/Models";
        private const string TexFolder = "Assets/Prefub/HamamatsuRPG/Models/Textures";
        private const string MatFolder = "Assets/Prefub/HamamatsuRPG/Materials";
        private const string AnimFolder = "Assets/Prefub/HamamatsuRPG/Animator";
        private const string AnimCtrlPath = "Assets/Prefub/HamamatsuRPG/Animator/RPGProtagAnimator.controller";
        private const string MetaJsonPath = "Assets/Prefub/HamamatsuRPG/Models/hamamatsu_world_meta.json";

        [Serializable] private class BoundsJson { public float minX, maxX, minZ, maxZ; }
        [Serializable] private class LandmarkJson { public string name, district; public float x, y, z, realElevMeters; }
        [Serializable] private class WorldMetaJson { public float elevOffsetMeters; public BoundsJson unityBounds; public LandmarkJson[] landmarks; }

        [MenuItem("Tools/Hamamatsu RPG/Build Handayama Town Scene")]
        public static void BuildHandayamaScene()
        {
            EnsureFolder("Assets/Scenes", "HamamatsuRPG");
            EnsureFolder("Assets/Prefub", "HamamatsuRPG");
            EnsureFolder("Assets/Prefub/HamamatsuRPG", "Materials");
            EnsureFolder("Assets/Prefub/HamamatsuRPG", "Animator");

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            ConfigureTextures();
            ConfigureAllFbxImporters();
            var matMap = BuildYokaiMaterials();
            var animCtrl = BuildProtagonistAnimator();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildYokaiDaylightAtmosphere();

            // 1. ワールドモジュール（Blender 5.1 実測GISモデル5種）
            var worldRoot = new GameObject("Hamamatsu_Handayama_World");
            InstantiateWorldModule(worldRoot.transform, "Hamamatsu_Terrain.fbx",      matMap, addCollider: true,  isStatic: true);
            InstantiateWorldModule(worldRoot.transform, "Hamamatsu_RoadsAndWater.fbx", matMap, addCollider: true,  isStatic: true);
            InstantiateWorldModule(worldRoot.transform, "Hamamatsu_Buildings.fbx",    matMap, addCollider: true,  isStatic: true);
            InstantiateWorldModule(worldRoot.transform, "Hamamatsu_Landmarks.fbx",    matMap, addCollider: true,  isStatic: true);
            InstantiateWorldModule(worldRoot.transform, "Hamamatsu_StreetProps.fbx",  matMap, addCollider: false, isStatic: true);

            // 2. 実測メタデータ読み込み
            var mgrGo = new GameObject("HamamatsuWorldManager");
            var worldData = mgrGo.AddComponent<HamamatsuWorldData>();
            Vector3 spawnPos = new Vector3(0f, 52f, 0f);
            LoadMetaIntoWorldData(worldData, out spawnPos);

            // 3. 主人公（Blender製 妖怪ウォッチ2風キャラ＋自転車）
            var playerGo = new GameObject("RPG_Player");
            playerGo.transform.position = spawnPos + Vector3.up * 2.0f;
            playerGo.transform.rotation = Quaternion.identity;
            var cc = playerGo.AddComponent<UnityEngine.CharacterController>();
            cc.height = 1.45f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.725f, 0f);
            cc.slopeLimit = 56f;
            cc.stepOffset = 0.55f;

            var protagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/RPG_Protagonist.fbx");
            if (protagPrefab != null)
            {
                var heroInst = (GameObject)PrefabUtility.InstantiatePrefab(protagPrefab);
                heroInst.name = "HeroModel";
                heroInst.transform.SetParent(playerGo.transform, false);
                heroInst.transform.localPosition = Vector3.zero;
                heroInst.transform.localRotation = Quaternion.identity;
                var anim = heroInst.GetComponent<Animator>();
                if (anim == null) anim = heroInst.AddComponent<Animator>();
                anim.runtimeAnimatorController = animCtrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                ApplyMaterials(heroInst, matMap);
            }

            var playerCtrl = playerGo.AddComponent<HamamatsuPlayerController>();
            playerCtrl.AutoBind();

            // 4. 妖怪ウォッチ2風 斜め見下ろしRPGカメラ
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.56f, 0.78f, 0.96f); // 爽やかな静岡の晴天スカイブルー
            cam.fieldOfView = 44f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2400f;
            camGo.AddComponent<AudioListener>();
            var topCam = camGo.AddComponent<YokaiTopDownCamera>();
            topCam.SetTarget(playerGo.transform);
            topCam.SnapImmediate();

            // 5. RPG HUD（地区プレート＋リアル衛星ミニマップ）
            var hud = mgrGo.AddComponent<HamamatsuRPGHUD>();
            var miniTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFolder}/tex_hamamatsu_minimap.png");
            hud.Configure(playerCtrl, miniTex);

            // 6. EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[HamamatsuSceneBuilder] Built Yo-kai Watch 2 style Hamamatsu Handayama scene: {ScenePath}");
        }

        private static void BuildYokaiDaylightAtmosphere()
        {
            // 妖怪ウォッチ2風の明るく澄んだ日本の夏の昼下がりライティング
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.86f, 0.96f);
            RenderSettings.fogStartDistance = 260f;
            RenderSettings.fogEndDistance = 1350f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.82f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.80f, 0.76f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.44f, 0.38f);

            var sunGo = new GameObject("SunLight_ShizuokaDay");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.48f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.58f;
            sunGo.transform.rotation = Quaternion.Euler(50f, -34f, 0f);
        }

        private static void InstantiateWorldModule(Transform parent, string fbxFile, Dictionary<string, Material> matMap, bool addCollider, bool isStatic)
        {
            string path = $"{ModelFolder}/{fbxFile}";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[HamamatsuSceneBuilder] Missing FBX: {path}");
                return;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            inst.isStatic = isStatic;

            ApplyMaterials(inst, matMap);

            if (addCollider)
            {
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mc = mf.gameObject.GetComponent<MeshCollider>();
                    if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
        }

        private static void ConfigureTextures()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexFolder });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                int wantedMax = path.Contains("tex_hamamatsu_ground") ? 2048 : 1024;
                if (ti.maxTextureSize < wantedMax) { ti.maxTextureSize = wantedMax; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (path.Contains("minimap") && !ti.isReadable) { ti.isReadable = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static void ConfigureAllFbxImporters()
        {
            string[] staticModels = { "Hamamatsu_Terrain.fbx", "Hamamatsu_RoadsAndWater.fbx", "Hamamatsu_Buildings.fbx", "Hamamatsu_Landmarks.fbx", "Hamamatsu_StreetProps.fbx" };
            foreach (string f in staticModels)
            {
                var mi = AssetImporter.GetAtPath($"{ModelFolder}/{f}") as ModelImporter;
                if (mi == null) continue;
                bool dirty = false;
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (mi.indexFormat != ModelImporterIndexFormat.UInt32) { mi.indexFormat = ModelImporterIndexFormat.UInt32; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }

            var pmi = AssetImporter.GetAtPath($"{ModelFolder}/RPG_Protagonist.fbx") as ModelImporter;
            if (pmi != null)
            {
                pmi.animationType = ModelImporterAnimationType.Generic;
                pmi.importAnimation = true;
                pmi.SaveAndReimport();
                var dclips = pmi.defaultClipAnimations;
                if (dclips != null && dclips.Length > 0)
                {
                    foreach (var c in dclips)
                    {
                        c.name = CleanClipName(c.name);
                        c.loopTime = true;
                    }
                    pmi.clipAnimations = dclips;
                    pmi.SaveAndReimport();
                }
            }
        }

        private static string CleanClipName(string raw)
        {
            int bar = raw.LastIndexOf('|');
            return (bar >= 0 && bar < raw.Length - 1) ? raw.Substring(bar + 1) : raw;
        }

        private static Dictionary<string, Material> BuildYokaiMaterials()
        {
            var map = new Dictionary<string, Material>();

            void Add(string name, Color col, string tex = null, float smooth = 0.14f, bool dbl = false)
            {
                string path = $"{MatFolder}/{name}.mat";
                Shader s = Shader.Find("HamamatsuRPG/YokaiToon");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(s);
                    AssetDatabase.CreateAsset(mat, path);
                }
                else mat.shader = s;

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", dbl ? 0f : 2f);
                if (!string.IsNullOrEmpty(tex))
                {
                    var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFolder}/{tex}");
                    if (t != null)
                    {
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", t);
                        mat.mainTexture = t;
                    }
                }
                EditorUtility.SetDirty(mat);
                map[name] = mat;
            }

            // World Materials
            Add("HMat_Ground", Color.white, "tex_hamamatsu_ground.png", 0.08f);
            Add("HMat_Road", Color.white, "tex_road_asphalt.png", 0.12f);
            Add("HMat_Concrete", new Color(0.75f, 0.74f, 0.71f), null, 0.10f);
            Add("HMat_Water", new Color(0.20f, 0.68f, 0.90f), null, 0.72f);
            Add("HMat_BridgeRail", new Color(0.90f, 0.90f, 0.88f), null, 0.25f);

            Add("HMat_HouseCream", Color.white, "tex_house_cream.png", 0.12f);
            Add("HMat_HousePeach", Color.white, "tex_house_peach.png", 0.12f);
            Add("HMat_HouseGray", Color.white, "tex_house_gray.png", 0.12f);
            Add("HMat_Apartment", Color.white, "tex_apt_facade.png", 0.14f);
            Add("HMat_Shop", Color.white, "tex_shop_facade.png", 0.18f);
            Add("HMat_School", Color.white, "tex_school_facade.png", 0.15f);
            Add("HMat_Hospital", Color.white, "tex_hospital_facade.png", 0.20f);
            Add("HMat_Greenhouse", new Color(0.92f, 0.96f, 0.94f), null, 0.45f);

            Add("HMat_RoofCharcoal", Color.white, "tex_roof_charcoal.png", 0.18f);
            Add("HMat_RoofBrown", Color.white, "tex_roof_brown.png", 0.18f);
            Add("HMat_RoofSlate", Color.white, "tex_roof_slate.png", 0.18f);
            Add("HMat_RoofTerracotta", Color.white, "tex_roof_terracotta.png", 0.18f);
            Add("HMat_RoofFlat", new Color(0.70f, 0.72f, 0.74f), null, 0.10f);
            Add("HMat_GymRoof", new Color(0.78f, 0.82f, 0.86f), null, 0.35f);

            Add("HMat_SignDonki", Color.white, "tex_sign_donki.png", 0.35f);
            Add("HMat_SignDCM", Color.white, "tex_sign_dcm.png", 0.35f);
            Add("HMat_SignHospital", Color.white, "tex_sign_hospital.png", 0.30f);
            Add("HMat_SignFamima", Color.white, "tex_sign_famima.png", 0.35f);
            Add("HMat_SignNittai", Color.white, "tex_sign_nittai.png", 0.30f);
            Add("HMat_TennisCourt", Color.white, "tex_tennis_court.png", 0.10f);

            Add("HMat_ToriiRed", new Color(0.88f, 0.18f, 0.13f), null, 0.24f);
            Add("HMat_Wood", new Color(0.48f, 0.32f, 0.18f), null, 0.12f);
            Add("HMat_MetalPole", new Color(0.66f, 0.69f, 0.73f), null, 0.45f);
            Add("HMat_SignalDark", new Color(0.18f, 0.20f, 0.22f), null, 0.28f);
            Add("HMat_SignalGreen", new Color(0.14f, 0.90f, 0.48f), null, 0.55f);
            Add("HMat_SignalRed", new Color(0.95f, 0.18f, 0.16f), null, 0.55f);
            Add("HMat_YellowAccent", new Color(0.98f, 0.80f, 0.14f), null, 0.30f);
            Add("HMat_BlueAccent", new Color(0.14f, 0.46f, 0.86f), null, 0.30f);
            Add("HMat_TreeTrunk", new Color(0.44f, 0.30f, 0.18f), null, 0.08f);
            Add("HMat_Foliage1", new Color(0.24f, 0.62f, 0.24f), null, 0.12f);
            Add("HMat_Foliage2", new Color(0.34f, 0.70f, 0.28f), null, 0.12f);
            Add("HMat_Sakura", new Color(0.98f, 0.74f, 0.80f), null, 0.16f);

            // Protagonist Materials
            Add("PMat_Face", Color.white, "tex_protag_face.png", 0.10f);
            Add("PMat_Skin", new Color(0.98f, 0.86f, 0.75f), null, 0.12f);
            Add("PMat_Hair", new Color(0.24f, 0.16f, 0.12f), null, 0.32f);
            Add("PMat_Jacket", new Color(0.90f, 0.22f, 0.18f), null, 0.18f);
            Add("PMat_White", new Color(0.96f, 0.96f, 0.94f), null, 0.16f);
            Add("PMat_Shorts", new Color(0.18f, 0.28f, 0.46f), null, 0.14f);
            Add("PMat_Shoes", new Color(0.92f, 0.24f, 0.20f), null, 0.24f);
            Add("PMat_Pack", new Color(0.96f, 0.74f, 0.16f), null, 0.16f);
            Add("PMat_BikeRed", new Color(0.14f, 0.58f, 0.88f), null, 0.55f);
            Add("PMat_Tire", new Color(0.13f, 0.14f, 0.15f), null, 0.10f);
            Add("PMat_Chrome", new Color(0.86f, 0.88f, 0.92f), null, 0.78f);

            return map;
        }

        private static void ApplyMaterials(GameObject inst, Dictionary<string, Material> matMap)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string k = mats[i].name;
                    int dot = k.IndexOf('.');
                    if (dot > 0) k = k.Substring(0, dot);
                    if (matMap.TryGetValue(k, out Material rep) && rep != null)
                    {
                        mats[i] = rep;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static AnimatorController BuildProtagonistAnimator()
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimCtrlPath) != null)
            {
                AssetDatabase.DeleteAsset(AnimCtrlPath);
            }

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimCtrlPath);
            var sm = ctrl.layers[0].stateMachine;
            var subs = AssetDatabase.LoadAllAssetsAtPath($"{ModelFolder}/RPG_Protagonist.fbx");
            AnimatorState def = null;
            int idx = 0;
            foreach (var o in subs)
            {
                if (o is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    string n = CleanClipName(clip.name);
                    var st = sm.AddState(n, new Vector3(260, idx * 65, 0));
                    st.motion = clip;
                    if (n == "Idle") def = st;
                    idx++;
                }
            }
            if (def != null) sm.defaultState = def;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static void LoadMetaIntoWorldData(HamamatsuWorldData wd, out Vector3 spawnPos)
        {
            spawnPos = new Vector3(0f, 52f, 0f);
            if (!File.Exists(MetaJsonPath)) return;

            var json = JsonUtility.FromJson<WorldMetaJson>(File.ReadAllText(MetaJsonPath));
            if (json == null || json.landmarks == null) return;

            string[] shortPins = { "日体高", "ドンキ", "浜松医大", "DCM", "染地川", "半田公園", "神社", "禅寺" };
            var list = new HamamatsuLandmark[json.landmarks.Length];
            for (int i = 0; i < json.landmarks.Length; i++)
            {
                var l = json.landmarks[i];
                list[i] = new HamamatsuLandmark
                {
                    name = l.name,
                    district = l.district,
                    shortPin = i < shortPins.Length ? shortPins[i] : "",
                    worldPosition = new Vector3(l.x, l.y, l.z),
                    realElevMeters = l.realElevMeters
                };
            }

            wd.Configure(
                json.unityBounds.minX, json.unityBounds.maxX,
                json.unityBounds.minZ, json.unityBounds.maxZ,
                json.elevOffsetMeters, list
            );
            if (list.Length > 0) spawnPos = list[0].worldPosition;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full)) AssetDatabase.CreateFolder(parent, child);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == scenePath))
            {
                list.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
        }
    }
}
#endif
