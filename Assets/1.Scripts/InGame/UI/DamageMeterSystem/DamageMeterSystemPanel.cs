using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 피해 집계 한 줄: 썸네일 + 바(1위 대비) + 피해량 + 비율(전체 대비). 미니언·슬라임 공용 (2026-11-27 슬라임 줄 추가)
// nameText·detailText는 선택 (결과 화면 줄에만 있음, 비우면 건너뜀)
public class DamageMeterSystemPanel : MonoBehaviour
{
    public Image thumImage;
    public Slider slider;        // 로비 미니언 경험치 바와 같은 Slider_02_Orange (조작 불가)
    public TMP_Text damageText;
    public TMP_Text percentText;
    public TMP_Text nameText;    // 이름 (용사 이름·미니언 이름)
    public TMP_Text detailText;  // 슬라임 = "스킬 N%"
    [Tooltip("(2026-12-14) 결과 화면 MVP 마크 (썸네일 위 왕관 + MVP 글씨). 피해 집계 창 줄은 비워 둠. 만들기 = 메뉴 Tools/InGame/Add MVP Mark To Result Damage Row")]
    public GameObject mvpMark;

    Sprite thum;

    // (2026-12-14 사용자) 결과 화면 피해 1위 미니언 표시. 켤 때 통 튀어나옴 (실제 시간)
    public void SetMvp(bool on)
    {
        if (mvpMark == null)
            return;
        mvpMark.SetActive(on);
        if (!on)
            return;
        Transform t = mvpMark.transform;
        t.DOKill();
        t.localScale = Vector3.zero;
        t.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetDelay(0.25f).SetUpdate(true).SetLink(mvpMark);
    }

    public void SetData(DamageMeterSystem.Entry entry, double maxDamage, double totalDamage)
    {
        if (thum != entry.thum)
        {
            thum = entry.thum;
            if (thumImage != null)
                thumImage.SetThum(entry.thum);
        }
        if (nameText != null)
            nameText.text = entry.name;
        if (detailText != null)
        {
            detailText.gameObject.SetActive(!string.IsNullOrEmpty(entry.detail));
            detailText.text = entry.detail;
        }

        double damage = entry.damage;
        if (slider != null)
            slider.value = maxDamage > 0 ? (float)(damage / maxDamage) : 0f;
        if (damageText != null)
            damageText.text = FormatDamage(damage);
        if (percentText != null)
            percentText.text = totalDamage > 0 ? $"{damage / totalDamage * 100:0}%" : "0%";
    }

    // 1234 → 1234, 12345 → 12.3K, 1234567 → 1.2M
    public static string FormatDamage(double damage)
    {
        if (damage >= 1_000_000_000) return $"{damage / 1_000_000_000:0.#}B";
        if (damage >= 1_000_000) return $"{damage / 1_000_000:0.#}M";
        if (damage >= 10_000) return $"{damage / 1_000:0.#}K";
        return $"{damage:0}";
    }
}
