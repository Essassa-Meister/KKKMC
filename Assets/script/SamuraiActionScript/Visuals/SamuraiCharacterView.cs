using UnityEngine;

namespace SamuraiAction
{
    /// <summary>
    /// Blender製ハイディテイル侍FBXモデルを駆動するコントローラー。
    /// ・17種のBlender剣戟アニメーション（Animator）を FighterController 状態と同期再生
    /// ・スタミナ低下に応じたアニメーション速度スケーリング
    /// ・抜刀／納刀・二刀流・武器長に応じた刀メッシュ表示切替
    /// ・SamuraiSpringBone による布・帯・袖・ポニーテールのリアルタイム揺れ制御
    /// ・血飛沫・弾き／防御火花・煙状の白い吐息（Headボーンの口元に追従）
    /// </summary>
    [RequireComponent(typeof(FighterController))]
    public class SamuraiCharacterView : MonoBehaviour
    {
        [SerializeField] private Animator modelAnimator;
        [SerializeField] private GameObject katanaRightMesh;
        [SerializeField] private GameObject wakizashiLeftMesh;
        [SerializeField] private Transform katanaRightBone;
        [SerializeField] private Transform scabbardBone;
        [SerializeField] private Transform headBone;
        [SerializeField] private SamuraiSpringBone springBone;

        private FighterController fighter;
        private string currentClipState = "";
        private float lastAttackTriggerTime = -10f;

        private ParticleSystem breathParticles;
        private ParticleSystem clashSparkParticles;
        private ParticleSystem bloodParticles;
        private Texture2D smokeTex;
        private Texture2D bloodTex;
        private Texture2D sparkTex;
        private float breathBurstTimer = 0f;

        private void Awake()
        {
            fighter = GetComponent<FighterController>();
            AutoBindReferences();
            BuildParticleSystems();
        }

        private void Start()
        {
            if (fighter != null)
            {
                fighter.OnWeaponChanged += ApplyWeaponVisuals;
                fighter.OnCombatFeedback += HandleCombatFeedback;
                fighter.OnAttackStarted += HandleAttackStarted;
                ApplyWeaponVisuals(fighter.CurrentWeapon);
            }

            if (springBone != null && modelAnimator != null)
            {
                springBone.InitializeFromRoot(modelAnimator.transform);
            }
        }

        private void OnDestroy()
        {
            if (fighter != null)
            {
                fighter.OnWeaponChanged -= ApplyWeaponVisuals;
                fighter.OnCombatFeedback -= HandleCombatFeedback;
                fighter.OnAttackStarted -= HandleAttackStarted;
            }
            if (smokeTex != null) Destroy(smokeTex);
            if (bloodTex != null) Destroy(bloodTex);
            if (sparkTex != null) Destroy(sparkTex);
        }

        public void AutoBindReferences()
        {
            if (modelAnimator == null) modelAnimator = GetComponentInChildren<Animator>(true);
            if (modelAnimator == null) return;

            Transform root = modelAnimator.transform;
            if (katanaRightMesh == null)
            {
                Transform t = FindRecursive(root, "Weapon_Katana_R");
                if (t != null) katanaRightMesh = t.gameObject;
            }
            if (wakizashiLeftMesh == null)
            {
                Transform t = FindRecursive(root, "Weapon_Wakizashi_L");
                if (t != null) wakizashiLeftMesh = t.gameObject;
            }
            if (katanaRightBone == null) katanaRightBone = FindRecursive(root, "Weapon_R");
            if (scabbardBone == null) scabbardBone = FindRecursive(root, "Scabbard_L");
            if (headBone == null) headBone = FindRecursive(root, "Head");

            if (springBone == null)
            {
                springBone = GetComponent<SamuraiSpringBone>();
                if (springBone == null) springBone = gameObject.AddComponent<SamuraiSpringBone>();
            }
        }

