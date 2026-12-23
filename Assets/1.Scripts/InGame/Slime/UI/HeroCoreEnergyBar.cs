using UnityEngine;
using UnityEngine.UI;

// (2026-12-23 사용자, 테스트 브랜치) 코어 에너지 바 = 용사 체력바 아래 노란 바 (코어 1단계를 받으면 보임)
//   충전 중 = 0 → 꽉 (ElementHeroCores.CORE_COOLDOWN초), 발동 중 = 꽉 → 0 (CORE_ACTIVE초, 밝게 깜빡임)
//   + 몸 주위 속성 입자(EffectType.CoreAura*)를 용사에 붙임, 발동 중엔 크게
//   씬 오브젝트 = Tools/InGame/Add Core Energy Bar To Slime Health (HealthCanvas에 붙고 root·fill 연결, 위치·크기는 씬에서 수정)
public class HeroCoreEnergyBar : MonoBehaviour
{
    public GameObject root;  // 바 전체 (배경). 코어가 없으면 숨김
    public Image fill;       // Filled 이미지
    public Color chargeColor = new Color(0.85f, 0.68f, 0.12f, 1f);
    public Color activeColor = new Color(1f, 0.92f, 0.3f, 1f);
    public float auraScale = 1f, auraActiveScale = 1.4f;

    FxEffect aura;
    string auraElement;
    bool auraMissing; // 이 속성 입자 프리팹이 없음 (Use Core Aura Effects 전) → 다시 찾지 않음

    void Start()
    {
        if (root == null || fill == null)
            Debug.LogWarning("[HeroCoreEnergyBar] root·fill 연결 없음 → Tools/InGame/Add Core Energy Bar To Slime Health");
    }

    void LateUpdate()
    {
        ElementCoreHeroCore core = ElementHeroCores.Core;
        bool show = core != null;
        if (root != null && root.activeSelf != show)
            root.SetActive(show);
        UpdateAura(core);
        if (!show || fill == null)
            return;
        fill.fillAmount = core.EnergyFill;
        if (core.IsCoreActive)
        {
            float k = 0.75f + 0.25f * Mathf.Sin(Time.time * 12f);
            fill.color = Color.Lerp(chargeColor, activeColor, k);
        }
        else
            fill.color = chargeColor;
    }

    void UpdateAura(ElementCoreHeroCore core)
    {
        string element = core != null ? core.Element : null;
        if (element != auraElement)
        {
            StopAura();
            auraElement = element;
            auraMissing = false;
        }
        Slime slime = Slime.Instance;
        if (core == null || slime == null || EffectManager.Instance == null || auraMissing)
            return;
        if (aura == null || !aura.gameObject.activeInHierarchy || aura.FollowTarget == null)
        {
            EffectType? type = AuraType(element);
            if (type == null)
                return;
            aura = EffectManager.Instance.GetEffect(type.Value) as FxEffect;
            if (aura == null)
            {
                auraMissing = true;
                return;
            }
            Transform target = slime.bodyCenterTr != null ? slime.bodyCenterTr : slime.transform;
            aura.PlayFollow(target, 0f);
        }
        float s = core.IsCoreActive ? auraActiveScale : auraScale;
        aura.transform.localScale = Vector3.Lerp(aura.transform.localScale, Vector3.one * s, Time.deltaTime * 8f);
    }

    void StopAura()
    {
        if (aura != null && aura.gameObject.activeInHierarchy)
            aura.Stop();
        aura = null;
    }

    void OnDisable() => StopAura();

    static EffectType? AuraType(string element) => element switch
    {
        ElementHeroCores.FIRE => EffectType.CoreAuraFire,
        ElementHeroCores.WIND => EffectType.CoreAuraWind,
        ElementHeroCores.EARTH => EffectType.CoreAuraEarth,
        ElementHeroCores.ICE => EffectType.CoreAuraIce,
        ElementHeroCores.LIGHTNING => EffectType.CoreAuraLightning,
        ElementHeroCores.METAL => EffectType.CoreAuraMetal,
        _ => (EffectType?)null,
    };
}
