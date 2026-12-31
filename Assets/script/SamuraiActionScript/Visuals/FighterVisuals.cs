using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// 侍の3Dシルエット、抜刀・納刀、二刀流・片手持ち表示、攻撃モーション、
    /// スタミナ低下時の「口から出る白い息」、斬撃方向テレグラフ、火花エフェクトを統括する。
    /// </summary>
    [RequireComponent(typeof(FighterController))]
    public class FighterVisuals : MonoBehaviour
    {
        [SerializeField] private bool isPlayerVisual = true;
        [SerializeField] private Color armorColor = new Color(0.14f, 0.19f, 0.30f);
        [SerializeField] private Color accentColor = new Color(0.75f, 0.78f, 0.82f);
        [SerializeField] private Color clothColor = new Color(0.08f, 0.09f, 0.12f);

        private FighterController fighter;

        private Transform visualRoot;
        private Transform torso;
        private Transform head;
        private Transform rightShoulder;
        private Transform leftShoulder;
        private Transform rightLeg;
        private Transform leftLeg;
        private Transform mainSwordPivot;
        private Transform mainBladeMesh;
        private Transform offhandSwordPivot;
        private Transform scabbardPivot;
        private Transform mouthAnchor;
        private Transform telegraphBar;
        private Renderer telegraphRenderer;
        private Renderer bodyFlashRenderer;

        private ParticleSystem breathParticles;
        private ParticleSystem sparkParticles;
        private float breathBurstTimer = 0f;
        private float walkCycle = 0f;
        private float hitFlashTimer = 0f;
        private Color baseArmorColor;
        private Material armorMat;
        private Material bladeMat;
        private Material hiltMat;
        private Material scabbardMat;
        private Material telegraphMat;
        private Texture2D softCircleTex;

        private void Awake()
        {
            fighter = GetComponent<FighterController>();
            baseArmorColor = armorColor;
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
            if (softCircleTex != null) Destroy(softCircleTex);
        }

        public void ConfigureColors(bool isPlayer, Color armor, Color accent, Color cloth)
        {
            isPlayerVisual = isPlayer;
            armorColor = armor;
            baseArmorColor = armor;
            accentColor = accent;
            clothColor = cloth;
        }

        private Shader FindLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null) return s;
            s = Shader.Find("Standard");
            return s != null ? s : Shader.Find("Sprites/Default");
        }

        private Shader FindParticleShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s != null) return s;
            return Shader.Find("Sprites/Default");
        }

        private Material CreateLitMat(Color color, float metallic = 0.2f, float smoothness = 0.35f)
        {
            var mat = new Material(FindLitShader());
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private void BuildRigIfNeeded()
        {
            Transform existing = transform.Find("VisualRig");
            if (existing != null) Destroy(existing.gameObject);

            visualRoot = new GameObject("VisualRig").transform;
            visualRoot.SetParent(transform, false);

            armorMat = CreateLitMat(armorColor, 0.35f, 0.42f);
            var clothMat = CreateLitMat(clothColor, 0.05f, 0.20f);
            var accentMat = CreateLitMat(accentColor, 0.72f, 0.65f);
            var skinMat = CreateLitMat(new Color(0.76f, 0.62f, 0.50f), 0.02f, 0.22f);
            bladeMat = CreateLitMat(new Color(0.88f, 0.90f, 0.95f), 0.92f, 0.88f);
            hiltMat = CreateLitMat(new Color(0.16f, 0.13f, 0.12f), 0.10f, 0.28f);
            scabbardMat = CreateLitMat(new Color(0.10f, 0.08f, 0.08f), 0.25f, 0.65f);

            // 下半身（袴）
            var waist = CreatePart("WaistHakama", visualRoot, PrimitiveType.Cylinder, new Vector3(0f, 0.76f, 0f), new Vector3(0.46f, 0.22f, 0.34f), clothMat);
            // 足
            leftLeg = CreatePivot("LeftLeg", visualRoot, new Vector3(-0.15f, 0.62f, 0f));
            CreatePart("LeftLegMesh", leftLeg, PrimitiveType.Capsule, new Vector3(0f, -0.31f, 0f), new Vector3(0.18f, 0.32f, 0.19f), clothMat);
            CreatePart("LeftGreave", leftLeg, PrimitiveType.Cube, new Vector3(0f, -0.45f, 0.04f), new Vector3(0.16f, 0.28f, 0.16f), armorMat);

            rightLeg = CreatePivot("RightLeg", visualRoot, new Vector3(0.15f, 0.62f, 0f));
            CreatePart("RightLegMesh", rightLeg, PrimitiveType.Capsule, new Vector3(0f, -0.31f, 0f), new Vector3(0.18f, 0.32f, 0.19f), clothMat);
            CreatePart("RightGreave", rightLeg, PrimitiveType.Cube, new Vector3(0f, -0.45f, 0.04f), new Vector3(0.16f, 0.28f, 0.16f), armorMat);

            // 胴（鎧）
            torso = CreatePivot("Torso", visualRoot, new Vector3(0f, 0.92f, 0f));
            var chest = CreatePart("DoArmor", torso, PrimitiveType.Cube, new Vector3(0f, 0.26f, 0f), new Vector3(0.48f, 0.56f, 0.30f), armorMat);
            bodyFlashRenderer = chest.GetComponent<Renderer>();
            CreatePart("Obi", torso, PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.46f, 0.14f, 0.32f), accentMat);

            // 大袖（肩鎧）
            rightShoulder = CreatePivot("RightShoulder", torso, new Vector3(0.32f, 0.44f, 0f));
            CreatePart("RightSode", rightShoulder, PrimitiveType.Cube, new Vector3(0.06f, -0.04f, 0f), new Vector3(0.16f, 0.26f, 0.26f), armorMat);
            CreatePart("RightArm", rightShoulder, PrimitiveType.Capsule, new Vector3(0.05f, -0.26f, 0.06f), new Vector3(0.13f, 0.26f, 0.13f), clothMat);

            leftShoulder = CreatePivot("LeftShoulder", torso, new Vector3(-0.32f, 0.44f, 0f));
            CreatePart("LeftSode", leftShoulder, PrimitiveType.Cube, new Vector3(-0.06f, -0.04f, 0f), new Vector3(0.16f, 0.26f, 0.26f), armorMat);
            CreatePart("LeftArm", leftShoulder, PrimitiveType.Capsule, new Vector3(-0.05f, -0.26f, 0.06f), new Vector3(0.13f, 0.26f, 0.13f), clothMat);

            // 頭＋兜/浪人笠
            head = CreatePivot("Head", torso, new Vector3(0f, 0.62f, 0f));
            CreatePart("HeadMesh", head, PrimitiveType.Sphere, new Vector3(0f, 0.12f, 0f), new Vector3(0.26f, 0.28f, 0.26f), skinMat);

            if (isPlayerVisual)
            {
                // プレイヤー：浪人笠風の鋭いシルエット
                CreatePart("KasaBrim", head, PrimitiveType.Cylinder, new Vector3(0f, 0.24f, 0f), new Vector3(0.68f, 0.035f, 0.68f), clothMat);
                CreatePart("KasaCrown", head, PrimitiveType.Cylinder, new Vector3(0f, 0.29f, 0f), new Vector3(0.32f, 0.055f, 0.32f), accentMat);
            }
            else
            {
                // 敵：威圧感のある兜＋前立（角）
                CreatePart("KabutoDome", head, PrimitiveType.Sphere, new Vector3(0f, 0.20f, -0.02f), new Vector3(0.32f, 0.22f, 0.34f), armorMat);
                CreatePart("KabutoShikoro", head, PrimitiveType.Cube, new Vector3(0f, 0.11f, -0.10f), new Vector3(0.42f, 0.16f, 0.18f), armorMat);
                var leftHorn = CreatePart("HornL", head, PrimitiveType.Cube, new Vector3(-0.11f, 0.34f, 0.14f), new Vector3(0.04f, 0.26f, 0.03f), accentMat);
                leftHorn.transform.localRotation = Quaternion.Euler(14f, 0f, 24f);
                var rightHorn = CreatePart("HornR", head, PrimitiveType.Cube, new Vector3(0.11f, 0.34f, 0.14f), new Vector3(0.04f, 0.26f, 0.03f), accentMat);
                rightHorn.transform.localRotation = Quaternion.Euler(14f, 0f, -24f);
            }

            // 口元アンカー（白い息の発生位置）
            mouthAnchor = CreatePivot("MouthAnchor", head, new Vector3(0f, 0.06f, 0.15f));

            // 鞘（左腰）
            scabbardPivot = CreatePivot("Scabbard", waist.transform.parent, new Vector3(-0.26f, 0.80f, 0.02f));
            scabbardPivot.localRotation = Quaternion.Euler(18f, 0f, 8f);
            CreatePart("SayaBody", scabbardPivot, PrimitiveType.Cube, new Vector3(0f, 0f, -0.34f), new Vector3(0.045f, 0.065f, 1.05f), scabbardMat);

            // メイン刀
            mainSwordPivot = CreatePivot("MainSword", rightShoulder, new Vector3(0.06f, -0.44f, 0.18f));
            CreatePart("Tsuka", mainSwordPivot, PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.12f), new Vector3(0.042f, 0.16f, 0.042f), hiltMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart("Tsuba", mainSwordPivot, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.04f), new Vector3(0.13f, 0.014f, 0.13f), accentMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var bladeObj = CreatePart("Blade", mainSwordPivot, PrimitiveType.Cube, new Vector3(0f, 0f, 0.62f), new Vector3(0.022f, 0.055f, 1.16f), bladeMat);
            mainBladeMesh = bladeObj.transform;

            // 二刀流用オフハンド刀（脇差）
            offhandSwordPivot = CreatePivot("OffhandSword", leftShoulder, new Vector3(-0.06f, -0.44f, 0.18f));
            CreatePart("OffTsuka", offhandSwordPivot, PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.10f), new Vector3(0.036f, 0.13f, 0.036f), hiltMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart("OffTsuba", offhandSwordPivot, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.03f), new Vector3(0.10f, 0.012f, 0.10f), accentMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart("OffBlade", offhandSwordPivot, PrimitiveType.Cube, new Vector3(0f, 0f, 0.44f), new Vector3(0.020f, 0.046f, 0.80f), bladeMat);
            offhandSwordPivot.gameObject.SetActive(false);

            // 攻撃方向のテレグラフ（予備動作中に光る線）
            telegraphMat = new Material(FindParticleShader());
            telegraphMat.color = new Color(1.0f, 0.35f, 0.25f, 0.9f);
            var tg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tg.name = "AttackTelegraph";
            Destroy(tg.GetComponent<Collider>());
            tg.transform.SetParent(visualRoot, false);
            tg.transform.localPosition = new Vector3(0f, 1.55f, 0.48f);
            tg.transform.localScale = new Vector3(0.95f, 0.055f, 0.055f);
            telegraphRenderer = tg.GetComponent<Renderer>();
            telegraphRenderer.sharedMaterial = telegraphMat;
            telegraphBar = tg.transform;
            telegraphBar.gameObject.SetActive(false);
        }

        private Texture2D CreateSoftCircleTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void BuildParticleSystems()
        {
            softCircleTex = CreateSoftCircleTexture();
            var pMat = new Material(FindParticleShader());
            pMat.mainTexture = softCircleTex;
            if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", softCircleTex);
            if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", new Color(0.95f, 0.97f, 1.0f, 0.72f));
            if (pMat.HasProperty("_Color")) pMat.SetColor("_Color", new Color(0.95f, 0.97f, 1.0f, 0.72f));

            // 白い息（口元）
            var breathGo = new GameObject("WhiteBreathFX");
            breathGo.transform.SetParent(mouthAnchor, false);
            breathParticles = breathGo.AddComponent<ParticleSystem>();
            var main = breathParticles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new Color(0.95f, 0.97f, 1.0f, 0.55f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;

            var emission = breathParticles.emission;
            emission.rateOverTime = 0f;

            var shape = breathParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.03f;

            var sizeOverLife = breathParticles.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.55f, 1.25f),
                new Keyframe(1f, 2.0f)
            );
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLife = breathParticles.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.88f, 0.93f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.82f, 0.16f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLife.color = grad;

            var breathRend = breathGo.GetComponent<ParticleSystemRenderer>();
            breathRend.sharedMaterial = pMat;

            // 火花エフェクト（斬撃・弾き・防御）
            var sparkGo = new GameObject("SparkFX");
            sparkGo.transform.SetParent(transform, false);
            sparkParticles = sparkGo.AddComponent<ParticleSystem>();
            var sMain = sparkParticles.main;
            sMain.loop = false;
            sMain.playOnAwake = false;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.36f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            sMain.gravityModifier = 0.65f;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var sEmission = sparkParticles.emission;
            sEmission.rateOverTime = 0f;

            var sShape = sparkParticles.shape;
            sShape.shapeType = ParticleSystemShapeType.Sphere;
            sShape.radius = 0.12f;

            var sparkMat = new Material(FindParticleShader());
            sparkMat.mainTexture = softCircleTex;
            if (sparkMat.HasProperty("_BaseMap")) sparkMat.SetTexture("_BaseMap", softCircleTex);
            if (sparkMat.HasProperty("_BaseColor")) sparkMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.4f, 1f));
            sparkGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparkMat;
        }

        private void ApplyWeaponAppearance(WeaponData weapon)
        {
            if (weapon == null) return;

            if (bladeMat != null)
            {
                if (bladeMat.HasProperty("_BaseColor")) bladeMat.SetColor("_BaseColor", weapon.bladeTint);
                if (bladeMat.HasProperty("_Color")) bladeMat.SetColor("_Color", weapon.bladeTint);
            }
            if (hiltMat != null && hiltMat.HasProperty("_BaseColor")) hiltMat.SetColor("_BaseColor", weapon.hiltColor);
            if (scabbardMat != null && scabbardMat.HasProperty("_BaseColor")) scabbardMat.SetColor("_BaseColor", weapon.scabbardColor);

            if (offhandSwordPivot != null)
            {
                offhandSwordPivot.gameObject.SetActive(weapon.hasOffhandBlade);
            }

            if (mainBladeMesh != null)
            {
                float lengthScale = weapon.weaponType == WeaponType.OneHanded ? 1.24f :
                                    weapon.weaponType == WeaponType.IaiKatana ? 1.15f :
                                    weapon.weaponType == WeaponType.DualBlades ? 0.88f : 1.0f;
                mainBladeMesh.localScale = new Vector3(0.022f, 0.055f, 1.16f * lengthScale);
                mainBladeMesh.localPosition = new Vector3(0f, 0f, 0.62f * lengthScale);
            }
        }

        private void HandleCombatFeedback(CombatResultType type, Vector3 hitPoint, string callout, FighterController target)
        {
            if (sparkParticles == null) return;
            sparkParticles.transform.position = hitPoint;
            var main = sparkParticles.main;

            switch (type)
            {
                case CombatResultType.IaiPerfectDodge:
                case CombatResultType.IaiCounterHit:
                    main.startColor = new Color(1.0f, 0.90f, 0.45f, 1f);
                    sparkParticles.Emit(26);
                    break;
                case CombatResultType.SlashDeflect:
                case CombatResultType.Blocked:
                    main.startColor = new Color(1.0f, 0.88f, 0.55f, 1f);
                    sparkParticles.Emit(16);
                    break;
                case CombatResultType.GuardBreak:
                case CombatResultType.KickGuardPierce:
                case CombatResultType.JujutsuThrow:
                    main.startColor = new Color(1.0f, 0.45f, 0.22f, 1f);
                    sparkParticles.Emit(18);
                    break;
                default:
                    main.startColor = new Color(0.95f, 0.28f, 0.24f, 1f);
                    sparkParticles.Emit(12);
                    break;
            }
        }

        private void Update()
        {
            if (fighter == null || visualRoot == null) return;
            float dt = Time.deltaTime;

            UpdateBreathFX(dt);
            UpdatePoseAnimation(dt);
            UpdateTelegraph();
            UpdateHitFlash(dt);
        }

        private void UpdateBreathFX(float dt)
        {
            if (breathParticles == null) return;
            float fatigue = fighter.Stamina.Fatigue;

            // スタミナが減るほど白い息が濃く・頻繁になる（相手に気取られる要素）
            if (fatigue < 0.22f || fighter.State == FighterState.Dead)
            {
                var em = breathParticles.emission;
                em.rateOverTime = 0f;
                return;
            }

            float intensity = Mathf.InverseLerp(0.22f, 0.95f, fatigue);
            var main = breathParticles.main;
            float alpha = Mathf.Lerp(0.18f, 0.88f, intensity);
            main.startColor = new Color(0.95f, 0.97f, 1.0f, alpha);
            main.startSize = new ParticleSystem.MinMaxCurve(
                Mathf.Lerp(0.12f, 0.24f, intensity),
                Mathf.Lerp(0.20f, 0.42f, intensity)
            );

            // 息遣いのリズム（疲れるほど荒い吐息バースト）
            float interval = Mathf.Lerp(1.65f, 0.48f, intensity);
            breathBurstTimer -= dt;
            if (breathBurstTimer <= 0f)
            {
                breathBurstTimer = interval;
                int count = Mathf.RoundToInt(Mathf.Lerp(2f, 9f, intensity));
                breathParticles.Emit(count);
            }
        }

        private void UpdatePoseAnimation(float dt)
        {
            if (fighter.State == FighterState.Dead)
            {
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.Euler(-85f, 0f, 12f), 6f * dt);
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, new Vector3(0f, 0.16f, -0.35f), 6f * dt);
                return;
            }

            visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.identity, 10f * dt);
            visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, Vector3.zero, 10f * dt);

            // 歩行サイクル
            if (fighter.State == FighterState.Moving || fighter.State == FighterState.Sheathed)
            {
                walkCycle += dt * (fighter.IsDashing ? 11.5f : 6.2f);
            }
            else
            {
                walkCycle = Mathf.Lerp(walkCycle, 0f, 8f * dt);
            }

            float legSwing = Mathf.Sin(walkCycle) * (fighter.IsDashing ? 28f : 14f);
            leftLeg.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            rightLeg.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);

            // 納刀中は刀身を非表示（鞘に収まった演出）
            bool showDrawnBlade = !fighter.IsSheathed && fighter.State != FighterState.IaiStance && fighter.State != FighterState.IaiDodge;
            if (mainSwordPivot != null) mainSwordPivot.gameObject.SetActive(showDrawnBlade);

            // 状態別の基本姿勢
            Quaternion targetTorso = Quaternion.identity;
            Quaternion targetRightArm = Quaternion.Euler(-22f, -12f, 10f);
            Quaternion targetLeftArm = Quaternion.Euler(-18f, 16f, -10f);
            Quaternion targetSword = Quaternion.Euler(-18f, 0f, 0f);

            if (fighter.CurrentWeapon != null && fighter.CurrentWeapon.allowsJujutsu)
            {
                targetLeftArm = Quaternion.Euler(-48f, 10f, -18f); // 柔術の開いた左手
            }

            switch (fighter.State)
            {
                case FighterState.Sheathed:
                    targetTorso = Quaternion.Euler(6f, 0f, 0f);
                    targetRightArm = Quaternion.Euler(12f, 8f, 18f);
                    targetLeftArm = Quaternion.Euler(-14f, -20f, -12f);
                    break;

                case FighterState.Sheathing:
                    targetTorso = Quaternion.Euler(10f, -18f, 0f);
                    targetRightArm = Quaternion.Euler(-45f, -55f, 10f);
                    targetLeftArm = Quaternion.Euler(-12f, 10f, -8f);
                    targetSword = Quaternion.Euler(-60f, -45f, 0f);
                    break;

                case FighterState.IaiStance:
                    targetTorso = Quaternion.Euler(22f, -28f, 0f);
                    targetRightArm = Quaternion.Euler(-10f, -40f, 22f);
                    targetLeftArm = Quaternion.Euler(-18f, -35f, -12f);
                    break;

                case FighterState.IaiDodge:
                    float sideTilt = fighter.IaiDodgeDirection == SlashDirection.Left ? -26f :
                                     fighter.IaiDodgeDirection == SlashDirection.Right ? 26f : 0f;
                    float backTilt = fighter.IaiDodgeDirection == SlashDirection.Overhead ? -28f : 12f;
                    targetTorso = Quaternion.Euler(backTilt, 0f, sideTilt);
                    break;

                case FighterState.Guarding:
                    targetTorso = Quaternion.Euler(8f, -10f, 0f);
                    targetRightArm = Quaternion.Euler(-58f, -36f, 24f);
                    targetLeftArm = fighter.CurrentWeapon.hasOffhandBlade
                        ? Quaternion.Euler(-64f, 38f, -24f)
                        : Quaternion.Euler(-50f, 20f, -12f);
                    targetSword = Quaternion.Euler(15f, -12f, 76f);
                    break;

                case FighterState.Kicking:
                    float kRatio = fighter.StateTimer / Mathf.Max(0.1f, fighter.CurrentAttack.TotalDuration);
                    float kickAngle = kRatio < 0.55f ? Mathf.Lerp(0f, -85f, kRatio / 0.55f) : Mathf.Lerp(-85f, 0f, (kRatio - 0.55f) / 0.45f);
                    rightLeg.localRotation = Quaternion.Euler(kickAngle, 0f, 0f);
                    targetTorso = Quaternion.Euler(-18f, 12f, 0f);
                    break;

                case FighterState.Jujutsu:
                    targetTorso = Quaternion.Euler(24f, 24f, 0f);
                    targetLeftArm = Quaternion.Euler(-96f, 8f, -8f);
                    targetRightArm = Quaternion.Euler(-50f, 18f, 12f);
                    break;

                case FighterState.Attacking:
                case FighterState.IaiCounter:
                    ApplyAttackPose(ref targetTorso, ref targetRightArm, ref targetLeftArm, ref targetSword);
                    break;

                case FighterState.HitStun:
                    targetTorso = Quaternion.Euler(-18f, -12f, 8f);
                    break;

                case FighterState.GuardBroken:
                    targetTorso = Quaternion.Euler(22f, 16f, -10f);
                    targetRightArm = Quaternion.Euler(28f, 22f, 45f);
                    targetLeftArm = Quaternion.Euler(24f, -18f, -35f);
                    break;
            }

            float lerpSpeed = fighter.State == FighterState.Attacking || fighter.State == FighterState.IaiCounter ? 20f : 11f;
            torso.localRotation = Quaternion.Slerp(torso.localRotation, targetTorso, lerpSpeed * dt);
            rightShoulder.localRotation = Quaternion.Slerp(rightShoulder.localRotation, targetRightArm, lerpSpeed * dt);
            leftShoulder.localRotation = Quaternion.Slerp(leftShoulder.localRotation, targetLeftArm, lerpSpeed * dt);
            mainSwordPivot.localRotation = Quaternion.Slerp(mainSwordPivot.localRotation, targetSword, lerpSpeed * dt);
        }

        private void ApplyAttackPose(ref Quaternion torsoRot, ref Quaternion rArmRot, ref Quaternion lArmRot, ref Quaternion swordRot)
        {
            AttackDefinition atk = fighter.CurrentAttack;
            float t = fighter.StateTimer;
            bool isWindup = t < atk.windup;
            bool isActive = t >= atk.windup && t <= atk.windup + atk.active;
            float phase = isWindup ? Mathf.Clamp01(t / Mathf.Max(0.01f, atk.windup)) :
                          isActive ? Mathf.Clamp01((t - atk.windup) / Mathf.Max(0.01f, atk.active)) :
                          Mathf.Clamp01((t - atk.windup - atk.active) / Mathf.Max(0.01f, atk.recovery));

            switch (atk.direction)
            {
                case SlashDirection.Left:
                    if (isWindup)
                    {
                        torsoRot = Quaternion.Euler(8f, -38f, 0f);
                        rArmRot = Quaternion.Euler(-55f, -60f, 30f);
                        swordRot = Quaternion.Euler(0f, -25f, 82f);
                    }
                    else if (isActive)
                    {
                        float yaw = Mathf.Lerp(-60f, 65f, phase);
                        torsoRot = Quaternion.Euler(14f, yaw * 0.65f, 0f);
                        rArmRot = Quaternion.Euler(-50f, yaw, 10f);
                        swordRot = Quaternion.Euler(8f, 0f, 88f);
                    }
                    else
                    {
                        torsoRot = Quaternion.Euler(12f, 34f, 0f);
                        rArmRot = Quaternion.Euler(-38f, 52f, -18f);
                    }
                    break;

                case SlashDirection.Right:
                    if (isWindup)
                    {
                        torsoRot = Quaternion.Euler(8f, 40f, 0f);
                        rArmRot = Quaternion.Euler(-58f, 65f, -25f);
                        swordRot = Quaternion.Euler(0f, 25f, -82f);
                    }
                    else if (isActive)
                    {
                        float yaw = Mathf.Lerp(65f, -65f, phase);
                        torsoRot = Quaternion.Euler(16f, yaw * 0.65f, 0f);
                        rArmRot = Quaternion.Euler(-50f, yaw, -10f);
                        swordRot = Quaternion.Euler(10f, 0f, -88f);
                    }
                    else
                    {
                        torsoRot = Quaternion.Euler(14f, -36f, 0f);
                        rArmRot = Quaternion.Euler(-34f, -52f, 18f);
                    }
                    break;

                case SlashDirection.Overhead:
                    if (isWindup)
                    {
                        torsoRot = Quaternion.Euler(-16f, 0f, 0f);
                        rArmRot = Quaternion.Euler(-152f, -8f, 10f);
                        lArmRot = Quaternion.Euler(-142f, 8f, -10f);
                        swordRot = Quaternion.Euler(-15f, 0f, 0f);
                    }
                    else if (isActive)
                    {
                        float pitch = Mathf.Lerp(-145f, -22f, phase);
                        torsoRot = Quaternion.Euler(Mathf.Lerp(-10f, 26f, phase), 0f, 0f);
                        rArmRot = Quaternion.Euler(pitch, 0f, 0f);
                        lArmRot = Quaternion.Euler(pitch * 0.9f, 10f, -6f);
                        swordRot = Quaternion.Euler(22f, 0f, 0f);
                    }
                    else
                    {
                        torsoRot = Quaternion.Euler(20f, 0f, 0f);
                        rArmRot = Quaternion.Euler(-22f, 0f, 0f);
                    }
                    break;

                case SlashDirection.Thrust:
                    if (isWindup)
                    {
                        torsoRot = Quaternion.Euler(8f, 24f, 0f);
                        rArmRot = Quaternion.Euler(-18f, 16f, 22f);
                        swordRot = Quaternion.Euler(2f, -10f, 0f);
                    }
                    else if (isActive)
                    {
                        torsoRot = Quaternion.Euler(22f, -12f, 0f);
                        rArmRot = Quaternion.Euler(-82f, -10f, 0f);
                        swordRot = Quaternion.Euler(82f, 0f, 0f);
                    }
                    else
                    {
                        torsoRot = Quaternion.Euler(14f, -6f, 0f);
                        rArmRot = Quaternion.Euler(-38f, 0f, 0f);
                    }
                    break;
            }
        }

        private void UpdateTelegraph()
        {
            if (telegraphBar == null) return;
            bool show = fighter.IsWindingUpAttack &&
                        (fighter.State == FighterState.Attacking || fighter.State == FighterState.IaiCounter);
            telegraphBar.gameObject.SetActive(show);
            if (!show) return;

            SlashDirection dir = fighter.CurrentAttack.direction;
            switch (dir)
            {
                case SlashDirection.Left:
                    telegraphBar.localPosition = new Vector3(-0.42f, 1.45f, 0.45f);
                    telegraphBar.localRotation = Quaternion.Euler(0f, 0f, 12f);
                    telegraphBar.localScale = new Vector3(0.85f, 0.055f, 0.055f);
                    telegraphMat.color = new Color(1.0f, 0.42f, 0.25f, 0.92f);
                    break;
                case SlashDirection.Right:
                    telegraphBar.localPosition = new Vector3(0.42f, 1.45f, 0.45f);
                    telegraphBar.localRotation = Quaternion.Euler(0f, 0f, -12f);
                    telegraphBar.localScale = new Vector3(0.85f, 0.055f, 0.055f);
                    telegraphMat.color = new Color(1.0f, 0.42f, 0.25f, 0.92f);
                    break;
                case SlashDirection.Overhead:
                    telegraphBar.localPosition = new Vector3(0f, 2.02f, 0.35f);
                    telegraphBar.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    telegraphBar.localScale = new Vector3(0.75f, 0.06f, 0.06f);
                    telegraphMat.color = new Color(1.0f, 0.72f, 0.22f, 0.95f);
                    break;
                case SlashDirection.Thrust:
                    telegraphBar.localPosition = new Vector3(0f, 1.25f, 0.72f);
                    telegraphBar.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    telegraphBar.localScale = new Vector3(0.08f, 0.95f, 0.08f);
                    telegraphMat.color = new Color(1.0f, 0.22f, 0.32f, 0.95f);
                    break;
            }
        }

        private void UpdateHitFlash(float dt)
        {
            if (bodyFlashRenderer == null || armorMat == null) return;
            if (fighter.State == FighterState.HitStun && hitFlashTimer <= 0f)
            {
                hitFlashTimer = 0.14f;
            }

            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= dt;
                Color flash = Color.Lerp(baseArmorColor, new Color(0.95f, 0.95f, 0.98f), Mathf.Clamp01(hitFlashTimer / 0.14f));
                if (armorMat.HasProperty("_BaseColor")) armorMat.SetColor("_BaseColor", flash);
                if (armorMat.HasProperty("_Color")) armorMat.SetColor("_Color", flash);
            }
            else
            {
                if (armorMat.HasProperty("_BaseColor")) armorMat.SetColor("_BaseColor", baseArmorColor);
                if (armorMat.HasProperty("_Color")) armorMat.SetColor("_Color", baseArmorColor);
            }
        }

        private Transform CreatePivot(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private GameObject CreatePart(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = mat;
            return go;
        }
    }
}
