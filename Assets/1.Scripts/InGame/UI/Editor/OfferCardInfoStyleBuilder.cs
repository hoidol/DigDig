using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-11 사용자) wave 카드(미니언 오퍼)를 누르면 뜨는 미니언 설명 말풍선(MinionOfferCardInfo/Panel)을
//   스킬 설명 말풍선 2번(SkillTooltip_2_Header)과 같은 모양으로: 위 어두운 제목 띠(이름 · 공격 타입 · 형태) + 금색 밑줄 / 아래 설명 / 아래 꼬리(카드 쪽)
//   InGame 씬을 열고 메뉴 실행 → 예전 Panel을 지우고 새 Panel(같은 폭 640)로 바꾸고 nameText·descText 연결 → 씬 저장
public static class OfferCardInfoStyleBuilder
{
    const float WIDTH = 640f;

    [MenuItem("Tools/InGame/Restyle Offer Card Info (Header Tooltip)")]
    public static void Restyle()
    {
        UiKit.ClearCache();
        var info = Object.FindFirstObjectByType<MinionOfferCardInfo>(FindObjectsInactive.Include);
        if (info == null)
        {
            Debug.LogWarning("[OfferCardInfoStyle] 열린 씬에 MinionOfferCardInfo가 없음 (InGame 씬을 여세요)");
            return;
        }
        RectTransform old = info.panel;
        int sibling = old != null ? old.GetSiblingIndex() : info.transform.childCount;

        RectTransform panel = UiKit.Node(info.transform, "Panel");
        Undo.RegisterCreatedObjectUndo(panel.gameObject, "Restyle Offer Card Info");
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0f); // 코드도 카드 위 가운데 기준으로 놓음
        panel.sizeDelta = new Vector2(WIDTH, 180);
        SkillTooltipCandidates.HeaderTooltip(panel, "NameText", "DescText", 40, 30, out TMP_Text name, out TMP_Text desc);
        panel.SetSiblingIndex(sibling);

        Undo.RecordObject(info, "Restyle Offer Card Info");
        info.panel = panel;
        info.nameText = name;
        info.descText = desc;
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);
        panel.gameObject.SetActive(false); // 카드를 누를 때만 켜짐
        EditorUtility.SetDirty(info);
        EditorSceneManager.MarkSceneDirty(info.gameObject.scene);
        Selection.activeGameObject = panel.gameObject;
        Debug.Log("[OfferCardInfoStyle] MinionOfferCardInfo/Panel = 제목 띠 말풍선으로 교체 (씬 저장은 직접)");
    }
}
