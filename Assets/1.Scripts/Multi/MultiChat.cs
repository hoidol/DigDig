using System;
using UnityEngine;

// (2026-12-13 사용자) 멀티 판 빠른 채팅: 정해 둔 문구(번역 key) 6개 + 이모티콘 중 하나를 보냄 (자유 입력 없음 → 욕설 걸러내기 필요 없음)
// - 서버 = 내 자리 players/{uid}/chat = "{보낸 서버 시각 ms}|{id}" (같은 말을 또 보내도 시각이 달라 바뀜으로 보임)
// - id = "P1"~"P6" (문구 Multi_Chat_1~6) / "E1"~"E14" (이모티콘 = MultiPlayersPanel.emojis 순서 = EMOJI_NAMES 순서)
// - (2026-12-27 사용자) 메뉴·봇은 슬라임 이모지 6개(E9~E14, Resources/Emoji/1~6)만 씀. 예전 E1~E8(2.Sprites/emoji)은 옛 버전이 보낸 말을 보여 주려고 남김
//   (옛 버전은 E9부터를 몰라서 말풍선을 안 띄움)
// - (2026-12-29 사용자) 대기실에서도 씀 (MultiWaitingPanel: 참가자 줄 옆 말풍선). 문구가 번역 key라 받는 사람 언어로 보임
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
        if (!CanSend || string.IsNullOrEmpty(id) || !MultiMatchManager.Exists || !MultiMatchManager.Instance.CanChat)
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

    // 받은 채팅 → id. 운영자 문장("T:…")은 보낸 사람이 운영자일 때만 (아니면 null = 안 띄움)
    public static string ParseId(string chat, string senderUid)
    {
        string id = ParseId(chat);
        return id != null && IsAdminText(id) && !IsAdmin(senderUid) ? null : id;
    }

    // ---- (2026-12-29 사용자) 운영자 자유 문장: 운영자 빌드(정의 기호 ADMIN_CHAT, MultiAdminChatInput)에서 직접 입력 → id = "T:{문장}" (번역 없이 그대로 보임)
    //   받는 쪽은 보낸 사람 uid가 ADMIN_UIDS에 있을 때만 띄움 (서버 규칙은 아무 글이나 통과 → 받는 쪽 확인이 보안)
    //   문장에 "디스코드"/"discord"가 있으면 말풍선을 눌러 DiscordUrl 열기
    //   서버 규칙 chat 40자 제한(firebase/multi.rules.json) → 문장은 ADMIN_TEXT_MAX자까지 ("시각|T:" = 16자)
    public const string ADMIN_TEXT_PREFIX = "T:";
    public const int ADMIN_TEXT_MAX = 24;
    public const float ADMIN_BUBBLE_SEC = 10f;
    static readonly string[] ADMIN_UIDS = { "qHnFHypu9DUhBBAwFw5uQLVjARl1" };
    // 디스코드 초대 주소: 서버 값(appVersion/discordUrl, AppVersionCheck가 읽음, Tools/Data/Remote Game Data '앱 버전') → 없으면 이 값
    const string DISCORD_URL_DEFAULT = "https://discord.gg/P4JyCtz8ax";
    public static string DiscordUrlOverride;
    public static string DiscordUrl => string.IsNullOrEmpty(DiscordUrlOverride) ? DISCORD_URL_DEFAULT : DiscordUrlOverride;

    public static bool IsAdmin(string uid) => !string.IsNullOrEmpty(uid) && Array.IndexOf(ADMIN_UIDS, uid) >= 0;
    public static bool IsMeAdmin => MultiMatchManager.Exists && IsAdmin(MultiMatchManager.Instance.MyUid);
    public static bool IsAdminText(string id) => id != null && id.StartsWith(ADMIN_TEXT_PREFIX, StringComparison.Ordinal);
    public static string AdminText(string id) => IsAdminText(id) ? id.Substring(ADMIN_TEXT_PREFIX.Length) : null;
    public static bool HasDiscord(string text) => !string.IsNullOrEmpty(text)
        && (text.Contains("디스코드") || text.IndexOf("discord", StringComparison.OrdinalIgnoreCase) >= 0);

    public static void OpenDiscord() => Application.OpenURL(DiscordUrl);

    // 운영자 빌드에서만 보냄
    public static bool SendText(string text)
    {
#if ADMIN_CHAT
        text = text?.Replace("|", " ").Trim();
        if (string.IsNullOrEmpty(text) || !IsMeAdmin)
            return false;
        if (text.Length > ADMIN_TEXT_MAX)
            text = text.Substring(0, ADMIN_TEXT_MAX);
        return Send(ADMIN_TEXT_PREFIX + text);
#else
        return false;
#endif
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
