using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 미니언을 누르면 뜨는 정보 창(AllySettingPanel)의 장비 줄: 끼운 장비 아이콘 + 이름(같은 장비 = ×N)
//   씬 오브젝트 = 메뉴 Tools/UI/AllySettingPanel/Add Minion Gear Row To Open Scene (칸 템플릿 1개를 복사해 씀, 모양·자리는 에디터에서)
//   칸을 누르면 그 장비 설명 토스트 (잘 맞으면 잘 맞음 줄도). 장비가 없거나 슬라임이면 줄 숨김
public class MinionGearInfoPanel : MonoBehaviour
{
    public GameObject root;            // 켜고 끄는 묶음 (비우면 이 오브젝트)
    public MinionGearSlot slotTemplate; // 꺼 둔 칸 템플릿
    public Transform slotParent;       // 칸이 들어갈 곳 (비우면 템플릿의 부모)

    readonly List<MinionGearSlot> slots = new List<MinionGearSlot>();

    GameObject Root => root != null ? root : gameObject;

    public void SetMinion(Minion minion)
    {
        if (minion == null || !MinionGearSystem.HasGear(minion) || slotTemplate == null)
        {
            if (slotTemplate == null && minion != null && MinionGearSystem.HasGear(minion))
                Debug.LogWarning("[MinionGearInfoPanel] slotTemplate 연결 없음 → 메뉴 Tools/UI/AllySettingPanel/Add Minion Gear Row To Open Scene");
            Root.SetActive(false);
            return;
        }
        // 같은 장비는 한 칸 (×N)
        var order = new List<MinionGearData>();
        var counts = new Dictionary<MinionGearData, int>();
        foreach (MinionGearData g in minion.gears)
        {
            if (g == null)
                continue;
            if (!counts.ContainsKey(g))
            {
                counts[g] = 0;
                order.Add(g);
            }
            counts[g]++;
        }
        Transform parent = slotParent != null ? slotParent : slotTemplate.transform.parent;
        slotTemplate.gameObject.SetActive(false);
        while (slots.Count < order.Count)
        {
            MinionGearSlot s = Instantiate(slotTemplate, parent);
            s.name = $"GearSlot_{slots.Count}";
            slots.Add(s);
        }
        for (int i = 0; i < slots.Count; i++)
        {
            bool active = i < order.Count;
            slots[i].gameObject.SetActive(active);
            if (active)
                slots[i].Set(minion, order[i], counts[order[i]]);
        }
        Root.SetActive(true);
    }
}
