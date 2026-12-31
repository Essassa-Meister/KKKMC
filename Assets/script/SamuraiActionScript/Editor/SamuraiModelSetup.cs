#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SamuraiAction.Editor
{
    /// <summary>
    /// Blender製 SamuraiCharacter.fbx のインポート設定（17クリップ・ループ設定）、
    /// 青（自機）／赤（敵）用 URP トゥーンマテリアル群、および SamuraiAnimator.controller を自動構築する。
    /// </summary>
    public static class SamuraiModelSetup
    {
        public const string ModelFbxPath = "Assets/Prefub/SamuraiAction/Models/SamuraiCharacter.fbx";
        public const string TextureFolder = "Assets/Prefub/SamuraiAction/Models/Textures";
        public const string CharMatFolder = "Assets/Prefub/SamuraiAction/Materials/Character";
        public const string AnimatorFolder = "Assets/Prefub/SamuraiAction/Animator";
        public const string AnimatorControllerPath = "Assets/Prefub/SamuraiAction/Animator/SamuraiAnimator.controller";

        private static readonly HashSet<string> LoopingClips = new HashSet<string>
        {
            "Idle_Drawn", "Idle_Sheathed", "Walk_Forward", "Run_Dash", "Guard", "Iai_Stance"
        };

        public static void ConfigureModelAndAnimator()
        {
            EnsureFolder("Assets/Prefub", "SamuraiAction");
            EnsureFolder("Assets/Prefub/SamuraiAction", "Materials");
            EnsureFolder("Assets/Prefub/SamuraiAction/Materials", "Character");
            EnsureFolder("Assets/Prefub/SamuraiAction", "Animator");

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. テクスチャインポート設定
            ConfigureTextures();

            // 2. FBX モデル＆17アニメーションクリップのインポート設定
            ConfigureFbxImporter();

            // 3. 自機（青）・敵（赤）用の原神風トゥーンマテリアル群を生成
            BuildCharacterMaterials();

            // 4. 全17クリップを登録した AnimatorController を生成
            BuildAnimatorController();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SamuraiModelSetup] Configured FBX, materials, and AnimatorController successfully.");
        }

        private static void ConfigureTextures()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (ti.maxTextureSize < 1024) { ti.maxTextureSize = 1024; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static void ConfigureFbxImporter()
        {
            var mi = AssetImporter.GetAtPath(ModelFbxPath) as ModelImporter;
            if (mi == null)
            {
                Debug.LogError($"[SamuraiModelSetup] FBX not found at {ModelFbxPath}");
                return;
            }

            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.SaveAndReimport();

            // デフォルトのクリップ一覧からループフラグを設定（Blender NLA名のクリーンアップも含む）
            var defaultClips = mi.defaultClipAnimations;
            if (defaultClips != null && defaultClips.Length > 0)
            {
                var configured = new List<ModelImporterClipAnimation>();
                foreach (var c in defaultClips)
                {
                    string cleanName = NormalizeClipName(c.name);
                    c.name = cleanName;
                    c.loopTime = LoopingClips.Contains(cleanName);
                    configured.Add(c);
                }
                mi.clipAnimations = configured.ToArray();
                mi.SaveAndReimport();
            }
        }

        private static string NormalizeClipName(string raw)
        {
            // Blender FBX 出力は "Samurai_Armature|Slash_Combo1" の形式になることがあるため末尾名へ正規化
            int bar = raw.LastIndexOf('|');
            if (bar >= 0 && bar < raw.Length - 1) return raw.Substring(bar + 1);
            return raw;
        }

        public static Dictionary<string, Material> LoadCharacterMaterials(bool isEnemyRed)
        {
            string suffix = isEnemyRed ? "_Red" : "_Blue";
            var dict = new Dictionary<string, Material>();

            string[] sharedNames =
            {
                "Mat_Skin", "Mat_Hair", "Mat_InnerCollar", "Mat_Hakama", "Mat_Obi",
                "Mat_Bandage", "Mat_Amigasa", "Mat_Rope", "Mat_Brass", "Mat_Blade",
                "Mat_Hilt", "Mat_Saya", "Mat_Waraji", "Mat_Strap"
            };
            foreach (string n in sharedNames)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{CharMatFolder}/{n}.mat");
                if (m != null) dict[n] = m;
            }

            dict["Mat_Face"] = AssetDatabase.LoadAssetAtPath<Material>($"{CharMatFolder}/Mat_Face{suffix}.mat");
            dict["Mat_Kimono"] = AssetDatabase.LoadAssetAtPath<Material>($"{CharMatFolder}/Mat_Kimono{suffix}.mat");
            dict["Mat_KimonoTrim"] = AssetDatabase.LoadAssetAtPath<Material>($"{CharMatFolder}/Mat_KimonoTrim{suffix}.mat");
            return dict;
        }

        public static void ApplyMaterialsToInstance(GameObject modelInstance, bool isEnemyRed)
        {
            var matMap = LoadCharacterMaterials(isEnemyRed);
            var renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string key = mats[i].name;
                    int dot = key.IndexOf('.');
                    if (dot > 0) key = key.Substring(0, dot);
                    if (matMap.TryGetValue(key, out Material replacement) && replacement != null)
                    {
                        mats[i] = replacement;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void BuildCharacterMaterials()
        {
            // 共通マテリアル
            CreateOrUpdateToonMat("Mat_Skin", new Color(0.96f, 0.84f, 0.74f), new Color(0.83f, 0.65f, 0.56f), null, 0.14f, 0f, 0.22f, false);
            CreateOrUpdateToonMat("Mat_Hair", new Color(0.13f, 0.13f, 0.16f), new Color(0.06f, 0.06f, 0.09f), null, 0.45f, 0.08f, 0.46f, true);
            CreateOrUpdateToonMat("Mat_InnerCollar", new Color(0.94f, 0.92f, 0.88f), new Color(0.68f, 0.66f, 0.64f), null, 0.14f, 0f, 0.18f, false);
            CreateOrUpdateToonMat("Mat_Hakama", Color.white, new Color(0.64f, 0.62f, 0.60f), "tex_hakama.png", 0.15f, 0f, 0.20f, true);
            CreateOrUpdateToonMat("Mat_Obi", new Color(0.92f, 0.90f, 0.85f), new Color(0.66f, 0.64f, 0.60f), null, 0.15f, 0f, 0.18f, true);
            CreateOrUpdateToonMat("Mat_Bandage", Color.white, new Color(0.64f, 0.60f, 0.56f), "tex_bandage.png", 0.12f, 0f, 0.16f, false);
            CreateOrUpdateToonMat("Mat_Amigasa", Color.white, new Color(0.66f, 0.56f, 0.42f), "tex_amigasa.png", 0.15f, 0f, 0.22f, true);
            CreateOrUpdateToonMat("Mat_Rope", new Color(0.70f, 0.58f, 0.40f), new Color(0.44f, 0.35f, 0.24f), null, 0.15f, 0f, 0.18f, false);
            CreateOrUpdateToonMat("Mat_Brass", new Color(0.80f, 0.65f, 0.34f), new Color(0.42f, 0.32f, 0.18f), null, 0.72f, 0.88f, 0.34f, false);
            CreateOrUpdateToonMat("Mat_Blade", Color.white, new Color(0.48f, 0.52f, 0.60f), "tex_blade.png", 0.92f, 0.96f, 0.44f, false);
            CreateOrUpdateToonMat("Mat_Hilt", Color.white, new Color(0.28f, 0.26f, 0.26f), "tex_hilt.png", 0.24f, 0.06f, 0.18f, false);
            CreateOrUpdateToonMat("Mat_Saya", new Color(0.10f, 0.09f, 0.12f), new Color(0.04f, 0.04f, 0.06f), null, 0.78f, 0.30f, 0.30f, false);
            CreateOrUpdateToonMat("Mat_Waraji", new Color(0.64f, 0.54f, 0.35f), new Color(0.40f, 0.33f, 0.20f), null, 0.12f, 0f, 0.14f, false);
            CreateOrUpdateToonMat("Mat_Strap", new Color(0.20f, 0.18f, 0.17f), new Color(0.10f, 0.09f, 0.09f), null, 0.15f, 0f, 0.16f, false);

            // 自機（青：デザインシート準拠）
            CreateOrUpdateToonMat("Mat_Face_Blue", Color.white, new Color(0.86f, 0.74f, 0.68f), "tex_face_player.png", 0.10f, 0f, 0.14f, false);
            CreateOrUpdateToonMat("Mat_Kimono_Blue", Color.white, new Color(0.48f, 0.52f, 0.66f), "tex_kimono_blue.png", 0.18f, 0f, 0.32f, true);
            CreateOrUpdateToonMat("Mat_KimonoTrim_Blue", new Color(0.14f, 0.18f, 0.27f), new Color(0.07f, 0.09f, 0.14f), null, 0.18f, 0f, 0.22f, false);

            // 敵（赤：同一モデルの赤色違い）
            CreateOrUpdateToonMat("Mat_Face_Red", Color.white, new Color(0.86f, 0.74f, 0.68f), "tex_face_enemy.png", 0.10f, 0f, 0.14f, false);
            CreateOrUpdateToonMat("Mat_Kimono_Red", Color.white, new Color(0.56f, 0.34f, 0.38f), "tex_kimono_red.png", 0.18f, 0f, 0.32f, true);
            CreateOrUpdateToonMat("Mat_KimonoTrim_Red", new Color(0.32f, 0.08f, 0.10f), new Color(0.16f, 0.04f, 0.05f), null, 0.18f, 0f, 0.22f, false);
        }

        private static Material CreateOrUpdateToonMat(string matName, Color baseCol, Color shadowCol, string texFile, float smooth, float metallic, float rim, bool doubleSided)
        {
            string path = $"{CharMatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader s = Shader.Find("SamuraiAction/ToonLit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");

            if (mat == null)
            {
                mat = new Material(s);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = s;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
            if (mat.HasProperty("_ShadowColor")) mat.SetColor("_ShadowColor", shadowCol);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", rim);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);

            if (!string.IsNullOrEmpty(texFile))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texFile}");
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    mat.mainTexture = tex;
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AnimatorController BuildAnimatorController()
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(AnimatorControllerPath);
            }

            var controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorControllerPath);
            var sm = controller.layers[0].stateMachine;

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(ModelFbxPath);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object o in subAssets)
            {
                if (o is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    clips[NormalizeClipName(clip.name)] = clip;
                }
            }

            AnimatorState defaultState = null;
            int idx = 0;
            foreach (var kv in clips)
            {
                int col = idx % 4;
                int row = idx / 4;
                var state = sm.AddState(kv.Key, new Vector3(260 + col * 220, row * 70, 0));
                state.motion = kv.Value;
                if (kv.Key == "Idle_Drawn") defaultState = state;
                idx++;
            }

            if (defaultState != null) sm.defaultState = defaultState;
            EditorUtility.SetDirty(controller);
            Debug.Log($"[SamuraiModelSetup] Built AnimatorController with {clips.Count} animation states.");
            return controller;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
#endif
