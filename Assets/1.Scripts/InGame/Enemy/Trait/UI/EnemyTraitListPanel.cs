using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 적 특성 목록 칸 (로비 "이번 판 적 특성"(적 그림 + 설명) · 인게임 적 정보 공용)
// 씬에 템플릿 줄(rowTemplate) 1개를 두고 모자라면 복사. 만들기 = 메뉴
//   Tools/InGame/Add Enemy Trait List To WaveEnemyInfoPanel · Tools/Lobby/Add Enemy Trait Preview To Battle Canvas
public class EnemyTraitListPanel : MonoBehaviour
{
    // 로비 적 그림 = Resources/Icons/EnemyTrait/Enemy_{스테이지 order} → 없으면 Enemy (만들기 = 메뉴 Tools/Enemy/Capture Enemy Trait Image, 다른 그림으로 바꿔도 됨)
    public const string ENEMY_IMAGE_PATH = "Icons/EnemyTrait/Enemy";

    public TMP_Text titleText;        // 비워도 됨 (글씨는 씬 TranslateText)
    public Image enemyImage;          // 특성 붙은 적 그림 (비워도 됨, 로비만)
    public EnemyTraitRow rowTemplate; // 첫 줄 = 템플릿
    public GameObject emptyObj;       // 특성이 없을 때 보이는 "특성 없음" (비워도 됨)
    public bool hideWhenEmpty = true; // 특성이 없으면 칸 전체를 숨김

    readonly List<EnemyTraitRow> rows = new List<EnemyTraitRow>();

    public static Sprite LoadEnemySprite(int stageOrder)
        => Resources.Load<Sprite>($"{ENEMY_IMAGE_PATH}_{stageOrder}") ?? Resources.Load<Sprite>(ENEMY_IMAGE_PATH);

    // traits = 이번 판 특성 (1~2개)
    public void Show(IList<EnemyTraitType> traits, Sprite enemySprite = null)
    {
        if (rowTemplate == null)
        {
            Debug.LogWarning($"[EnemyTraitListPanel] {name}: rowTemplate 연결 없음");
            return;
        }
        if (rows.Count == 0)
            rows.Add(rowTemplate);

        var entries = new List<EnemyTraitData>();
        if (traits != null)
            foreach (EnemyTraitType t in traits)
            {
                EnemyTraitData d = EnemyTraitDataTable.Get(t);
                if (d != null && !entries.Contains(d))
                    entries.Add(d);
            }

        while (rows.Count < entries.Count)
        {
            EnemyTraitRow row = Instantiate(rowTemplate, rowTemplate.transform.parent);
            row.name = $"{rowTemplate.name} ({rows.Count})";
            rows.Add(row);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            bool on = i < entries.Count;
            rows[i].gameObject.SetActive(on);
            if (on)
                rows[i].Set(entries[i]);
        }

        bool empty = entries.Count == 0;
        if (enemyImage != null)
        {
            enemyImage.sprite = enemySprite;
            enemyImage.gameObject.SetActive(enemySprite != null && !empty);
        }
        if (emptyObj != null)
            emptyObj.SetActive(empty);
        gameObject.SetActive(!(empty && hideWhenEmpty));
    }
}