        private static Transform FindRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindRecursive(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private void BuildParticleSystems()
        {
            smokeTex = SamuraiTextures.CreateWispySmokeTexture();
            bloodTex = SamuraiTextures.CreateBloodDropTexture();
            sparkTex = SamuraiTextures.CreateSparkStreakTexture();

            // 1. 煙状の白い吐息（Blenderモデルの Head ボーン口元へ追従）
            Shader smokeShader = Shader.Find("SamuraiAction/SoftSmoke");
            if (smokeShader == null) smokeShader = Shader.Find("Sprites/Default");
            var smokeMat = new Material(smokeShader);
            smokeMat.mainTexture = smokeTex;
            if (smokeMat.HasProperty("_MainTex")) smokeMat.SetTexture("_MainTex", smokeTex);
            if (smokeMat.HasProperty("_TintColor")) smokeMat.SetColor("_TintColor", new Color(0.94f, 0.96f, 1.0f, 1.0f));
            if (smokeMat.HasProperty("_AlphaBoost")) smokeMat.SetFloat("_AlphaBoost", 0.90f);

            var mouthGo = new GameObject("WhiteBreathSmokeFX");
            if (headBone != null)
            {
                mouthGo.transform.SetParent(headBone, false);
                mouthGo.transform.localPosition = new Vector3(0f, 0.055f, 0.115f);
            }
            else
            {
                mouthGo.transform.SetParent(transform, false);
                mouthGo.transform.localPosition = new Vector3(0f, 1.54f, 0.14f);
            }
            breathParticles = mouthGo.AddComponent<ParticleSystem>();
            var bm = breathParticles.main;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.12f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
            bm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            bm.startColor = new Color(0.95f, 0.97f, 1.0f, 0.22f);
            bm.gravityModifier = -0.04f;
            bm.simulationSpace = ParticleSystemSimulationSpace.World;
            bm.maxParticles = 28;
            var bem = breathParticles.emission; bem.rateOverTime = 0f;
            var bsh = breathParticles.shape; bsh.shapeType = ParticleSystemShapeType.Cone; bsh.angle = 16f; bsh.radius = 0.018f;
            var brot = breathParticles.rotationOverLifetime; brot.enabled = true; brot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            var bsize = breathParticles.sizeOverLifetime; bsize.enabled = true;
            bsize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.45f, 1.15f), new Keyframe(1f, 1.85f)));
            var bcol = breathParticles.colorOverLifetime; bcol.enabled = true;
            Gradient sGrad = new Gradient();
            sGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.90f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.48f, 0.22f), new GradientAlphaKey(0.16f, 0.65f), new GradientAlphaKey(0f, 1f) });
            bcol.color = sGrad;
            var bRend = mouthGo.GetComponent<ParticleSystemRenderer>();
            bRend.sharedMaterial = smokeMat;
            bRend.renderMode = ParticleSystemRenderMode.Billboard;

            // 2. 弾き・ガード時の鋭い金属火花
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
            sm.loop = false; sm.playOnAwake = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(4.8f, 10.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.068f);
            sm.gravityModifier = 0.72f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = clashSparkParticles.emission; sem.rateOverTime = 0f;
            var ssh = clashSparkParticles.shape; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.04f;
            var sCol = clashSparkParticles.colorOverLifetime; sCol.enabled = true;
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

            // 3. 被弾時の血飛沫
            var bloodMat = new Material(smokeShader);
            bloodMat.mainTexture = bloodTex;
            if (bloodMat.HasProperty("_MainTex")) bloodMat.SetTexture("_MainTex", bloodTex);
            if (bloodMat.HasProperty("_TintColor")) bloodMat.SetColor("_TintColor", new Color(0.56f, 0.03f, 0.04f, 0.95f));
            if (bloodMat.HasProperty("_AlphaBoost")) bloodMat.SetFloat("_AlphaBoost", 1.15f);

            var bloodGo = new GameObject("BloodSplatterFX");
            bloodGo.transform.SetParent(transform, false);
            bloodParticles = bloodGo.AddComponent<ParticleSystem>();
            var blm = bloodParticles.main;
            blm.loop = false; blm.playOnAwake = false;
            blm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            blm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.8f);
            blm.startSize = new ParticleSystem.MinMaxCurve(0.038f, 0.095f);
            blm.gravityModifier = 1.25f;
            blm.simulationSpace = ParticleSystemSimulationSpace.World;
            var blem = bloodParticles.emission; blem.rateOverTime = 0f;
            var blsh = bloodParticles.shape; blsh.shapeType = ParticleSystemShapeType.Cone; blsh.angle = 32f; blsh.radius = 0.06f;
            var blCol = bloodParticles.colorOverLifetime; blCol.enabled = true;
            Gradient blGrad = new Gradient();
            blGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.75f, 0.05f, 0.06f), 0f), new GradientColorKey(new Color(0.32f, 0.01f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.65f), new GradientAlphaKey(0f, 1f) });
            blCol.color = blGrad;
            var blRend = bloodGo.GetComponent<ParticleSystemRenderer>();
            blRend.sharedMaterial = bloodMat;
            blRend.renderMode = ParticleSystemRenderMode.Stretch;
            blRend.velocityScale = 0.042f;
            blRend.lengthScale = 1.6f;
        }

        private void ApplyWeaponVisuals(WeaponData weapon)
        {
            if (weapon == null) return;
            if (wakizashiLeftMesh != null)
            {
                wakizashiLeftMesh.SetActive(weapon.hasOffhandBlade);
            }

            float lengthScale = weapon.weaponType == WeaponType.OneHanded ? 1.20f :
                                weapon.weaponType == WeaponType.IaiKatana ? 1.12f :
                                weapon.weaponType == WeaponType.DualBlades ? 0.88f : 1.0f;

            if (katanaRightBone != null)
            {
                katanaRightBone.localScale = new Vector3(1f, lengthScale, 1f);
            }
            if (scabbardBone != null)
            {
                scabbardBone.localScale = new Vector3(1f, lengthScale, 1f);
            }
        }

        private void HandleAttackStarted(AttackDefinition atk)
        {
            if (modelAnimator == null) return;
            lastAttackTriggerTime = Time.time;

            string clip = "Slash_Combo1";
            if (atk.kind == AttackKind.Thrust) clip = "Thrust";
            else if (atk.kind == AttackKind.Kick) clip = "Kick";
            else if (atk.kind == AttackKind.Jujutsu) clip = "Jujutsu";
            else if (atk.kind == AttackKind.IaiCounter) clip = "Iai_Counter";
            else
            {
                if (atk.direction == SlashDirection.Overhead || atk.comboStep >= 2) clip = "Slash_Combo3";
                else if (atk.direction == SlashDirection.Left || atk.comboStep == 1) clip = "Slash_Combo2";
                else clip = "Slash_Combo1";
            }

            PlayAnimState(clip, 0.06f, true);
        }

        private void HandleCombatFeedback(CombatResultType type, Vector3 hitPoint, string callout, FighterController target)
        {
            Vector3 awayDir = target != null ? (target.transform.position - transform.position).normalized : transform.forward;
            awayDir.y = 0.25f;

            if (clashSparkParticles != null)
            {
                clashSparkParticles.transform.position = hitPoint;
                if (type == CombatResultType.SlashDeflect) clashSparkParticles.Emit(24);
                else if (type == CombatResultType.Blocked) clashSparkParticles.Emit(14);
                else if (type == CombatResultType.ThrustChipBlock) clashSparkParticles.Emit(10);
                else if (type == CombatResultType.GuardBreak) clashSparkParticles.Emit(22);
            }

            if (bloodParticles != null)
            {
                bloodParticles.transform.position = hitPoint;
                bloodParticles.transform.rotation = Quaternion.LookRotation(awayDir);
                if (type == CombatResultType.IaiCounterHit) bloodParticles.Emit(22);
                else if (type == CombatResultType.CleanHit || type == CombatResultType.IaiWrongDirection) bloodParticles.Emit(12);
                else if (type == CombatResultType.ThrustChipBlock) bloodParticles.Emit(6);
                else if (type == CombatResultType.KickGuardPierce) bloodParticles.Emit(3);
            }
        }

        private void Update()
        {
            if (fighter == null) return;

            UpdateWeaponVisibility();
            UpdateAnimatorState();
            UpdateBreathFX(Time.deltaTime);
        }

        private void UpdateWeaponVisibility()
        {
            bool showDrawn = !fighter.IsSheathed && fighter.State != FighterState.IaiStance && fighter.State != FighterState.IaiDodge;
            if (katanaRightMesh != null && katanaRightMesh.activeSelf != showDrawn)
            {
                katanaRightMesh.SetActive(showDrawn);
            }
            if (wakizashiLeftMesh != null && fighter.CurrentWeapon != null)
            {
                bool showOff = showDrawn && fighter.CurrentWeapon.hasOffhandBlade;
                if (wakizashiLeftMesh.activeSelf != showOff) wakizashiLeftMesh.SetActive(showOff);
            }
        }

        private void UpdateAnimatorState()
        {
            if (modelAnimator == null || modelAnimator.runtimeAnimatorController == null) return;

            // 攻撃アニメーションの再生中は完了まで維持（速度はスタミナ・武器速度に連動）
            if (fighter.State == FighterState.Attacking ||
                fighter.State == FighterState.IaiCounter ||
                fighter.State == FighterState.Kicking ||
                fighter.State == FighterState.Jujutsu)
            {
                modelAnimator.speed = Mathf.Clamp(fighter.EffectiveAttackSpeed, 0.55f, 1.85f);
                return;
            }

            modelAnimator.speed = 1f;
            string desired = "Idle_Drawn";
            float fade = 0.14f;

            switch (fighter.State)
            {
                case FighterState.Dead:
                    desired = "Death";
                    fade = 0.08f;
                    break;
                case FighterState.GuardBroken:
                    desired = "GuardBreak";
                    fade = 0.06f;
                    break;
                case FighterState.HitStun:
                    desired = "HitStun";
                    fade = 0.05f;
                    break;
                case FighterState.Guarding:
                    desired = "Guard";
                    fade = 0.10f;
                    break;
                case FighterState.Sheathing:
                    desired = "Sheathe";
                    fade = 0.10f;
                    break;
                case FighterState.IaiStance:
                case FighterState.IaiDodge:
                    desired = "Iai_Stance";
                    fade = 0.08f;
                    break;
                case FighterState.Sheathed:
                    if (fighter.MoveInput.sqrMagnitude > 0.06f)
                    {
                        desired = fighter.IsDashing ? "Run_Dash" : "Walk_Forward";
                        modelAnimator.speed = Mathf.Clamp(fighter.EffectiveMoveSpeed / 4.2f, 0.65f, 1.65f);
                    }
                    else
                    {
                        desired = "Idle_Sheathed";
                    }
                    break;
                case FighterState.Moving:
                    desired = fighter.IsDashing ? "Run_Dash" : "Walk_Forward";
                    modelAnimator.speed = Mathf.Clamp(fighter.EffectiveMoveSpeed / 4.2f, 0.60f, 1.65f);
                    fade = 0.12f;
                    break;
                default:
                    desired = fighter.IsSheathed ? "Idle_Sheathed" : "Idle_Drawn";
                    break;
            }

            if (desired != currentClipState && Time.time - lastAttackTriggerTime > 0.05f)
            {
                PlayAnimState(desired, fade, false);
            }
        }

        private void PlayAnimState(string stateName, float fadeTime, bool forceRestart)
        {
            if (modelAnimator == null) return;
            int hash = Animator.StringToHash(stateName);
            if (!modelAnimator.HasState(0, hash)) return;

            if (forceRestart)
            {
                modelAnimator.CrossFadeInFixedTime(hash, fadeTime, 0, 0f);
            }
            else
            {
                modelAnimator.CrossFadeInFixedTime(hash, fadeTime, 0);
            }
            currentClipState = stateName;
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
    }
}
