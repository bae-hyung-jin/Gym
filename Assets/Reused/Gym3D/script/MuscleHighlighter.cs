using System.Collections.Generic;
using UnityEngine;

// [추가] 운동 중인 보미오(3D 인체 모델)의 실제 자극 부위에 색을 실시간으로 칠해 주는 컴포넌트.
// 인스펙터에서 색상·강도·펄스 효과를 바로 조절할 수 있고, ExerciseStation이 자동으로 호출한다.
public class MuscleHighlighter : MonoBehaviour
{
    public enum ExerciseMuscleGroup
    {
        Auto = 0,       // 기구 이름으로 자동 판별
        ChestPress,     // 가슴(주) + 어깨 앞쪽·팔 뒤쪽(보조)
        LatPulldown,    // 등 광배근(주) + 팔 앞쪽 이두(보조)
        PullUp,         // 등 상부·광배근(주) + 팔 앞쪽·전완(보조)
        ArmCurl,        // 팔 앞쪽 이두근(주) + 전완(보조)
        LegExtension,   // 허벅지 앞쪽 대퇴사두근(주)
        LyingLegCurl,   // 허벅지 뒤쪽 햄스트링(주) + 종아리(보조)
        HipAdduction,   // 허벅지 안쪽 내전근(주) + 골반 주변(보조)
        LegPressSquat,  // 허벅지 앞쪽·엉덩이(주) + 허벅지 뒤쪽·종아리(보조)
        StairClimber,   // 엉덩이·허벅지 전체(주) + 종아리(보조)
        FullBody        // 전신 기본
    }

    [Header("▼ [근육 하이라이트 색상 (인스펙터에서 자유 변경)]")]
    [SerializeField] Color primaryMuscleColor   = new Color(1.00f, 0.22f, 0.12f, 1f); // 주동근(가장 많이 좋아지는 부위): 선명한 빨강/코랄
    [SerializeField] Color secondaryMuscleColor = new Color(1.00f, 0.70f, 0.14f, 1f); // 보조근(함께 쓰이는 부위): 따뜻한 주황/골드

    [Header("▼ [강도 & 박동 설정]")]
    [Range(0f, 1f)] [SerializeField] float baseIntensity = 0.45f; // 앉자마자 표시되는 기본 강도
    [Range(0f, 1f)] [SerializeField] float maxIntensity  = 1.00f; // 힘을 꽉 줬을 때 최대 강도
    [SerializeField] bool enablePulse = true;                      // 은은한 박동 효과

    // 셰이더 프로퍼티 ID 캐시 (GC 0)
    static readonly int PropIntensity = Shader.PropertyToID("_MuscleIntensity");
    static readonly int PropPrimary   = Shader.PropertyToID("_PrimaryColor");
    static readonly int PropSecondary = Shader.PropertyToID("_SecondaryColor");
    static readonly int[] PropZonePos = new int[8];
    static readonly int[] PropZoneDir = new int[8];

    static MuscleHighlighter()
    {
        for (int i = 0; i < 8; i++)
        {
            PropZonePos[i] = Shader.PropertyToID($"_ZonePos{i}");
            PropZoneDir[i] = Shader.PropertyToID($"_ZoneDir{i}");
        }
    }

    Animator anim;
    Renderer[] targetRenderers;
    MaterialPropertyBlock mpb;
    readonly Vector4[] zonePos = new Vector4[8];
    readonly Vector4[] zoneDir = new Vector4[8];

    bool active;
    ExerciseMuscleGroup currentGroup;
    float currentEffort;

    void Awake()
    {
        mpb = new MaterialPropertyBlock();
        CacheTargets();
    }

