using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-07) 업적 창: 탭 [스테이지][용사][미니언] + 3열 그리드(content). 칸 = 씬의 템플릿(cellTemplate, 꺼 둠) 1개를 업적 수만큼 복사
//   → 칸 모양은 템플릿을 고치면 전부 바뀜. 씬 생성 = 메뉴 Tools/Lobby/Add AchievementCanvas To Lobby Scene
public class AchievementCanvas : CanvasUI<AchievementCanvas>
{
    public AchievementCategoryTapButton[] tabButtons;
    public RectTransform content;        // 칸이 놓일 곳 (GridLayoutGroup 3열)
    public AchievementCell cellTemplate; // 꺼 둔 템플릿

    public AchievementTab SelectedTab { get; private set; } = AchievementTab.Stage;
    readonly List<AchievementCell> cells = new List<AchievementCell>();

    void OnEnable()
    {
        GameEventBus.Subscribe<UpdateAchievementEvent>(OnUpdateAchievementEvent);
    }

    void OnDisable()
    {
        GameEventBus.Unsubscribe<UpdateAchievementEvent>(OnUpdateAchievementEvent);
    }

    void OnUpdateAchievementEvent(UpdateAchievementEvent e) => UpdateCanvas();

    public override void OpenCanvas(Action closeCallback = null)
    {
        base.OpenCanvas(closeCallback);
        SelectTab(AchievementTab.Stage);
    }

    public void SelectTab(AchievementTab tab)
    {
        SelectedTab = tab;
        List<AchievementEntry> entries = AchievementManager.GetEntries(tab);
        EnsureCells(entries.Count);
        for (int i = 0; i < cells.Count; i++)
        {
            bool active = i < entries.Count;
            cells[i].gameObject.SetActive(active);
            if (active)
                cells[i].Set(entries[i]);
        }
        UpdateCanvas();
    }

    public void UpdateCanvas()
    {
        foreach (AchievementCell cell in cells)
            if (cell.gameObject.activeSelf)
                cell.UpdateCell();
        if (tabButtons != null)
            foreach (AchievementCategoryTapButton b in tabButtons)
                if (b != null)
                    b.UpdateButton(SelectedTab);
    }

    void EnsureCells(int count)
    {
        if (cellTemplate == null || content == null)
        {
            if (count > 0)
                Debug.LogWarning("[AchievementCanvas] cellTemplate·content 연결 없음 — 메뉴 Tools/Lobby/Add AchievementCanvas To Lobby Scene");
            return;
        }
        cellTemplate.gameObject.SetActive(false);
        while (cells.Count < count)
        {
            AchievementCell cell = Instantiate(cellTemplate, content);
            cell.name = $"AchievementCell_{cells.Count}";
            cells.Add(cell);
        }
    }
}
