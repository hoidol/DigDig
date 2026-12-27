using System;
using UnityEngine;

// (2026-12-13 사용자) 멀티 판 빠른 채팅: 정해 둔 문구(번역 key) 6개 + 이모티콘 중 하나를 보냄 (자유 입력 없음 → 욕설 걸러내기 필요 없음)
// - 서버 = 내 자리 players/{uid}/chat = "{보낸 서버 시각 ms}|{id}" (같은 말을 또 보내도 시각이 달라 바뀜으로 보임)
// - id = "P1"~"P6" (문구 Multi_Chat_1~6) / "E1"~"E14" (이모티콘 = MultiPlayersPanel.emojis 순서 = EMOJI_NAMES 순서)
// - (2026-12-27 사용자) 메뉴·봇은 슬라임 이모지 6개(E9~E14, Resources/Emoji/1~6)만 씀. 예전 E1~E8(2.Sprites/emoji)은 옛 버전이 보낸 말을 보여 주려고 남김
//   (옛 버전은 E9부터를 몰라서 말풍선을 안 띄움)
// - 보내기 간격 COOLDOWN_SEC, 말풍선 표시 BUBBLE_SEC (MultiChatBubble)
public static class MultiChat
{
    public const int PHRASE_COUNT = 6;
    public const float COOLDOWN_SEC = 2f;
    public const float BUBBLE_SEC = 3f;
    // 이모티콘 그림 이름 (0~7 = 2.Sprites/emoji/{이름}.png, 8부터 = Resources/Emoji/{이름}.png). 순서 = id 번호 → 바꾸면 다른 버전과 엇갈리니 뒤에만 추가
    public static readonly string[] EMOJI_NAMES = { "hi", "clap", "reallyhappy", "crying", "burning", "thinking", "please", "skull",
        "1", "2", "3", "4", "5", "6" }; // 인사 · 웃음 · 박수 · 놀람 · 불타오름 · 하품
    public const int MENU_EMOJI_START = 8; // 메뉴에 보이는 첫 이모티콘 번호(0부터)
    public static int MenuEmojiCount => EMOJI_NAMES.Length - MENU_EMOJI_START;

    public static event Action<string> Sent; // 내가 보낸 id (내 말풍선)
    static float lastSentAt = -999f;

    public static string PhraseId(int i) => $"P{i + 1}";
    public static string EmojiId(int i) => $"E{i + 1}";
    public static string PhraseKey(int i) => $"Multi_Chat_{i + 1}";

    public static bool CanSend => Time.unscaledTime - lastSentAt >= COOLDOWN_SEC;

    public static bool Send(string id)
    {
        if (!CanSend || string.IsNullOrEmpty(id) || !MultiMatchManager.Exists)
            return false;
        lastSentAt = Time.unscaledTime;
        MultiMatchManager.Instance.SendChat($"{MultiMatchManager.Instance.ServerNowMs}|{id}");
        Sent?.Invoke(id);
        return true;
    }

    // "시각|id" → id (형식이 다르면 null)
    public static string ParseId(string chat)
    {
        if (string.IsNullOrEmpty(chat))
            return null;
        int bar = chat.IndexOf('|');
        return bar > 0 && bar < chat.Length - 1 ? chat.Substring(bar + 1) : null;
    }

    // id → 문구 번호(0부터) 또는 이모티콘 번호(0부터). 아니면 둘 다 -1
    public static void Decode(string id, out int phrase, out int emoji)
    {
        phrase = emoji = -1;
        if (string.IsNullOrEmpty(id) || id.Length < 2 || !int.TryParse(id.Substring(1), out int n) || n < 1)
            return;
        if (id[0] == 'P' && n <= PHRASE_COUNT) phrase = n - 1;
        else if (id[0] == 'E' && n <= EMOJI_NAMES.Length) emoji = n - 1;
    }

    // 봇이 가끔 보내는 말 (가짜 서버·기록 재생 봇)
    public static string RandomId(System.Random rng)
    {
        int n = rng.Next(PHRASE_COUNT + MenuEmojiCount);
        return n < PHRASE_COUNT ? PhraseId(n) : EmojiId(MENU_EMOJI_START + n - PHRASE_COUNT);
    }
}
