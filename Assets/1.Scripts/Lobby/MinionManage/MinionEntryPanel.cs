using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Lobby
{
    // 미니언 관리 화면의 미니언 칸 (2026-11-24 Growth1MinionEntryPanel 통합)
    // 보유 / 구매 가능(유저 레벨 도달) / 잠김(레벨 미달) 상태마다 씬에서 연결한 오브젝트를 켜고 끔 (ownedObject·lockedObject, 2026-12-05 buyableObject 삭제 = 구매는 상점에서)
    // 카드 어디를 눌러도 정보 창이 열리도록 칸 루트에서 클릭을 받는다.
    // (썸네일 버튼이 받는 클릭은 그 버튼이 처리하고, 카드 틀·글씨 등 나머지 영역의 클릭이 여기로 올라온다)
    public class MinionEntryPanel : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
            // 스크롤 드래그 끝에 오는 클릭은 무시
            if (eventData.dragging)
                return;
            OnClickedPanel();
        }

        public MinionPanel minionPanel;
        public MinionData minionData;
        public  UserMinion userMinion;
        public void SetData(MinionData minionData)
        {
            this.minionData = minionData;
            if(minionData == null)
            {
                gameObject.SetActive(false);
                return;
            }
            gameObject.SetActive(true);
            userMinion = UserDataManager.Instance.userMinionManager.GetUserMinion(minionData.key); 
            if(minionPanel == null)
            {
                Debug.Log("MinionEntryPanel if(minionPanel == null)");
            }
            minionPanel.SetData(minionData);
        }

        
        void Awake()
        {
            if (useButton != null)
                useButton.onClick.AddListener(OnClickedUse);
        }

        // [사용하기] → 장착 창. 장착하면 관리 화면 갱신
        public void OnClickedUse()
        {
            if (minionData == null || userMinion == null || !userMinion.own)
                return;
            MinionEquipCanvas.Instance.OpenCanvas(userMinion, () => LobbyManager.Instance.GetLobbyCanvas(LobbyState.Minion).UpdateCanvas());
        }

        // (2026-12-01) 미니언 관리 화면에서는 결제·해금하지 않음 → 어떤 상태든 정보 창만
        public void OnClickedPanel()
        {
            if (minionData == null)
                return;
            MinionInfoCanvas.Instance.OpenCanvas(minionData);
        }

        // ---- 구매 상태 표시 (2026-11-24): 씬에서 직접 만든 오브젝트를 연결. 비운 칸은 건너뜀 (실행 중 생성 없음) ----
        [Header("상태별로 켜지는 오브젝트")]
        [Tooltip("보유일 때만 켜짐 (선택)")]
        public GameObject ownedObject;
        [Tooltip("잠김(유저 레벨 미달)일 때만 켜짐. 자물쇠 등")]
        [UnityEngine.Serialization.FormerlySerializedAs("unownPanel")]
        public GameObject lockedObject;
        [Tooltip("(2026-12-05) 잠김 칸 미니언 그림 (UnownObject/Thum, 검은색). 만들기 = 메뉴 Tools/Lobby/Add Locked Thum To Minion Entries")]
        public Image lockedThumImage;
        [Header("사용 (2026-12-05)")]
        [Tooltip("[사용하기] 버튼 (OwnedObject/UseButton): 보유 + 미사용일 때만, 누르면 장착 창(MinionEquipCanvas). 연결 = 메뉴 Tools/Lobby/Connect Minion Entry Use Button")]
        public Button useButton;
        [Tooltip("[사용중] 표시 (OwnedObject/Using): 보유 + 사용 중일 때만")]
        public GameObject usingObject;
        [Tooltip("(2026-12-24) 사용 중일 때 usingObject와 함께 켤 것 (카드 자체를 장착 모양으로: 금색 카드 바탕·이름 바 등, 카드 Mask 안에 있어 따로 둠)")]
        public GameObject[] usingExtraObjects;

        [Header("글씨·아이콘")]
        [Tooltip("해금 가능일 때 \"광고\" / 유료 가격 글씨")]
        public TMP_Text priceText;
        [Tooltip("해금 방식 아이콘 (광고 = Icons/Currency/Ad, 유료 = Icons/Currency/InApp)")]
        public Image currencyIcon;
        [Tooltip("해금 레벨 \"Lv.N\" (잠김일 때, 번역 Minion_UnlockLevel) · 유료 미니언이면 \"상점 구매\" (Hero_ShopBuy)")]
        public TMP_Text unlockLevelText;
        public Color priceColor = Color.white;
        [Tooltip("(2026-12-05) 캐릭터 특징 작은 글씨 \"공격형 · 단일\" (MinionData.RoleDisplay = Roles 열 + Json/MinionRoleData.csv). 만들기 = 메뉴 Tools/Lobby/Add Minion Role Text To Entries")]
        public TMP_Text roleText;

        public MinionBuyState BuyState { get; private set; }

        public void UpdatePanel()
        {
            if(minionData ==null)
            {
                gameObject.SetActive(false);
                return;
            }
            gameObject.SetActive(true);

            BuyState = UserDataManager.Instance.userMinionManager.GetBuyState(minionData.key);
            userMinion = UserDataManager.Instance.userMinionManager.GetUserMinion(minionData.key);
            bool owned = BuyState == MinionBuyState.Owned;
            // (2026-12-01) 미보유는 모두 잠금 표시 (유료도 여기선 결제 안 함): 자물쇠 + 검은 그림, 레벨로 잠긴 미니언만 "Lv.N"
            SetActive(ownedObject, owned);
            SetActive(lockedObject, !owned);
            minionPanel.SetData(minionData);
            UpdateRoleText();
            bool equipping = owned && userMinion != null && userMinion.Equiping;
            if (useButton != null)
                SetActive(useButton.gameObject, owned && !equipping);
            SetActive(usingObject, equipping);
            if (usingExtraObjects != null)
                foreach (GameObject go in usingExtraObjects)
                    SetActive(go, equipping);
            if (lockedThumImage != null && !owned)
            {
                lockedThumImage.sprite = minionData.thum;
                lockedThumImage.preserveAspect = true;
                lockedThumImage.color = Color.black;
            }
            if (minionPanel.thumImge != null)
                minionPanel.thumImge.color = owned ? Color.white : Color.black;

            if (unlockLevelText != null)
            {
                // (2026-12-24 사용자) 유료(광고·인앱) 미니언 = "상점 구매" (용사 칸과 같은 번역 Hero_ShopBuy), 레벨로 잠긴 무료 미니언 = "Lv.N"
                bool showShop = !owned && IsPaid;
                bool showLevel = !owned && !IsPaid && BuyState == MinionBuyState.Locked;
                unlockLevelText.gameObject.SetActive(showShop || showLevel);
                if (showShop)
                    unlockLevelText.text = TranslateManager.GetText("Hero_ShopBuy");
                else if (showLevel)
                    unlockLevelText.text = string.Format(TranslateManager.GetText("Minion_UnlockLevel"), UserMinionManager.GetUnlockLevel(minionData.key));
            }
        }

        public const bool SHOW_ROLE_TEXT = false;

        void UpdateRoleText()
        {
            if (roleText == null)
                return;
            // (2026-12-11 사용자) 특징 글씨는 일단 화면에 안 보임 → 다시 보이게 하려면 SHOW_ROLE_TEXT = true
            if (!SHOW_ROLE_TEXT)
            {
                roleText.gameObject.SetActive(false);
                return;
            }
            string text = minionData != null ? minionData.RoleDisplay : "";
            roleText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            roleText.text = text;
        }

        // 유료(광고·인앱) 해금 미니언
        public bool IsPaid => minionData != null && minionData.unlockType != UnitUnlockType.Auto;

        // 화면 정렬: 보유 0 → 레벨로 잠김 1 → 유료 2
        public int SortGroup => BuyState == MinionBuyState.Owned ? 0 : IsPaid ? 2 : 1;

        static void SetActive(GameObject obj, bool active)
        {
            if (obj != null && obj.activeSelf != active)
                obj.SetActive(active);
        }
    }
}
