using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lobby
{
    // (2026-12-01) 해금 창 (미니언·용사 공용, 이전 이름 MinionUnlockedCanvas)
    // 로비 레벨업 창(UserLevelUpCanvas)을 닫은 뒤, 그 레벨에 해금된 미니언·용사를 한 창에 보여 줌
    // 씬 오브젝트 = Lobby 씬 UnlockedCanvas (LevelUpCanvas 복사, 메뉴 Tools/Lobby/Add Unlocked Canvas To Lobby Scene)
    // 칸 = cardTemplate(꺼 둠)을 해금 수만큼 복사 (하위 Thum · NameText · StateText). 자동 = "획득!" / 인앱 = "구매 가능"
    // 제목 = 미니언만 "미니언 해금!" · 용사만 "용사 해금!" · 섞이면 "새 동료 해금!"
    public class UnlockedCanvas : CanvasUI<UnlockedCanvas>
    {
        public enum Kind { Minion, Hero }

        public struct Entry
        {
            public Kind kind;
            public string key;
            public Entry(Kind kind, string key) { this.kind = kind; this.key = key; }
        }

        [Tooltip("칸을 놓을 부모 (가로 줄)")]
        public Transform cardContainer;
        [Tooltip("칸 템플릿 (꺼 둠, 하위 Thum Image · NameText · StateText)")]
        public GameObject cardTemplate;
        [Tooltip("제목 글씨 (TranslateText, key를 내용에 맞게 바꿈)")]
        public TranslateText titleText;

        readonly List<GameObject> cards = new List<GameObject>();

        protected override void PlayOpenSound()
        {
            SoundManager.Play(SFXType.UserLevelUp);
        }

        // entries가 비면 열지 않고 바로 closeCallback
        public void Open(IList<Entry> entries, Action closeCallback = null)
        {
            if (entries == null || entries.Count == 0)
            {
                closeCallback?.Invoke();
                return;
            }
            if (cardContainer == null || cardTemplate == null)
            {
                Debug.LogWarning("[UnlockedCanvas] cardContainer·cardTemplate 연결 없음 (메뉴 Tools/Lobby/Add Unlocked Canvas To Lobby Scene)");
                closeCallback?.Invoke();
                return;
            }
            cardTemplate.SetActive(false);
            bool hasMinion = false, hasHero = false;
            for (int i = 0; i < entries.Count; i++)
            {
                if (i >= cards.Count)
                    cards.Add(Instantiate(cardTemplate, cardContainer));
                FillCard(cards[i], entries[i]);
                cards[i].SetActive(true);
                hasMinion |= entries[i].kind == Kind.Minion;
                hasHero |= entries[i].kind == Kind.Hero;
            }
            for (int i = entries.Count; i < cards.Count; i++)
                cards[i].SetActive(false);
            if (titleText != null)
            {
                titleText.key = hasMinion && hasHero ? "Unlocked_Title_Both" : hasHero ? "Unlocked_Title_Hero" : "MinionUnlocked_Title";
                titleText.UpdatePanel();
            }
            OpenCanvas(closeCallback);
        }

        static void FillCard(GameObject card, Entry e)
        {
            Sprite sprite;
            string name;
            bool owned;
            if (e.kind == Kind.Hero)
            {
                AbilityData heroCard = HeroCollectionContainer.GetHeroCard(e.key);
                sprite = heroCard != null ? heroCard.thum : null;
                name = heroCard != null && !string.IsNullOrEmpty(heroCard.title) ? heroCard.title : e.key;
                owned = UserDataManager.Instance.userHeroManager.IsOwned(e.key);
            }
            else
            {
                MinionData data = MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(e.key) : null;
                sprite = data != null ? data.thum : null;
                name = data != null ? data.Title : e.key;
                owned = UserDataManager.Instance.userMinionManager.GetUserMinion(e.key).own;
            }
            Image thum = FindChild<Image>(card, "Thum");
            if (thum != null)
            {
                thum.sprite = sprite;
                thum.enabled = sprite != null;
            }
            TMP_Text nameText = FindChild<TMP_Text>(card, "NameText");
            if (nameText != null)
                nameText.text = name;
            TMP_Text stateText = FindChild<TMP_Text>(card, "StateText");
            if (stateText != null)
                stateText.text = TranslateManager.GetText(owned ? "MinionUnlocked_Owned" : "MinionUnlocked_Buyable");
        }

        static T FindChild<T>(GameObject root, string name) where T : Component
        {
            foreach (T c in root.GetComponentsInChildren<T>(true))
                if (c.name == name)
                    return c;
            return null;
        }
    }
}