    // [추가] 플레이어 하위의 Animator와 보미오 옷 SkinnedMeshRenderer를 캐시
    void CacheTargets()
    {
        if (anim == null) anim = GetComponentInChildren<Animator>();
        var list = new List<Renderer>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            // 옷(자켓·바지·검정 트랙) 머티리얼을 가진 렌더러만 대상으로 삼는다 (얼굴·머리카락·신발 제외)
            bool hasCloth = false;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name;
                if (mn.Contains("Track") || mn.Contains("Jacket") || mn.Contains("Pants")
                    || (mats[i].shader != null && mats[i].shader.name == "Custom/BomioMuscleHighlight"))
                {
                    hasCloth = true;
                    break;
                }
            }
            if (hasCloth) list.Add(r);
        }
        targetRenderers = list.ToArray();
    }

    // [추가] 기구 이름으로 자동 근육 그룹 판별
    public static ExerciseMuscleGroup ResolveGroup(string machineName, ExerciseMuscleGroup overrideGroup = ExerciseMuscleGroup.Auto)
    {
        if (overrideGroup != ExerciseMuscleGroup.Auto) return overrideGroup;
        string n = machineName ?? "";
        if (n.Contains("체스트") || n.Contains("벤치")) return ExerciseMuscleGroup.ChestPress;
        if (n.Contains("랫풀")) return ExerciseMuscleGroup.LatPulldown;
        if (n.Contains("풀업") || n.Contains("턱걸이")) return ExerciseMuscleGroup.PullUp;
        if (n.Contains("암컬")) return ExerciseMuscleGroup.ArmCurl;
        if (n.Contains("익스텐션")) return ExerciseMuscleGroup.LegExtension;
        if (n.Contains("레그컬")) return ExerciseMuscleGroup.LyingLegCurl;
        if (n.Contains("어덕션")) return ExerciseMuscleGroup.HipAdduction;
        if (n.Contains("레그프레스") || n.Contains("스쿼트")) return ExerciseMuscleGroup.LegPressSquat;
        if (n.Contains("계단") || n.Contains("스텝밀")) return ExerciseMuscleGroup.StairClimber;
        return ExerciseMuscleGroup.FullBody;
    }

    // [추가] 운동 시작 시 호출: 표시할 근육 부위 설정
    public void BeginHighlight(string machineName, ExerciseMuscleGroup overrideGroup = ExerciseMuscleGroup.Auto)
    {
        if (targetRenderers == null || targetRenderers.Length == 0 || anim == null)
            CacheTargets();

        currentGroup = ResolveGroup(machineName, overrideGroup);
        currentEffort = 0f;
        active = true;
        UpdateHighlight(0f);
    }

    // [추가] 운동 중 매 프레임(힘 강도 0~1) 호출: 본 위치에 맞춰 근육 색 영역을 실시간 추적
    public void UpdateHighlight(float effort01)
    {
        if (!active || anim == null || targetRenderers == null || targetRenderers.Length == 0) return;
        currentEffort = Mathf.Clamp01(effort01);
        ApplyToRenderers();
    }

    // [추가] 운동 종료 시 호출: 원래 검정 운동복으로 깔끔하게 복구
    public void EndHighlight()
    {
        active = false;
        currentEffort = 0f;
        if (targetRenderers == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        for (int i = 0; i < targetRenderers.Length; i++)
        {
            if (targetRenderers[i] == null) continue;
            targetRenderers[i].SetPropertyBlock(null);
        }
    }

    void LateUpdate()
    {
        if (active) ApplyToRenderers();
    }

    void ApplyToRenderers()
    {
        if (anim == null || !anim.isHuman) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        for (int i = 0; i < 8; i++)
        {
            zonePos[i] = Vector4.zero;
            zoneDir[i] = new Vector4(0f, 0f, 1f, 0f);
        }

        // 핵심 본 위치 읽기
        Transform hips  = anim.GetBoneTransform(HumanBodyBones.Hips);
        Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        Transform chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
        Transform neck  = anim.GetBoneTransform(HumanBodyBones.Neck) ?? anim.GetBoneTransform(HumanBodyBones.Head);

        Transform lSh = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform lEl = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        Transform lHa = anim.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform rSh = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        Transform rEl = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
        Transform rHa = anim.GetBoneTransform(HumanBodyBones.RightHand);

        Transform lHip = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        Transform lKn  = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        Transform lFt  = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform rHip = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Transform rKn  = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Transform rFt  = anim.GetBoneTransform(HumanBodyBones.RightFoot);

        if (hips == null || chest == null) return;

        // 스케일 자동 보정 (기본 키 1.0 기준 -> 1.28x 기구 스케일에도 정확히 비례)
        float s = Mathf.Max(0.5f, transform.lossyScale.y);

        // 캐릭터 몸통 기준 방향 벡터 (서 있든, 앉아 있든, 누워 있든, 엎드려 있든 100% 정확!)
        Vector3 torsoUp = (neck != null ? neck.position - hips.position : chest.position - hips.position).normalized;
        Vector3 torsoRight = (rSh != null && lSh != null)
            ? (rSh.position - lSh.position).normalized
            : transform.right;
        // Unity 왼손 좌표계: Cross(Right, Up) = Forward(가슴 앞쪽 방향)
        Vector3 torsoFwd = Vector3.Cross(torsoRight, torsoUp).normalized;
        if (torsoFwd.sqrMagnitude < 0.01f) torsoFwd = transform.forward;

        int idx = 0;
        void AddZone(Vector3 worldPos, float radius, Vector3 dir, float dirWeight, bool isPrimary)
        {
            if (idx >= 8) return;
            float signedR = Mathf.Max(0.01f, radius * s) * (isPrimary ? 1f : -1f);
            Vector3 d = dir.sqrMagnitude > 0.001f ? dir.normalized : torsoFwd;
            zonePos[idx] = new Vector4(worldPos.x, worldPos.y, worldPos.z, signedR);
            zoneDir[idx] = new Vector4(d.x, d.y, d.z, Mathf.Clamp01(dirWeight));
            idx++;
        }

        // 팔 굽힘 방향(이두=앞쪽) 계산 헬퍼
        Vector3 ArmBicepDir(Transform sh, Transform el, Transform ha)
        {
            if (sh == null || el == null || ha == null) return torsoFwd;
            Vector3 upper = (el.position - sh.position).normalized;
            Vector3 toHand = ha.position - sh.position;
            Vector3 bend = toHand - upper * Vector3.Dot(toHand, upper);
            return bend.sqrMagnitude > 0.002f ? bend.normalized : torsoFwd;
        }

        // 다리 굽힘 방향(햄스트링=뒤쪽) 계산 헬퍼
        Vector3 LegHamstringDir(Transform hip, Transform kn, Transform ft)
        {
            if (hip == null || kn == null || ft == null) return -torsoFwd;
            Vector3 thigh = (kn.position - hip.position).normalized;
            Vector3 toFoot = ft.position - hip.position;
            Vector3 bend = toFoot - thigh * Vector3.Dot(toFoot, thigh);
            return bend.sqrMagnitude > 0.002f ? bend.normalized : -torsoFwd;
        }

        Vector3 chestCenter = neck != null ? Vector3.Lerp(chest.position, neck.position, 0.25f) : chest.position;

        switch (currentGroup)
        {
            case ExerciseMuscleGroup.ChestPress:
                // 주동근: 좌·우 대흉근(가슴 앞쪽)
                AddZone(chestCenter - torsoRight * (0.095f * s) + torsoFwd * (0.095f * s), 0.155f, torsoFwd, 0.90f, true);
                AddZone(chestCenter + torsoRight * (0.095f * s) + torsoFwd * (0.095f * s), 0.155f, torsoFwd, 0.90f, true);
                // 보조근: 좌·우 어깨 앞쪽(전면 삼각근) + 팔 뒤쪽(삼두근)
                if (lSh != null) AddZone(lSh.position + torsoFwd * (0.04f * s), 0.115f, torsoFwd, 0.55f, false);
                if (rSh != null) AddZone(rSh.position + torsoFwd * (0.04f * s), 0.115f, torsoFwd, 0.55f, false);
                if (lSh != null && lEl != null)
                {
                    Vector3 triDirL = -ArmBicepDir(lSh, lEl, lHa);
                    AddZone(Vector3.Lerp(lSh.position, lEl.position, 0.52f) + triDirL * (0.03f * s), 0.115f, triDirL, 0.65f, false);
                }
                if (rSh != null && rEl != null)
                {
                    Vector3 triDirR = -ArmBicepDir(rSh, rEl, rHa);
                    AddZone(Vector3.Lerp(rSh.position, rEl.position, 0.52f) + triDirR * (0.03f * s), 0.115f, triDirR, 0.65f, false);
                }
                break;

            case ExerciseMuscleGroup.LatPulldown:
                // 주동근: 등 광배근(좌·우) + 등 상부
                AddZone(chestCenter - torsoRight * (0.11f * s) - torsoFwd * (0.09f * s), 0.185f, -torsoFwd, 0.90f, true);
                AddZone(chestCenter + torsoRight * (0.11f * s) - torsoFwd * (0.09f * s), 0.185f, -torsoFwd, 0.90f, true);
                if (spine != null)
                    AddZone(Vector3.Lerp(spine.position, chest.position, 0.5f) - torsoFwd * (0.08f * s), 0.17f, -torsoFwd, 0.85f, true);
                // 보조근: 좌·우 팔 앞쪽(이두근)
                if (lSh != null && lEl != null)
                {
                    Vector3 biL = ArmBicepDir(lSh, lEl, lHa);
                    AddZone(Vector3.Lerp(lSh.position, lEl.position, 0.52f) + biL * (0.03f * s), 0.115f, biL, 0.65f, false);
                }
                if (rSh != null && rEl != null)
                {
                    Vector3 biR = ArmBicepDir(rSh, rEl, rHa);
                    AddZone(Vector3.Lerp(rSh.position, rEl.position, 0.52f) + biR * (0.03f * s), 0.115f, biR, 0.65f, false);
                }
                break;

            case ExerciseMuscleGroup.PullUp:
                // 주동근: 등 상부·광배근
                AddZone(chestCenter - torsoRight * (0.11f * s) - torsoFwd * (0.09f * s), 0.19f, -torsoFwd, 0.90f, true);
                AddZone(chestCenter + torsoRight * (0.11f * s) - torsoFwd * (0.09f * s), 0.19f, -torsoFwd, 0.90f, true);
                // 보조근: 양팔 이두근 + 전완
                if (lSh != null && lEl != null) AddZone(Vector3.Lerp(lSh.position, lEl.position, 0.52f), 0.12f, torsoFwd, 0.0f, false);
                if (rSh != null && rEl != null) AddZone(Vector3.Lerp(rSh.position, rEl.position, 0.52f), 0.12f, torsoFwd, 0.0f, false);
                if (lEl != null && lHa != null) AddZone(Vector3.Lerp(lEl.position, lHa.position, 0.45f), 0.095f, torsoFwd, 0.0f, false);
                if (rEl != null && rHa != null) AddZone(Vector3.Lerp(rEl.position, rHa.position, 0.45f), 0.095f, torsoFwd, 0.0f, false);
                break;

            case ExerciseMuscleGroup.ArmCurl:
                // 주동근: 좌·우 이두근(팔 앞쪽)
                if (lSh != null && lEl != null)
                {
                    Vector3 biL = ArmBicepDir(lSh, lEl, lHa);
                    AddZone(Vector3.Lerp(lSh.position, lEl.position, 0.52f) + biL * (0.035f * s), 0.135f, biL, 0.70f, true);
                }
                if (rSh != null && rEl != null)
                {
                    Vector3 biR = ArmBicepDir(rSh, rEl, rHa);
                    AddZone(Vector3.Lerp(rSh.position, rEl.position, 0.52f) + biR * (0.035f * s), 0.135f, biR, 0.70f, true);
                }
                // 보조근: 좌·우 전완(팔뚝)
                if (lEl != null && lHa != null) AddZone(Vector3.Lerp(lEl.position, lHa.position, 0.42f), 0.105f, torsoFwd, 0.0f, false);
                if (rEl != null && rHa != null) AddZone(Vector3.Lerp(rEl.position, rHa.position, 0.42f), 0.105f, torsoFwd, 0.0f, false);
                break;

            case ExerciseMuscleGroup.LegExtension:
                // 주동근: 좌·우 허벅지 앞쪽(대퇴사두근) 상단·하단
                if (lHip != null && lKn != null)
                {
                    Vector3 quadL = -LegHamstringDir(lHip, lKn, lFt);
                    AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.42f) + quadL * (0.055f * s), 0.175f, quadL, 0.85f, true);
                    AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.74f) + quadL * (0.045f * s), 0.145f, quadL, 0.85f, true);
                }
                if (rHip != null && rKn != null)
                {
                    Vector3 quadR = -LegHamstringDir(rHip, rKn, rFt);
                    AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.42f) + quadR * (0.055f * s), 0.175f, quadR, 0.85f, true);
                    AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.74f) + quadR * (0.045f * s), 0.145f, quadR, 0.85f, true);
                }
                break;

            case ExerciseMuscleGroup.LyingLegCurl:
                // 주동근: 좌·우 허벅지 뒤쪽(햄스트링)
                if (lHip != null && lKn != null)
                {
                    Vector3 hamL = LegHamstringDir(lHip, lKn, lFt);
                    AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.48f) + hamL * (0.055f * s), 0.185f, hamL, 0.85f, true);
                }
                if (rHip != null && rKn != null)
                {
                    Vector3 hamR = LegHamstringDir(rHip, rKn, rFt);
                    AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.48f) + hamR * (0.055f * s), 0.185f, hamR, 0.85f, true);
                }
                // 보조근: 좌·우 종아리 뒤쪽
                if (lKn != null && lFt != null)
                {
                    Vector3 hamL = LegHamstringDir(lHip, lKn, lFt);
                    AddZone(Vector3.Lerp(lKn.position, lFt.position, 0.40f) + hamL * (0.03f * s), 0.135f, hamL, 0.65f, false);
                }
                if (rKn != null && rFt != null)
                {
                    Vector3 hamR = LegHamstringDir(rHip, rKn, rFt);
                    AddZone(Vector3.Lerp(rKn.position, rFt.position, 0.40f) + hamR * (0.03f * s), 0.135f, hamR, 0.65f, false);
                }
                break;

            case ExerciseMuscleGroup.HipAdduction:
                // 주동근: 좌·우 허벅지 안쪽(내전근)
                if (lHip != null && lKn != null)
                {
                    AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.42f) + torsoRight * (0.055f * s), 0.165f, torsoRight, 0.78f, true);
                    AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.70f) + torsoRight * (0.045f * s), 0.135f, torsoRight, 0.78f, true);
                }
                if (rHip != null && rKn != null)
                {
                    AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.42f) - torsoRight * (0.055f * s), 0.165f, -torsoRight, 0.78f, true);
                    AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.70f) - torsoRight * (0.045f * s), 0.135f, -torsoRight, 0.78f, true);
                }
                // 보조근: 골반 하부 안정근
                AddZone(hips.position - torsoUp * (0.04f * s), 0.15f, torsoFwd, 0.0f, false);
                break;

            case ExerciseMuscleGroup.LegPressSquat:
                // 주동근: 좌·우 허벅지 앞쪽(대퇴사두근) + 엉덩이(둔근)
                if (lHip != null && lKn != null)
                {
                    Vector3 quadL = -LegHamstringDir(lHip, lKn, lFt);
                    AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.50f) + quadL * (0.05f * s), 0.185f, quadL, 0.75f, true);
                }
                if (rHip != null && rKn != null)
                {
                    Vector3 quadR = -LegHamstringDir(rHip, rKn, rFt);
                    AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.50f) + quadR * (0.05f * s), 0.185f, quadR, 0.75f, true);
                }
                AddZone(hips.position - torsoRight * (0.085f * s) - torsoFwd * (0.10f * s), 0.165f, -torsoFwd, 0.80f, true);
                AddZone(hips.position + torsoRight * (0.085f * s) - torsoFwd * (0.10f * s), 0.165f, -torsoFwd, 0.80f, true);
                // 보조근: 좌·우 허벅지 뒤쪽 + 종아리
                if (lHip != null && lKn != null)
                {
                    Vector3 hamL = LegHamstringDir(lHip, lKn, lFt);
                    AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.52f) + hamL * (0.05f * s), 0.155f, hamL, 0.70f, false);
                }
                if (rHip != null && rKn != null)
                {
                    Vector3 hamR = LegHamstringDir(rHip, rKn, rFt);
                    AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.52f) + hamR * (0.05f * s), 0.155f, hamR, 0.70f, false);
                }
                break;

            case ExerciseMuscleGroup.StairClimber:
                // 주동근: 엉덩이(둔근) + 좌·우 허벅지 전체
                AddZone(hips.position - torsoRight * (0.085f * s) - torsoFwd * (0.09f * s), 0.165f, -torsoFwd, 0.75f, true);
                AddZone(hips.position + torsoRight * (0.085f * s) - torsoFwd * (0.09f * s), 0.165f, -torsoFwd, 0.75f, true);
                if (lHip != null && lKn != null) AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.50f), 0.18f, torsoFwd, 0.0f, true);
                if (rHip != null && rKn != null) AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.50f), 0.18f, torsoFwd, 0.0f, true);
                // 보조근: 좌·우 종아리
                if (lKn != null && lFt != null) AddZone(Vector3.Lerp(lKn.position, lFt.position, 0.42f), 0.135f, -torsoFwd, 0.45f, false);
                if (rKn != null && rFt != null) AddZone(Vector3.Lerp(rKn.position, rFt.position, 0.42f), 0.135f, -torsoFwd, 0.45f, false);
                break;

            default:
                // 전신 기본: 가슴 + 허벅지
                AddZone(chestCenter, 0.22f, torsoFwd, 0.0f, true);
                if (lHip != null && lKn != null) AddZone(Vector3.Lerp(lHip.position, lKn.position, 0.50f), 0.17f, torsoFwd, 0.0f, false);
                if (rHip != null && rKn != null) AddZone(Vector3.Lerp(rHip.position, rKn.position, 0.50f), 0.17f, torsoFwd, 0.0f, false);
                break;
        }

        // 힘 강도(effort) + 은은한 박동 효과 합산
        float pulse = enablePulse ? (0.07f * Mathf.Sin(Time.time * 4.5f)) : 0f;
        float intensity = Mathf.Clamp01(Mathf.Lerp(baseIntensity, maxIntensity, currentEffort) + pulse);

        mpb.SetFloat(PropIntensity, intensity);
        mpb.SetColor(PropPrimary, primaryMuscleColor);
        mpb.SetColor(PropSecondary, secondaryMuscleColor);
        for (int i = 0; i < 8; i++)
        {
            mpb.SetVector(PropZonePos[i], zonePos[i]);
            mpb.SetVector(PropZoneDir[i], zoneDir[i]);
        }

        for (int i = 0; i < targetRenderers.Length; i++)
        {
            if (targetRenderers[i] == null) continue;
            targetRenderers[i].SetPropertyBlock(mpb);
        }
    }
}
