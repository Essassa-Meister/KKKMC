using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// キャラクターデザインシート準拠の滑らかな侍3Dモデル（原神風シェーディング）。
    /// ・自機：藍色の羽織／敵：赤色の羽織（同一モデルの色違い）
    /// ・羽織の裾・広い袖・帯の垂れ紐にリアルタイム Verlet 布シミュレーション適用
    /// ・高結びポニーテールにスプリングボーン適用
    /// ・両手持ちの斬撃・防御では 2ボーンIK で左手を常に柄へ固定し解剖学的破綻を解消
    /// ・被弾時の血飛沫／弾き・防御時の伸張火花／カスタム透過シェーダーによる煙状の白い吐息
    /// </summary>
    [RequireComponent(typeof(FighterController))]
    public class FighterVisuals : MonoBehaviour
    {
        [SerializeField] private bool isPlayerVisual = true;
        [SerializeField] private Color armorColor = new Color(0.22f, 0.30f, 0.42f); // 羽織・着物色（藍 / 赤）
        [SerializeField] private Color accentColor = new Color(0.86f, 0.84f, 0.78f); // 帯・袴系（生成り白）
        [SerializeField] private Color clothColor = new Color(0.16f, 0.22f, 0.31f);  // 濃い袖裏・袴影

        private FighterController fighter;

        private Transform visualRoot;
        private Transform hips;
        private Transform spine;
        private Transform chest;
        private Transform head;
        private Transform ponytailPivot;

        private Transform rightShoulder;
        private Transform rightElbow;
        private Transform rightHand;
        private Transform leftShoulder;
        private Transform leftElbow;
        private Transform leftHand;

        private Transform leftHip;
        private Transform leftKnee;
        private Transform rightHip;
        private Transform rightKnee;

        private Transform mainSwordPivot;
        private Transform mainBladeHolder;
        private Transform leftGripAnchor;
        private Transform offhandSwordPivot;
        private Transform scabbardPivot;
        private Transform scabbardHolder;
        private Transform mouthAnchor;

        private ParticleSystem breathParticles;
        private ParticleSystem clashSparkParticles;
        private ParticleSystem bloodParticles;

        private float breathBurstTimer = 0f;
        private float walkCycle = 0f;
        private float hitFlashTimer = 0f;
        private float twoHandIKWeight = 1f;
        private Color baseHaoriColor;

        private Material haoriMat;
        private Material haoriClothMat;
        private Material hakamaMat;
        private Material bladeMat;
        private Material hiltMat;
        private Material scabbardMat;

        private Texture2D faceTex;
        private Texture2D strawTex;
        private Texture2D chestTex;
        private Texture2D haoriTex;
        private Texture2D hakamaTex;
        private Texture2D smokeTex;
        private Texture2D bloodTex;
        private Texture2D sparkTex;

        private void Awake()
        {
            fighter = GetComponent<FighterController>();
            baseHaoriColor = armorColor;
            BuildRigIfNeeded();
            BuildParticleSystems();
        }

        private void Start()
        {
            if (fighter != null)
            {
                fighter.OnWeaponChanged += ApplyWeaponAppearance;
                fighter.OnCombatFeedback += HandleCombatFeedback;
                ApplyWeaponAppearance(fighter.CurrentWeapon);
            }
        }

        private void OnDestroy()
        {
            if (fighter != null)
            {
                fighter.OnWeaponChanged -= ApplyWeaponAppearance;
                fighter.OnCombatFeedback -= HandleCombatFeedback;
            }
            if (faceTex != null) Destroy(faceTex);
            if (strawTex != null) Destroy(strawTex);
            if (chestTex != null) Destroy(chestTex);
            if (haoriTex != null) Destroy(haoriTex);
            if (hakamaTex != null) Destroy(hakamaTex);
            if (smokeTex != null) Destroy(smokeTex);
            if (bloodTex != null) Destroy(bloodTex);
            if (sparkTex != null) Destroy(sparkTex);
        }

        public void ConfigureColors(bool isPlayer, Color haoriCol, Color hakamaAccentCol, Color darkTrimCol)
        {
            isPlayerVisual = isPlayer;
            armorColor = haoriCol;
            baseHaoriColor = haoriCol;
            accentColor = hakamaAccentCol;
            clothColor = darkTrimCol;
        }

        private Material CreateToonMat(Color color, Color shadowColor, Texture2D map = null, float smoothness = 0.22f, float metallic = 0f, float rimIntensity = 0.26f, bool doubleSided = false)
        {
            Shader s = Shader.Find("SamuraiAction/ToonLit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");

            var mat = new Material(s);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_ShadowColor")) mat.SetColor("_ShadowColor", shadowColor);
            if (map != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", map);
                mat.mainTexture = map;
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", rimIntensity);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            return mat;
        }

        private void BuildRigIfNeeded()
        {
            Transform existing = transform.Find("VisualRig");
            if (existing != null) Destroy(existing.gameObject);

            visualRoot = new GameObject("VisualRig").transform;
            visualRoot.SetParent(transform, false);

            // デザインシート準拠のテクスチャ
            bool isCrimsonEnemy = !isPlayerVisual;
            faceTex = SamuraiTextures.CreateAnimeFaceTexture(isCrimsonEnemy);
            strawTex = SamuraiTextures.CreateStrawWeaveTexture();
            chestTex = SamuraiTextures.CreateKimonoChestTexture(armorColor, clothColor);
            haoriTex = SamuraiTextures.CreateFabricTexture(Color.white, 0.16f);
            hakamaTex = SamuraiTextures.CreateFabricTexture(Color.white, 0.22f);

            Color shadowTint = isCrimsonEnemy
                ? new Color(0.54f, 0.34f, 0.38f)
                : new Color(0.48f, 0.52f, 0.66f);

            var chestMat = CreateToonMat(Color.white, shadowTint, chestTex, 0.16f, 0.0f, 0.28f, false);
            haoriMat = CreateToonMat(armorColor, shadowTint, haoriTex, 0.16f, 0.0f, 0.30f, false);
            haoriClothMat = CreateToonMat(armorColor, shadowTint, haoriTex, 0.16f, 0.0f, 0.34f, true);
            hakamaMat = CreateToonMat(new Color(0.87f, 0.85f, 0.79f), new Color(0.64f, 0.62f, 0.60f), hakamaTex, 0.14f, 0.0f, 0.18f, true);

            var obiMat = CreateToonMat(new Color(0.90f, 0.88f, 0.83f), new Color(0.66f, 0.64f, 0.60f), null, 0.15f, 0.0f, 0.18f, true);
            var bandageMat = CreateToonMat(new Color(0.89f, 0.86f, 0.80f), new Color(0.64f, 0.60f, 0.56f), null, 0.12f, 0.0f, 0.16f, false);
            var darkTrimMat = CreateToonMat(new Color(0.14f, 0.14f, 0.16f), new Color(0.08f, 0.08f, 0.10f), null, 0.18f, 0.0f, 0.20f, false);
            var hairMat = CreateToonMat(new Color(0.13f, 0.13f, 0.16f), new Color(0.06f, 0.06f, 0.09f), null, 0.42f, 0.08f, 0.44f, true);
            var skinMat = CreateToonMat(new Color(0.96f, 0.84f, 0.73f), new Color(0.84f, 0.66f, 0.56f), null, 0.12f, 0.0f, 0.20f, false);
            var faceMat = CreateToonMat(Color.white, new Color(0.86f, 0.74f, 0.68f), faceTex, 0.10f, 0.0f, 0.14f, false);
            var strawMat = CreateToonMat(Color.white, new Color(0.68f, 0.58f, 0.44f), strawTex, 0.14f, 0.0f, 0.20f, true);
            var cordMat = CreateToonMat(new Color(0.68f, 0.58f, 0.42f), new Color(0.45f, 0.36f, 0.26f), null, 0.15f, 0.0f, 0.18f, false);
            var brassMat = CreateToonMat(new Color(0.76f, 0.62f, 0.34f), new Color(0.42f, 0.32f, 0.18f), null, 0.72f, 0.85f, 0.32f, false);
            bladeMat = CreateToonMat(new Color(0.88f, 0.90f, 0.95f), new Color(0.46f, 0.50f, 0.58f), null, 0.92f, 0.95f, 0.42f, false);
            hiltMat = CreateToonMat(new Color(0.14f, 0.11f, 0.10f), new Color(0.06f, 0.05f, 0.06f), null, 0.20f, 0.05f, 0.18f, false);
            scabbardMat = CreateToonMat(new Color(0.10f, 0.09f, 0.11f), new Color(0.04f, 0.04f, 0.06f), null, 0.78f, 0.28f, 0.28f, false);

            // 腰（重心ピボット）
            hips = CreatePivot("Hips", visualRoot, new Vector3(0f, 0.94f, 0f));

            // 帯（幅広の生成り白の帯）
            var obiMesh = SamuraiMeshBuilder.BuildTaperedTube(0.18f, new[]
            {
                new Vector3(0.165f, 0f, 0.125f),
                new Vector3(0.160f, 0f, 0.120f),
                new Vector3(0.155f, 0f, 0.118f)
            }, 28, false);
            CreateMeshObject("ObiSash", hips, obiMesh, obiMat, new Vector3(0f, 0.04f, 0f), Quaternion.identity);

            // 帯の結び目＋垂れ紐（布物理で揺れる）
            CreateMeshObject("ObiKnot", hips, SamuraiMeshBuilder.BuildTaperedTube(0.09f, new[]
            {
                new Vector3(0.055f, 0f, 0.042f),
                new Vector3(0.068f, 0f, 0.050f),
                new Vector3(0.052f, 0f, 0.038f)
            }, 14, false), obiMat, new Vector3(0f, 0.04f, 0.135f), Quaternion.Euler(0f, 0f, 88f));

            // 脚・袴（滑らかなワイドプリーツ袴＋下腿の脚絆/包帯＋足袋＋草鞋）
            leftHip = CreatePivot("LeftHip", hips, new Vector3(-0.105f, -0.02f, 0f));
            var hakamaLegMesh = SamuraiMeshBuilder.BuildTaperedTube(0.49f, new[]
            {
                new Vector3(0.108f, 0f, 0.112f),
                new Vector3(0.118f, 0f, 0.122f),
                new Vector3(0.126f, 0f, 0.130f),
                new Vector3(0.120f, 0f, 0.122f)
            }, 24, true, true);
            CreateMeshObject("LeftHakamaThigh", leftHip, hakamaLegMesh, hakamaMat, new Vector3(0f, -0.47f, 0f), Quaternion.identity);

            leftKnee = CreatePivot("LeftKnee", leftHip, new Vector3(0f, -0.45f, 0f));
            var calfMesh = SamuraiMeshBuilder.BuildTaperedTube(0.42f, new[]
            {
                new Vector3(0.046f, 0f, 0.050f),
                new Vector3(0.060f, 0f, 0.066f),
                new Vector3(0.078f, 0f, 0.084f),
                new Vector3(0.092f, 0f, 0.096f)
            }, 20, true, true);
            CreateMeshObject("LeftCalfWrap", leftKnee, calfMesh, bandageMat, new Vector3(0f, -0.41f, 0f), Quaternion.identity);
            var hakamaHemMesh = SamuraiMeshBuilder.BuildTaperedTube(0.28f, new[]
            {
                new Vector3(0.112f, 0f, 0.116f),
                new Vector3(0.122f, 0f, 0.126f),
                new Vector3(0.116f, 0f, 0.120f)
            }, 22, true, false);
            CreateMeshObject("LeftHakamaHem", leftKnee, hakamaHemMesh, hakamaMat, new Vector3(0f, -0.22f, 0f), Quaternion.identity);
            BuildFoot("LeftFoot", leftKnee, bandageMat, strawMat, darkTrimMat);

            rightHip = CreatePivot("RightHip", hips, new Vector3(0.105f, -0.02f, 0f));
            CreateMeshObject("RightHakamaThigh", rightHip, hakamaLegMesh, hakamaMat, new Vector3(0f, -0.47f, 0f), Quaternion.identity);

            rightKnee = CreatePivot("RightKnee", rightHip, new Vector3(0f, -0.45f, 0f));
            CreateMeshObject("RightCalfWrap", rightKnee, calfMesh, bandageMat, new Vector3(0f, -0.41f, 0f), Quaternion.identity);
            CreateMeshObject("RightHakamaHem", rightKnee, hakamaHemMesh, hakamaMat, new Vector3(0f, -0.22f, 0f), Quaternion.identity);
            BuildFoot("RightFoot", rightKnee, bandageMat, strawMat, darkTrimMat);

            // 脊椎・上半身（滑らかな着物・合わせ襟）
            spine = CreatePivot("Spine", hips, new Vector3(0f, 0.08f, 0f));
            var torsoMesh = SamuraiMeshBuilder.BuildTaperedTube(0.45f, new[]
            {
                new Vector3(0.150f, 0f, 0.112f),
                new Vector3(0.146f, 0f, 0.108f),
                new Vector3(0.174f, 0.008f, 0.122f),
                new Vector3(0.192f, 0.008f, 0.124f),
                new Vector3(0.148f, 0f, 0.095f)
            }, 32, true, true);
            CreateMeshObject("KimonoTorso", spine, torsoMesh, chestMat, Vector3.zero, Quaternion.identity);

            chest = CreatePivot("Chest", spine, new Vector3(0f, 0.24f, 0f));

            // 首（自然な長さ・鎖骨〜顎ラインへ滑らかに接続）
            var neckMesh = SamuraiMeshBuilder.BuildTaperedTube(0.095f, new[]
            {
                new Vector3(0.054f, 0f, 0.054f),
                new Vector3(0.047f, 0f, 0.048f),
                new Vector3(0.045f, 0f, 0.046f)
            }, 20, true, true);
            CreateMeshObject("Neck", chest, neckMesh, skinMat, new Vector3(0f, 0.195f, 0.008f), Quaternion.identity);

            // 頭部（滑らかなアニメ造形＋目鼻口テクスチャ）
            head = CreatePivot("Head", chest, new Vector3(0f, 0.258f, 0.012f));
            CreateMeshObject("HeadSculpt", head, SamuraiMeshBuilder.BuildAnimeHead(40, 32), faceMat, Vector3.zero, Quaternion.identity);

            // 髪（前面を開けた滑らかな髪キャップ＋レイヤー前髪・横髪＋揺れる高結びポニーテール）
            BuildHair(head, hairMat, darkTrimMat);

            // 口元アンカー（白い息の発生位置）
            mouthAnchor = CreatePivot("MouthAnchor", head, new Vector3(0f, 0.055f, 0.112f));

            // 背中に背負う編笠（網代笠）＋胸元の立体結び紐
            var amigasaPivot = CreatePivot("AmigasaOnBack", chest, new Vector3(0f, 0.13f, -0.155f));
            amigasaPivot.localRotation = Quaternion.Euler(-82f, 0f, 0f);
            CreateMeshObject("AmigasaCone", amigasaPivot, SamuraiMeshBuilder.BuildAmigasa(0.245f, 0.122f, 48, 16), strawMat, Vector3.zero, Quaternion.identity);

            CreateMeshObject("HatCordKnot", chest, SamuraiMeshBuilder.BuildTaperedTube(0.036f, new[]
            {
                new Vector3(0.016f, 0f, 0.016f), new Vector3(0.020f, 0f, 0.020f), new Vector3(0.015f, 0f, 0.015f)
            }, 12, false, true), cordMat, new Vector3(0f, 0.075f, 0.126f), Quaternion.Euler(0f, 0f, 90f));
            CreateMeshObject("HatCordTailL", chest, SamuraiMeshBuilder.BuildHairLock(0.085f, 0.012f, 0.012f, 0.02f, -0.01f, 5, 6), cordMat, new Vector3(-0.006f, 0.072f, 0.128f), Quaternion.Euler(78f, -14f, 0f));
            CreateMeshObject("HatCordTailR", chest, SamuraiMeshBuilder.BuildHairLock(0.085f, 0.012f, 0.012f, 0.02f, 0.01f, 5, 6), cordMat, new Vector3(0.006f, 0.072f, 0.128f), Quaternion.Euler(78f, 14f, 0f));

            // 右腕（肩をなだらかに落とした着物袖＋包帯を巻いた前腕＋手）
            rightShoulder = CreatePivot("RightShoulder", chest, new Vector3(0.195f, 0.175f, 0f));
            var upperSleeveMesh = SamuraiMeshBuilder.BuildTaperedTube(0.28f, new[]
            {
                new Vector3(0.088f, -0.015f, 0.100f),
                new Vector3(0.084f, -0.012f, 0.096f),
                new Vector3(0.074f, -0.006f, 0.082f),
                new Vector3(0.056f, 0f, 0.062f)
            }, 24, true, true);
            CreateMeshObject("RUpperSleeve", rightShoulder, upperSleeveMesh, haoriMat, new Vector3(0f, -0.26f, 0f), Quaternion.identity);

            rightElbow = CreatePivot("RightElbow", rightShoulder, new Vector3(0.015f, -0.27f, 0f));
            var forearmMesh = SamuraiMeshBuilder.BuildTaperedTube(0.26f, new[]
            {
                new Vector3(0.034f, 0f, 0.036f),
                new Vector3(0.043f, 0f, 0.045f),
                new Vector3(0.050f, 0f, 0.052f)
            }, 20, true, true);
            CreateMeshObject("RForearmWrap", rightElbow, forearmMesh, bandageMat, new Vector3(0f, -0.25f, 0f), Quaternion.identity);
            rightHand = CreatePivot("RightHand", rightElbow, new Vector3(0f, -0.26f, 0.01f));
            CreateMeshObject("RPalm", rightHand, SamuraiMeshBuilder.BuildTaperedTube(0.09f, new[]
            {
                new Vector3(0.026f, 0f, 0.036f),
                new Vector3(0.036f, 0f, 0.046f),
                new Vector3(0.030f, 0f, 0.038f)
            }, 14, true, true), skinMat, new Vector3(0f, -0.07f, 0f), Quaternion.identity);

            // 左腕
            leftShoulder = CreatePivot("LeftShoulder", chest, new Vector3(-0.195f, 0.175f, 0f));
            CreateMeshObject("LUpperSleeve", leftShoulder, upperSleeveMesh, haoriMat, new Vector3(0f, -0.26f, 0f), Quaternion.identity);

            leftElbow = CreatePivot("LeftElbow", leftShoulder, new Vector3(-0.015f, -0.27f, 0f));
            CreateMeshObject("LForearmWrap", leftElbow, forearmMesh, bandageMat, new Vector3(0f, -0.25f, 0f), Quaternion.identity);
            leftHand = CreatePivot("LeftHand", leftElbow, new Vector3(0f, -0.26f, 0.01f));
            CreateMeshObject("LPalm", leftHand, SamuraiMeshBuilder.BuildTaperedTube(0.09f, new[]
            {
                new Vector3(0.026f, 0f, 0.036f),
                new Vector3(0.036f, 0f, 0.046f),
                new Vector3(0.030f, 0f, 0.038f)
            }, 14, true, true), skinMat, new Vector3(0f, -0.07f, 0f), Quaternion.identity);

            // リアルタイム布シミュレーション：袴の外側を綺麗に覆う羽織の裾＋広い垂れ袖＋帯の垂れ紐
            AttachClothPanel("CoatTail_Left", hips, new Vector3(-0.215f, 0.02f, -0.01f), Quaternion.Euler(0f, -86f, 0f), haoriClothMat, 6, 9, 0.34f, 0.68f, 0.34f, new Vector3(0f, 0f, 0.16f), 1.05f);
            AttachClothPanel("CoatTail_Right", hips, new Vector3(0.215f, 0.02f, -0.01f), Quaternion.Euler(0f, 86f, 0f), haoriClothMat, 6, 9, 0.34f, 0.68f, 0.34f, new Vector3(0f, 0f, 0.16f), 1.05f);
            AttachClothPanel("CoatTail_BackL", hips, new Vector3(-0.115f, 0.02f, -0.175f), Quaternion.Euler(0f, 188f, 0f), haoriClothMat, 5, 9, 0.25f, 0.72f, 0.30f, new Vector3(0f, 0f, 0.18f), 1.15f);
            AttachClothPanel("CoatTail_BackR", hips, new Vector3(0.115f, 0.02f, -0.175f), Quaternion.Euler(0f, 172f, 0f), haoriClothMat, 5, 9, 0.25f, 0.72f, 0.30f, new Vector3(0f, 0f, 0.18f), 1.15f);

            AttachClothPanel("SleeveDrape_R", rightShoulder, new Vector3(0.06f, -0.10f, -0.02f), Quaternion.Euler(0f, 90f, 0f), haoriClothMat, 5, 6, 0.24f, 0.34f, 0.18f, new Vector3(0f, 0f, 0.08f), 0.90f);
            AttachClothPanel("SleeveDrape_L", leftShoulder, new Vector3(-0.06f, -0.10f, -0.02f), Quaternion.Euler(0f, -90f, 0f), haoriClothMat, 5, 6, 0.24f, 0.34f, 0.18f, new Vector3(0f, 0f, 0.08f), 0.90f);

            AttachClothPanel("ObiRibbon_L", hips, new Vector3(-0.045f, 0.01f, 0.155f), Quaternion.Euler(0f, -8f, 0f), obiMat, 3, 7, 0.07f, 0.44f, 0.10f, new Vector3(0f, 0f, 0.08f), 1.25f);
            AttachClothPanel("ObiRibbon_R", hips, new Vector3(0.045f, 0.01f, 0.155f), Quaternion.Euler(0f, 8f, 0f), obiMat, 3, 7, 0.07f, 0.48f, 0.10f, new Vector3(0f, 0f, 0.08f), 1.25f);

            // 反りのある鞘（左腰）
            scabbardPivot = CreatePivot("Scabbard", hips, new Vector3(-0.18f, 0.02f, 0.03f));
            scabbardPivot.localRotation = Quaternion.Euler(26f, 10f, 8f);
            scabbardHolder = CreatePivot("ScabbardHolder", scabbardPivot, Vector3.zero);
            CreateMeshObject("CurvedSaya", scabbardHolder, SamuraiMeshBuilder.BuildCurvedScabbard(1.52f, 0.054f, 0.028f, 0.044f, 16, 12), scabbardMat, Vector3.zero, Quaternion.identity);
            CreateMeshObject("Koiguchi", scabbardHolder, SamuraiMeshBuilder.BuildTaperedTube(0.04f, new[]
            {
                new Vector3(0.020f, 0f, 0.032f), new Vector3(0.020f, 0f, 0.032f)
            }, 12, true, true), brassMat, new Vector3(0f, 0f, 0.01f), Quaternion.Euler(90f, 0f, 0f));

            // メイン長刀（反り・鎬・切っ先付き）
            mainSwordPivot = CreatePivot("MainSword", rightHand, new Vector3(0f, -0.04f, 0.03f));
            // 柄（つか）
            CreateMeshObject("Tsuka", mainSwordPivot, SamuraiMeshBuilder.BuildTaperedTube(0.32f, new[]
            {
                new Vector3(0.016f, 0f, 0.022f), new Vector3(0.015f, 0f, 0.020f), new Vector3(0.016f, 0f, 0.022f)
            }, 12, true, true), hiltMat, new Vector3(0f, 0f, 0.01f), Quaternion.Euler(-90f, 0f, 0f));
            // 鍔（つば）
            CreateMeshObject("Tsuba", mainSwordPivot, SamuraiMeshBuilder.BuildTaperedTube(0.012f, new[]
            {
                new Vector3(0.054f, 0f, 0.054f), new Vector3(0.054f, 0f, 0.054f)
            }, 24, true, true), brassMat, new Vector3(0f, 0f, 0.015f), Quaternion.Euler(90f, 0f, 0f));
            // 刀身ホルダー
            mainBladeHolder = CreatePivot("MainBladeHolder", mainSwordPivot, new Vector3(0f, 0f, 0.025f));
            CreateMeshObject("KatanaBlade", mainBladeHolder, SamuraiMeshBuilder.BuildCurvedKatanaBlade(1.48f, 0.042f, 0.011f, 0.042f, 18), bladeMat, Vector3.zero, Quaternion.identity);
            // 左手が2ボーンIKで掴む柄後端アンカー
            leftGripAnchor = CreatePivot("LeftGripAnchor", mainSwordPivot, new Vector3(0f, 0f, -0.21f));

            // 二刀流用オフハンド脇差
            offhandSwordPivot = CreatePivot("OffhandSword", leftHand, new Vector3(0f, -0.04f, 0.03f));
            CreateMeshObject("OffTsuka", offhandSwordPivot, SamuraiMeshBuilder.BuildTaperedTube(0.24f, new[]
            {
                new Vector3(0.014f, 0f, 0.019f), new Vector3(0.014f, 0f, 0.019f)
            }, 12, true, true), hiltMat, new Vector3(0f, 0f, 0.01f), Quaternion.Euler(-90f, 0f, 0f));
            CreateMeshObject("OffTsuba", offhandSwordPivot, SamuraiMeshBuilder.BuildTaperedTube(0.010f, new[]
            {
                new Vector3(0.044f, 0f, 0.044f), new Vector3(0.044f, 0f, 0.044f)
            }, 20, true, true), brassMat, new Vector3(0f, 0f, 0.012f), Quaternion.Euler(90f, 0f, 0f));
            CreateMeshObject("OffBlade", offhandSwordPivot, SamuraiMeshBuilder.BuildCurvedKatanaBlade(0.92f, 0.036f, 0.009f, 0.026f, 14), bladeMat, new Vector3(0f, 0f, 0.02f), Quaternion.identity);
            offhandSwordPivot.gameObject.SetActive(false);
        }

        private void BuildHair(Transform headRoot, Material hairMat, Material bandMat)
        {
            // 前面（顔窓）を開けた滑らかな髪キャップ（目・鼻を絶対に隠さない）
            CreateMeshObject("HairCap", headRoot, SamuraiMeshBuilder.BuildOpenFaceHairCap(36, 24), hairMat, Vector3.zero, Quaternion.identity);

            // 前髪（キャラシート準拠のレイヤー毛束・額〜眉上に自然に垂らす）
            float[] bangAngles = { -32f, -16f, -2f, 14f, 30f };
            float[] bangLens = { 0.125f, 0.105f, 0.095f, 0.110f, 0.125f };
            for (int i = 0; i < bangAngles.Length; i++)
            {
                var lockMesh = SamuraiMeshBuilder.BuildHairLock(bangLens[i], 0.038f, 0.020f, 0.058f, (i - 2) * 0.010f, 8, 8);
                CreateMeshObject($"Bang_{i}", headRoot, lockMesh, hairMat, new Vector3(Mathf.Sin(bangAngles[i] * Mathf.Deg2Rad) * 0.058f, 0.222f, 0.076f), Quaternion.Euler(34f, bangAngles[i], 0f));
            }

            // サイド髪（頬に沿って流れる鋭い毛束）
            var sideMeshL = SamuraiMeshBuilder.BuildHairLock(0.18f, 0.040f, 0.022f, 0.075f, -0.016f, 9, 8);
            var sideMeshR = SamuraiMeshBuilder.BuildHairLock(0.18f, 0.040f, 0.022f, 0.075f, 0.016f, 9, 8);
            CreateMeshObject("SideHairL", headRoot, sideMeshL, hairMat, new Vector3(-0.088f, 0.188f, 0.034f), Quaternion.Euler(56f, -18f, 0f));
            CreateMeshObject("SideHairR", headRoot, sideMeshR, hairMat, new Vector3(0.088f, 0.188f, 0.034f), Quaternion.Euler(56f, 18f, 0f));

            // 襟足の跳ね毛
            for (int i = -1; i <= 1; i++)
            {
                var napeMesh = SamuraiMeshBuilder.BuildHairLock(0.12f, 0.048f, 0.024f, 0.03f, i * 0.018f, 7, 6);
                CreateMeshObject($"NapeHair_{i}", headRoot, napeMesh, hairMat, new Vector3(i * 0.032f, 0.08f, -0.092f), Quaternion.Euler(58f, 180f + i * 20f, 0f));
            }

            // 高結びポニーテール（スプリングボーン付き）
            ponytailPivot = CreatePivot("PonytailRoot", headRoot, new Vector3(0f, 0.205f, -0.105f));
            ponytailPivot.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            CreateMeshObject("HairBand", ponytailPivot, SamuraiMeshBuilder.BuildTaperedTube(0.032f, new[]
            {
                new Vector3(0.036f, 0f, 0.036f), new Vector3(0.038f, 0f, 0.038f)
            }, 14, false, true), bandMat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f));

            // 広がる束状ポニーテール毛束
            for (int i = 0; i < 6; i++)
            {
                float yaw = (i - 2.5f) * 18f;
                float pitch = -12f + (i % 2) * 16f;
                float len = 0.20f + (i % 3) * 0.035f;
                var tailLock = SamuraiMeshBuilder.BuildHairLock(len, 0.056f, 0.032f, 0.075f, (i - 2.5f) * 0.015f, 9, 8);
                CreateMeshObject($"TailLock_{i}", ponytailPivot, tailLock, hairMat, new Vector3(0f, 0f, -0.01f), Quaternion.Euler(pitch, 180f + yaw, 0f));
            }

            var ptSpring = ponytailPivot.gameObject.AddComponent<PonytailSpring>();
            ptSpring.Initialize();
        }

        private void BuildFoot(string name, Transform kneeParent, Material tabiMat, Material strawMat, Material strapMat)
        {
            var footPivot = CreatePivot(name, kneeParent, new Vector3(0f, -0.43f, 0.02f));
            var tabiMesh = SamuraiMeshBuilder.BuildTaperedTube(0.20f, new[]
            {
                new Vector3(0.044f, 0f, 0.034f),
                new Vector3(0.048f, 0f, 0.038f),
                new Vector3(0.040f, 0f, 0.032f)
            }, 14, true, true);
            CreateMeshObject("TabiSock", footPivot, tabiMesh, tabiMat, new Vector3(0f, 0.01f, -0.06f), Quaternion.Euler(90f, 0f, 0f));
            var sole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sole.name = "WarajiSole";
            Destroy(sole.GetComponent<Collider>());
            sole.transform.SetParent(footPivot, false);
            sole.transform.localPosition = new Vector3(0f, -0.018f, 0.038f);
            sole.transform.localScale = new Vector3(0.095f, 0.022f, 0.22f);
            sole.GetComponent<Renderer>().sharedMaterial = strawMat;
            var strap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strap.name = "WarajiStrap";
            Destroy(strap.GetComponent<Collider>());
            strap.transform.SetParent(footPivot, false);
            strap.transform.localPosition = new Vector3(0f, 0.026f, 0.04f);
            strap.transform.localScale = new Vector3(0.096f, 0.016f, 0.022f);
            strap.GetComponent<Renderer>().sharedMaterial = strapMat;
        }

        private void AttachClothPanel(
            string name,
            Transform parentAnchor,
            Vector3 localPos,
            Quaternion localRot,
            Material mat,
            int cols,
            int rows,
            float width,
            float height,
            float flare,
            Vector3 outwardBias,
            float windMul)
        {
            var anchor = CreatePivot($"{name}_Anchor", parentAnchor, localPos);
            anchor.localRotation = localRot;

            var clothObj = new GameObject(name);
            clothObj.transform.SetParent(transform, false);
            var sim = clothObj.AddComponent<ClothMeshSimulator>();
            sim.Initialize(anchor, mat, cols, rows, width, height, flare, outwardBias, windMul);
            sim.SetColliders(hips, 0.205f, leftHip, rightHip, 0.172f, leftKnee, rightKnee);
        }

        private void BuildParticleSystems()
        {
            smokeTex = SamuraiTextures.CreateWispySmokeTexture();
            bloodTex = SamuraiTextures.CreateBloodDropTexture();
            sparkTex = SamuraiTextures.CreateSparkStreakTexture();

            // 1. 白い吐息（カスタム透過シェーダー SamuraiAction/SoftSmoke＋多層ノイズ煙テクスチャで立方体を根絶）
            Shader smokeShader = Shader.Find("SamuraiAction/SoftSmoke");
            if (smokeShader == null) smokeShader = Shader.Find("Sprites/Default");
            var smokeMat = new Material(smokeShader);
            smokeMat.mainTexture = smokeTex;
            if (smokeMat.HasProperty("_MainTex")) smokeMat.SetTexture("_MainTex", smokeTex);
            if (smokeMat.HasProperty("_TintColor")) smokeMat.SetColor("_TintColor", new Color(0.94f, 0.96f, 1.0f, 1.0f));
            if (smokeMat.HasProperty("_AlphaBoost")) smokeMat.SetFloat("_AlphaBoost", 0.90f);

            var breathGo = new GameObject("WhiteBreathSmokeFX");
            breathGo.transform.SetParent(mouthAnchor, false);
            breathParticles = breathGo.AddComponent<ParticleSystem>();
            var main = breathParticles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.95f, 0.97f, 1.0f, 0.22f);
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 28;
            var em = breathParticles.emission; em.rateOverTime = 0f;
            var sh = breathParticles.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16f; sh.radius = 0.018f;
            var rotLife = breathParticles.rotationOverLifetime;
            rotLife.enabled = true;
            rotLife.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            var sizeLife = breathParticles.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.45f, 1.15f), new Keyframe(1f, 1.85f)));
            var colLife = breathParticles.colorOverLifetime;
            colLife.enabled = true;
            Gradient sGrad = new Gradient();
            sGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.90f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.50f, 0.22f), new GradientAlphaKey(0.18f, 0.65f), new GradientAlphaKey(0f, 1f) });
            colLife.color = sGrad;
            var bRend = breathGo.GetComponent<ParticleSystemRenderer>();
            bRend.sharedMaterial = smokeMat;
            bRend.renderMode = ParticleSystemRenderMode.Billboard;

            // 2. 弾き・ガード時の伸張火花（Additive発光＋Stretched Billboard）
            Shader sparkShader = Shader.Find("SamuraiAction/Spark");
            if (sparkShader == null) sparkShader = Shader.Find("Sprites/Default");
            var sparkMat = new Material(sparkShader);
            sparkMat.mainTexture = sparkTex;
            if (sparkMat.HasProperty("_MainTex")) sparkMat.SetTexture("_MainTex", sparkTex);
            if (sparkMat.HasProperty("_TintColor")) sparkMat.SetColor("_TintColor", new Color(1.0f, 0.84f, 0.36f, 1.0f));
            if (sparkMat.HasProperty("_Intensity")) sparkMat.SetFloat("_Intensity", 3.2f);

            var sparkGo = new GameObject("MetalClashSparkFX");
            sparkGo.transform.SetParent(transform, false);
            clashSparkParticles = sparkGo.AddComponent<ParticleSystem>();
            var sm = clashSparkParticles.main;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(4.8f, 10.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.068f);
            sm.gravityModifier = 0.72f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = clashSparkParticles.emission; sem.rateOverTime = 0f;
            var ssh = clashSparkParticles.shape; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.04f;
            var sCol = clashSparkParticles.colorOverLifetime;
            sCol.enabled = true;
            Gradient spGrad = new Gradient();
            spGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.96f, 0.78f), 0f), new GradientColorKey(new Color(1f, 0.56f, 0.14f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            sCol.color = spGrad;
            var spRend = sparkGo.GetComponent<ParticleSystemRenderer>();
            spRend.sharedMaterial = sparkMat;
            spRend.renderMode = ParticleSystemRenderMode.Stretch;
            spRend.velocityScale = 0.065f;
            spRend.lengthScale = 2.6f;

            // 3. 被弾時の血飛沫（控えめだが鋭い深紅の飛沫）
            var bloodMat = new Material(smokeShader);
            bloodMat.mainTexture = bloodTex;
            if (bloodMat.HasProperty("_MainTex")) bloodMat.SetTexture("_MainTex", bloodTex);
            if (bloodMat.HasProperty("_TintColor")) bloodMat.SetColor("_TintColor", new Color(0.55f, 0.03f, 0.04f, 0.95f));
            if (bloodMat.HasProperty("_AlphaBoost")) bloodMat.SetFloat("_AlphaBoost", 1.15f);

            var bloodGo = new GameObject("BloodSplatterFX");
            bloodGo.transform.SetParent(transform, false);
            bloodParticles = bloodGo.AddComponent<ParticleSystem>();
            var bm = bloodParticles.main;
            bm.loop = false;
            bm.playOnAwake = false;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.8f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.038f, 0.095f);
            bm.gravityModifier = 1.25f;
            bm.simulationSpace = ParticleSystemSimulationSpace.World;
            var bem = bloodParticles.emission; bem.rateOverTime = 0f;
            var bsh = bloodParticles.shape; bsh.shapeType = ParticleSystemShapeType.Cone; bsh.angle = 32f; bsh.radius = 0.06f;
            var bCol = bloodParticles.colorOverLifetime;
            bCol.enabled = true;
            Gradient blGrad = new Gradient();
            blGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.75f, 0.05f, 0.06f), 0f), new GradientColorKey(new Color(0.32f, 0.01f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.65f), new GradientAlphaKey(0f, 1f) });
            bCol.color = blGrad;
            var blRend = bloodGo.GetComponent<ParticleSystemRenderer>();
            blRend.sharedMaterial = bloodMat;
            blRend.renderMode = ParticleSystemRenderMode.Stretch;
            blRend.velocityScale = 0.042f;
            blRend.lengthScale = 1.6f;
        }

        private void ApplyWeaponAppearance(WeaponData weapon)
        {
            if (weapon == null) return;

            if (bladeMat != null && bladeMat.HasProperty("_BaseColor")) bladeMat.SetColor("_BaseColor", weapon.bladeTint);
            if (hiltMat != null && hiltMat.HasProperty("_BaseColor")) hiltMat.SetColor("_BaseColor", weapon.hiltColor);
            if (scabbardMat != null && scabbardMat.HasProperty("_BaseColor")) scabbardMat.SetColor("_BaseColor", weapon.scabbardColor);

            if (offhandSwordPivot != null)
            {
                offhandSwordPivot.gameObject.SetActive(weapon.hasOffhandBlade);
            }

            float lengthScale = weapon.weaponType == WeaponType.OneHanded ? 1.22f :
                                weapon.weaponType == WeaponType.IaiKatana ? 1.14f :
                                weapon.weaponType == WeaponType.DualBlades ? 0.86f : 1.0f;

            if (mainBladeHolder != null) mainBladeHolder.localScale = new Vector3(1f, 1f, lengthScale);
            if (scabbardHolder != null) scabbardHolder.localScale = new Vector3(1f, 1f, lengthScale);
        }

        private void HandleCombatFeedback(CombatResultType type, Vector3 hitPoint, string callout, FighterController target)
        {
            Vector3 awayDir = target != null ? (target.transform.position - transform.position).normalized : transform.forward;
            awayDir.y = 0.25f;

            // 弾き・ガード時の火花
            if (clashSparkParticles != null)
            {
                clashSparkParticles.transform.position = hitPoint;
                if (type == CombatResultType.SlashDeflect)
                {
                    clashSparkParticles.Emit(24);
                }
                else if (type == CombatResultType.Blocked)
                {
                    clashSparkParticles.Emit(14);
                }
                else if (type == CombatResultType.ThrustChipBlock)
                {
                    clashSparkParticles.Emit(10);
                }
                else if (type == CombatResultType.GuardBreak)
                {
                    clashSparkParticles.Emit(22);
                }
            }

            // 被弾時の血飛沫
            if (bloodParticles != null)
            {
                bloodParticles.transform.position = hitPoint;
                bloodParticles.transform.rotation = Quaternion.LookRotation(awayDir);
                if (type == CombatResultType.IaiCounterHit)
                {
                    bloodParticles.Emit(22);
                }
                else if (type == CombatResultType.CleanHit || type == CombatResultType.IaiWrongDirection)
                {
                    bloodParticles.Emit(12);
                }
                else if (type == CombatResultType.ThrustChipBlock)
                {
                    bloodParticles.Emit(6);
                }
                else if (type == CombatResultType.KickGuardPierce)
                {
                    bloodParticles.Emit(3);
                }
            }
        }

        private void Update()
        {
            if (fighter == null || visualRoot == null) return;
            float dt = Time.deltaTime;

            UpdateBreathFX(dt);
            UpdatePoseAnimation(dt);
            UpdateHitFlash(dt);
        }

        private void LateUpdate()
        {
            // 解剖学的整合性：両手持ちの構え・斬撃・ガード時は2ボーンIKで左手を常に柄へ吸着させる
            if (fighter == null || leftShoulder == null || leftElbow == null || leftHand == null || leftGripAnchor == null) return;
            if (fighter.State == FighterState.Dead) return;

            bool shouldTwoHand = !fighter.IsSheathed &&
                                 fighter.State != FighterState.IaiStance &&
                                 fighter.State != FighterState.IaiDodge &&
                                 fighter.State != FighterState.Jujutsu &&
                                 fighter.State != FighterState.Sheathing &&
                                 fighter.State != FighterState.GuardBroken &&
                                 (fighter.CurrentWeapon == null || (!fighter.CurrentWeapon.hasOffhandBlade && !fighter.CurrentWeapon.allowsJujutsu));

            float targetWeight = shouldTwoHand ? 1f : 0f;
            twoHandIKWeight = Mathf.Lerp(twoHandIKWeight, targetWeight, 14f * Time.deltaTime);

            if (twoHandIKWeight > 0.02f)
            {
                // 肘は体の外側・斜め下へ自然に向けるポール
                Vector3 pole = chest.position - transform.right * 0.48f - Vector3.up * 0.25f + transform.forward * 0.10f;
                TwoBoneIK.Solve(leftShoulder, leftElbow, leftHand, leftGripAnchor.position, pole, twoHandIKWeight);
            }
        }

        private void UpdateBreathFX(float dt)
        {
            if (breathParticles == null) return;
            float fatigue = fighter.Stamina.Fatigue;

            if (fatigue < 0.45f || fighter.State == FighterState.Dead) return;

            float intensity = Mathf.InverseLerp(0.45f, 0.98f, fatigue);
            var main = breathParticles.main;
            float alpha = Mathf.Lerp(0.08f, 0.28f, intensity);
            main.startColor = new Color(0.95f, 0.97f, 1.0f, alpha);
            main.startSize = new ParticleSystem.MinMaxCurve(
                Mathf.Lerp(0.07f, 0.11f, intensity),
                Mathf.Lerp(0.11f, 0.19f, intensity)
            );

            float interval = Mathf.Lerp(1.85f, 0.65f, intensity);
            breathBurstTimer -= dt;
            if (breathBurstTimer <= 0f)
            {
                breathBurstTimer = interval;
                breathParticles.Emit(Mathf.RoundToInt(Mathf.Lerp(1f, 3f, intensity)));
            }
        }

        private void UpdatePoseAnimation(float dt)
        {
            if (fighter.State == FighterState.Dead)
            {
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(-84f, 0f, 14f), 5f * dt);
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, new Vector3(0f, 0.15f, -0.35f), 5f * dt);
                return;
            }

            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.identity, 10f * dt);
            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, Vector3.zero, 10f * dt);

            Vector3 localVel = transform.InverseTransformDirection(fighter.MoveInput);
            float moveMag = fighter.MoveInput.magnitude;
            if (moveMag > 0.05f && (fighter.State == FighterState.Moving || fighter.State == FighterState.Sheathed || fighter.State == FighterState.Guarding))
            {
                walkCycle += dt * (fighter.IsDashing ? 11.2f : 6.4f);
            }
            else
            {
                walkCycle = Mathf.Lerp(walkCycle, 0f, 8f * dt);
            }

            float stride = moveMag > 0.05f ? (fighter.IsDashing ? 26f : 15f) : 0f;
            float fwdSign = localVel.z >= -0.05f ? 1f : -1f;
            float swingL = Mathf.Sin(walkCycle) * stride * fwdSign;
            float swingR = -swingL;

            // 低い自然体の武士立ち（正眼・中段の構え）
            float targetHipsY = 0.89f;
            Vector3 targetHipsRot = new Vector3(4f, -14f, 0f);
            Vector3 targetSpineRot = new Vector3(8f, 10f, 0f);
            Vector3 targetChestRot = new Vector3(4f, 6f, 0f);
            Vector3 targetHeadRot = new Vector3(-11f, -2f, 0f);

            Vector3 targetRShoulder = new Vector3(-36f, -20f, 8f);
            Vector3 targetRElbow = new Vector3(-42f, 0f, 0f);
            Vector3 targetLShoulder = new Vector3(-38f, 22f, -10f);
            Vector3 targetLElbow = new Vector3(-48f, 0f, 0f);
            Vector3 targetSword = new Vector3(26f, -12f, 0f);

            // 解剖学的：膝は後ろ方向(+X)にのみ曲がる
            Vector3 targetLHip = new Vector3(-14f + swingL, 0f, -3f);
            Vector3 targetLKnee = new Vector3(Mathf.Clamp(22f + Mathf.Max(0f, -swingL * 0.7f), 4f, 95f), 0f, 0f);
            Vector3 targetRHip = new Vector3(10f + swingR, 0f, 3f);
            Vector3 targetRKnee = new Vector3(Mathf.Clamp(16f + Mathf.Max(0f, -swingR * 0.7f), 4f, 95f), 0f, 0f);

            if (fighter.CurrentWeapon != null && fighter.CurrentWeapon.allowsJujutsu)
            {
                targetLShoulder = new Vector3(-48f, 12f, -14f);
                targetLElbow = new Vector3(-56f, 0f, 0f);
            }

            bool showDrawnBlade = !fighter.IsSheathed && fighter.State != FighterState.IaiStance && fighter.State != FighterState.IaiDodge;
            if (mainSwordPivot != null) mainSwordPivot.gameObject.SetActive(showDrawnBlade);

            switch (fighter.State)
            {
                case FighterState.Sheathed:
                    targetHipsY = 0.91f;
                    targetHipsRot = new Vector3(2f, -6f, 0f);
                    targetSpineRot = new Vector3(6f, 4f, 0f);
                    targetRShoulder = new Vector3(6f, 8f, 12f);
                    targetRElbow = new Vector3(-14f, 0f, 0f);
                    targetLShoulder = new Vector3(-22f, -26f, -10f);
                    targetLElbow = new Vector3(-68f, 0f, 0f);
                    break;

                case FighterState.Sheathing:
                    targetSpineRot = new Vector3(10f, -22f, 0f);
                    targetRShoulder = new Vector3(-44f, -48f, 18f);
                    targetRElbow = new Vector3(-42f, 0f, 0f);
                    targetLShoulder = new Vector3(-24f, -26f, -8f);
                    targetLElbow = new Vector3(-64f, 0f, 0f);
                    targetSword = new Vector3(-42f, -35f, 0f);
                    break;

                case FighterState.IaiStance:
                    targetHipsY = 0.72f;
                    targetHipsRot = new Vector3(8f, -34f, 0f);
                    targetSpineRot = new Vector3(22f, -16f, 0f);
                    targetHeadRot = new Vector3(-24f, 36f, 0f);
                    targetRShoulder = new Vector3(-12f, -42f, 18f);
                    targetRElbow = new Vector3(-78f, 0f, 0f);
                    targetLShoulder = new Vector3(-18f, -32f, -12f);
                    targetLElbow = new Vector3(-84f, 0f, 0f);
                    targetLHip = new Vector3(-34f, 0f, -5f);
                    targetLKnee = new Vector3(54f, 0f, 0f);
                    targetRHip = new Vector3(22f, 0f, 5f);
                    targetRKnee = new Vector3(42f, 0f, 0f);
                    break;

                case FighterState.IaiDodge:
                    float tilt = fighter.IaiDodgeDirection == SlashDirection.Left ? -26f :
                                 fighter.IaiDodgeDirection == SlashDirection.Right ? 26f : 0f;
                    float back = fighter.IaiDodgeDirection == SlashDirection.Overhead ? -22f : 12f;
                    targetHipsY = 0.76f;
                    targetSpineRot = new Vector3(back, 0f, tilt);
                    break;

                case FighterState.Guarding:
                    targetHipsY = 0.85f;
                    targetHipsRot = new Vector3(6f, -16f, 0f);
                    targetSpineRot = new Vector3(10f, 10f, 0f);
                    targetRShoulder = new Vector3(-64f, -34f, 20f);
                    targetRElbow = new Vector3(-64f, 0f, 0f);
                    targetLShoulder = fighter.CurrentWeapon.hasOffhandBlade
                        ? new Vector3(-62f, 38f, -18f)
                        : new Vector3(-56f, 26f, -14f);
                    targetLElbow = new Vector3(-62f, 0f, 0f);
                    targetSword = new Vector3(18f, -12f, 76f);
                    break;

                case FighterState.Kicking:
                    float kRatio = fighter.StateTimer / Mathf.Max(0.1f, fighter.CurrentAttack.TotalDuration);
                    float kickLift = kRatio < 0.50f ? Mathf.Lerp(0f, -84f, kRatio / 0.50f) : Mathf.Lerp(-84f, 0f, (kRatio - 0.50f) / 0.50f);
                    targetSpineRot = new Vector3(-14f, 12f, 0f);
                    targetRHip = new Vector3(kickLift, 0f, 2f);
                    targetRKnee = new Vector3(kRatio < 0.32f ? 52f : 6f, 0f, 0f);
                    break;

                case FighterState.Jujutsu:
                    targetHipsY = 0.80f;
                    targetSpineRot = new Vector3(22f, 26f, 0f);
                    targetLShoulder = new Vector3(-86f, 12f, -8f);
                    targetLElbow = new Vector3(-12f, 0f, 0f);
                    targetRShoulder = new Vector3(-42f, 24f, 10f);
                    break;

                case FighterState.Attacking:
                case FighterState.IaiCounter:
                    ApplyAnatomicalAttackPose(ref targetHipsY, ref targetHipsRot, ref targetSpineRot, ref targetChestRot,
                        ref targetRShoulder, ref targetRElbow, ref targetLShoulder, ref targetLElbow, ref targetSword);
                    break;

                case FighterState.HitStun:
                    targetSpineRot = new Vector3(-18f, -12f, 6f);
                    targetHeadRot = new Vector3(-10f, 8f, 0f);
                    break;

                case FighterState.GuardBroken:
                    targetHipsY = 0.82f;
                    targetSpineRot = new Vector3(22f, 16f, -8f);
                    targetRShoulder = new Vector3(22f, 24f, 40f);
                    targetLShoulder = new Vector3(20f, -20f, -34f);
                    break;
            }

            float spd = (fighter.State == FighterState.Attacking || fighter.State == FighterState.IaiCounter) ? 24f : 12f;

            hips.localPosition = Vector3.Lerp(hips.localPosition, new Vector3(0f, targetHipsY, 0f), spd * dt);
            hips.localRotation = Quaternion.Slerp(hips.localRotation, Quaternion.Euler(targetHipsRot), spd * dt);
            spine.localRotation = Quaternion.Slerp(spine.localRotation, Quaternion.Euler(targetSpineRot), spd * dt);
            chest.localRotation = Quaternion.Slerp(chest.localRotation, Quaternion.Euler(targetChestRot), spd * dt);
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(targetHeadRot), spd * dt);

            rightShoulder.localRotation = Quaternion.Slerp(rightShoulder.localRotation, Quaternion.Euler(targetRShoulder), spd * dt);
            rightElbow.localRotation = Quaternion.Slerp(rightElbow.localRotation, Quaternion.Euler(targetRElbow), spd * dt);
            leftShoulder.localRotation = Quaternion.Slerp(leftShoulder.localRotation, Quaternion.Euler(targetLShoulder), spd * dt);
            leftElbow.localRotation = Quaternion.Slerp(leftElbow.localRotation, Quaternion.Euler(targetLElbow), spd * dt);
            mainSwordPivot.localRotation = Quaternion.Slerp(mainSwordPivot.localRotation, Quaternion.Euler(targetSword), spd * dt);

            leftHip.localRotation = Quaternion.Slerp(leftHip.localRotation, Quaternion.Euler(targetLHip), spd * dt);
            leftKnee.localRotation = Quaternion.Slerp(leftKnee.localRotation, Quaternion.Euler(targetLKnee), spd * dt);
            rightHip.localRotation = Quaternion.Slerp(rightHip.localRotation, Quaternion.Euler(targetRHip), spd * dt);
            rightKnee.localRotation = Quaternion.Slerp(rightKnee.localRotation, Quaternion.Euler(targetRKnee), spd * dt);
        }

        private void ApplyAnatomicalAttackPose(ref float hipsY, ref Vector3 hipsRot, ref Vector3 spineRot, ref Vector3 chestRot,
            ref Vector3 rSh, ref Vector3 rEl, ref Vector3 lSh, ref Vector3 lEl, ref Vector3 swordRot)
        {
            AttackDefinition atk = fighter.CurrentAttack;
            float t = fighter.StateTimer;
            bool isWindup = t < atk.windup;
            bool isActive = t >= atk.windup && t <= atk.windup + atk.active;
            float phase = isWindup ? Mathf.Clamp01(t / Mathf.Max(0.01f, atk.windup)) :
                          isActive ? Mathf.Clamp01((t - atk.windup) / Mathf.Max(0.01f, atk.active)) :
                          Mathf.Clamp01((t - atk.windup - atk.active) / Mathf.Max(0.01f, atk.recovery));

            // 斬撃は振り出し鋭く・振り抜き後に重く減速
            float eased = isActive ? (1f - Mathf.Pow(1f - phase, 2.5f)) : phase;
            hipsY = 0.81f;

            switch (atk.direction)
            {
                case SlashDirection.Right:
                    if (isWindup)
                    {
                        hipsRot = new Vector3(6f, 20f, 0f);
                        spineRot = new Vector3(8f, 24f, 0f);
                        chestRot = new Vector3(4f, 16f, 0f);
                        rSh = new Vector3(-58f, 52f, -18f);
                        rEl = new Vector3(-56f, 0f, 0f);
                        swordRot = new Vector3(24f, 18f, -84f);
                    }
                    else if (isActive)
                    {
                        // 腰→背骨→胸→腕の順にひねりが伝播
                        float hipYaw = Mathf.Lerp(22f, -20f, eased);
                        float armYaw = Mathf.Lerp(52f, -58f, eased);
                        hipsRot = new Vector3(8f, hipYaw, 0f);
                        spineRot = new Vector3(12f, hipYaw * 1.15f, 0f);
                        chestRot = new Vector3(6f, hipYaw * 0.7f, 0f);
                        rSh = new Vector3(-52f, armYaw, -8f);
                        rEl = new Vector3(-18f, 0f, 0f);
                        swordRot = new Vector3(14f, -8f, -84f);
                    }
                    else
                    {
                        hipsRot = new Vector3(8f, -20f, 0f);
                        spineRot = new Vector3(10f, -22f, 0f);
                        rSh = new Vector3(-36f, -44f, 16f);
                        rEl = new Vector3(-32f, 0f, 0f);
                        swordRot = new Vector3(10f, -14f, -70f);
                    }
                    break;

                case SlashDirection.Left:
                    if (isWindup)
                    {
                        hipsRot = new Vector3(6f, -22f, 0f);
                        spineRot = new Vector3(8f, -26f, 0f);
                        chestRot = new Vector3(4f, -16f, 0f);
                        rSh = new Vector3(-56f, -52f, 20f);
                        rEl = new Vector3(-58f, 0f, 0f);
                        swordRot = new Vector3(24f, -18f, 84f);
                    }
                    else if (isActive)
                    {
                        float hipYaw = Mathf.Lerp(-22f, 20f, eased);
                        float armYaw = Mathf.Lerp(-54f, 56f, eased);
                        hipsRot = new Vector3(8f, hipYaw, 0f);
                        spineRot = new Vector3(12f, hipYaw * 1.15f, 0f);
                        chestRot = new Vector3(6f, hipYaw * 0.7f, 0f);
                        rSh = new Vector3(-52f, armYaw, 8f);
                        rEl = new Vector3(-18f, 0f, 0f);
                        swordRot = new Vector3(14f, 8f, 84f);
                    }
                    else
                    {
                        hipsRot = new Vector3(8f, 20f, 0f);
                        spineRot = new Vector3(10f, 22f, 0f);
                        rSh = new Vector3(-36f, 44f, -16f);
                        rEl = new Vector3(-32f, 0f, 0f);
                        swordRot = new Vector3(10f, 14f, 70f);
                    }
                    break;

                case SlashDirection.Overhead:
                    if (isWindup)
                    {
                        hipsRot = new Vector3(-4f, -8f, 0f);
                        spineRot = new Vector3(-12f, 4f, 0f);
                        rSh = new Vector3(-148f, -6f, 8f);
                        rEl = new Vector3(-46f, 0f, 0f);
                        swordRot = new Vector3(-18f, 0f, 0f);
                    }
                    else if (isActive)
                    {
                        float pitch = Mathf.Lerp(-142f, -24f, eased);
                        hipsRot = new Vector3(Mathf.Lerp(-4f, 16f, eased), 0f, 0f);
                        spineRot = new Vector3(Mathf.Lerp(-10f, 26f, eased), 0f, 0f);
                        rSh = new Vector3(pitch, -6f, 4f);
                        rEl = new Vector3(-14f, 0f, 0f);
                        swordRot = new Vector3(28f, 0f, 0f);
                    }
                    else
                    {
                        hipsY = 0.78f;
                        spineRot = new Vector3(22f, 0f, 0f);
                        rSh = new Vector3(-24f, -6f, 0f);
                        rEl = new Vector3(-22f, 0f, 0f);
                        swordRot = new Vector3(16f, 0f, 0f);
                    }
                    break;

                case SlashDirection.Thrust:
                    if (isWindup)
                    {
                        hipsRot = new Vector3(6f, 20f, 0f);
                        spineRot = new Vector3(8f, 16f, 0f);
                        rSh = new Vector3(-16f, 16f, 16f);
                        rEl = new Vector3(-82f, 0f, 0f);
                        swordRot = new Vector3(62f, -8f, 0f);
                    }
                    else if (isActive)
                    {
                        hipsY = 0.79f;
                        hipsRot = new Vector3(12f, -10f, 0f);
                        spineRot = new Vector3(20f, -12f, 0f);
                        rSh = new Vector3(-84f, -8f, 0f);
                        rEl = new Vector3(-8f, 0f, 0f);
                        swordRot = new Vector3(82f, 0f, 0f);
                    }
                    else
                    {
                        spineRot = new Vector3(12f, -6f, 0f);
                        rSh = new Vector3(-40f, -4f, 0f);
                        rEl = new Vector3(-34f, 0f, 0f);
                    }
                    break;
            }
        }

        private void UpdateHitFlash(float dt)
        {
            if (haoriMat == null || haoriClothMat == null) return;
            if (fighter.State == FighterState.HitStun && hitFlashTimer <= 0f)
            {
                hitFlashTimer = 0.10f;
            }

            Color col = baseHaoriColor;
            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= dt;
                col = Color.Lerp(baseHaoriColor, new Color(0.85f, 0.78f, 0.78f), Mathf.Clamp01(hitFlashTimer / 0.10f));
            }
            if (haoriMat.HasProperty("_BaseColor")) haoriMat.SetColor("_BaseColor", col);
            if (haoriClothMat.HasProperty("_BaseColor")) haoriClothMat.SetColor("_BaseColor", col);
        }

        private Transform CreatePivot(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }
    }
}
