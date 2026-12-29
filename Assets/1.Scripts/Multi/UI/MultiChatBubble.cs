using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-13 사용자) 빠른 채팅 말풍선 (MultiChat): 문구면 글씨, 이모티콘이면 그림. BUBBLE_SEC 뒤 저절로 꺼짐
// 씬(MultiGameUI PlayersPanel)에 꺼 둔 오브젝트로 둠: 줄마다(MultiStatusRow.chatBubble) · 목록을 접었을 때 최근 말(latestBubble, 이름 포함) · 내 말(myBubble)
// (2026-12-29 사용자) 운영자 문장("T:…") = 쓴 그대로 ADMIN_BUBBLE_SEC 동안. "디스코드"/"discord"가 있으면 말풍선을 눌러 디스코드 열기
//   (보낸 사람 확인은 넘겨주는 쪽에서 MultiChat.ParseId(chat, uid)로)
public class MultiChatBubble : MonoBehaviour, IPointerClickHandler
{
    public TMP_Text nameText;   // 보낸 사람 (선택)
    public TMP_Text text;       // 문구
    public Image emoji;         // 이모티콘
    float hideAt;
    bool discordLink;
    TextWrappingModes? defaultWrap;
    bool? defaultRaycast;

    public void Show(string sender, string id, Sprite[] emojis)
    {
        string adminText = MultiChat.AdminText(id);
        MultiChat.Decode(id, out int phrase, out int emojiIdx);
        if (adminText == null && phrase < 0 && emojiIdx < 0)
            return;
        Sprite sprite = emojiIdx >= 0 && emojis != null && emojiIdx < emojis.Length ? emojis[emojiIdx] : null;
        if (emojiIdx >= 0 && sprite == null)
            return;
        if (nameText != null)
        {
            nameText.gameObject.SetActive(!string.IsNullOrEmpty(sender));
            nameText.text = sender ?? "";
        }
        if (text != null)
        {
            bool hasText = phrase >= 0 || adminText != null;
            text.gameObject.SetActive(hasText);
            if (adminText != null)
                text.text = adminText;
            else if (phrase >= 0)
                text.text = TranslateManager.GetText(MultiChat.PhraseKey(phrase));
            // 운영자 문장은 길 수 있어 줄바꿈 (빠른 문구는 씬 설정 그대로 한 줄)
            if (defaultWrap == null)
                defaultWrap = text.textWrappingMode;
            text.textWrappingMode = adminText != null ? TextWrappingModes.Normal : defaultWrap.Value;
        }
        if (emoji != null)
        {
            emoji.gameObject.SetActive(sprite != null);
            emoji.sprite = sprite;
        }
        discordLink = MultiChat.HasDiscord(adminText);
        // 디스코드 말풍선만 눌림 (평소엔 뒤 버튼을 가리지 않게 씬 설정 그대로)
        Graphic bg = GetComponent<Graphic>();
        if (bg != null)
        {
            if (defaultRaycast == null)
                defaultRaycast = bg.raycastTarget;
            bg.raycastTarget = discordLink || defaultRaycast.Value;
        }
        hideAt = Time.unscaledTime + (adminText != null ? MultiChat.ADMIN_BUBBLE_SEC : MultiChat.BUBBLE_SEC);
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide() => gameObject.SetActive(false);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (discordLink)
            MultiChat.OpenDiscord();
    }

    void Update()
    {
        if (Time.unscaledTime >= hideAt)
            gameObject.SetActive(false);
    }
}
