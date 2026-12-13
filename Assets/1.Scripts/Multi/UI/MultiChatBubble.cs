using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-13 사용자) 빠른 채팅 말풍선 (MultiChat): 문구면 글씨, 이모티콘이면 그림. BUBBLE_SEC 뒤 저절로 꺼짐
// 씬(MultiGameUI PlayersPanel)에 꺼 둔 오브젝트로 둠: 줄마다(MultiStatusRow.chatBubble) · 목록을 접었을 때 최근 말(latestBubble, 이름 포함) · 내 말(myBubble)
public class MultiChatBubble : MonoBehaviour
{
    public TMP_Text nameText;   // 보낸 사람 (선택)
    public TMP_Text text;       // 문구
    public Image emoji;         // 이모티콘
    float hideAt;

    public void Show(string sender, string id, Sprite[] emojis)
    {
        MultiChat.Decode(id, out int phrase, out int emojiIdx);
        if (phrase < 0 && emojiIdx < 0)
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
            text.gameObject.SetActive(phrase >= 0);
            if (phrase >= 0)
                text.text = TranslateManager.GetText(MultiChat.PhraseKey(phrase));
        }
        if (emoji != null)
        {
            emoji.gameObject.SetActive(sprite != null);
            emoji.sprite = sprite;
        }
        hideAt = Time.unscaledTime + MultiChat.BUBBLE_SEC;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide() => gameObject.SetActive(false);

    void Update()
    {
        if (Time.unscaledTime >= hideAt)
            gameObject.SetActive(false);
    }
}
