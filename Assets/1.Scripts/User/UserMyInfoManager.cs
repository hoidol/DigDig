using System.Collections.Generic;
using UnityEngine;
using System.Linq;

[System.Serializable]
public class UserMyInfoManager : UserBaseManager
{
    public const string UserDataFileName = "UserMyInfoData";

    [field: SerializeField]
    public UserMyInfoData userMyInfoData
    {
        get; private set;
    }

    // 유저 최대 레벨. 업데이트로 올릴 수 있음 (최대 레벨 동안 경험치는 0으로 유지 → 올리면 0부터 다시 쌓임)
    public const int MAX_LEVEL = 30;

    public static bool IsMaxLevel(int lv) => lv >= MAX_LEVEL;

    // 받을 경험치. 최대 레벨이면 0
    public static int GetGainExp(int lv, int exp) => IsMaxLevel(lv) ? 0 : Mathf.Max(0, exp);

    public bool IsMaxLv => IsMaxLevel(userMyInfoData.lv);

    // 인게임 결과로 받았지만 로비 경험치 바에 아직 안 보여준 경험치 (로비 진입 시 바가 차오르는 연출에 쓰고 0으로. 저장 안 함)
    public static int unshownGainExp;

    // 마지막 LevelUp에서 새로 받은 미니언 key (저장 안 함)
    [System.NonSerialized] public List<string> lastUnlockedMinionKeys = new List<string>();
    [System.NonSerialized] public List<string> lastUnlockedHeroKeys = new List<string>(); // (2026-12-01) 이 레벨에 자동 해금된 용사 (isFree + unnlockLv)

    public override void LoadData()
    {
        userMyInfoData = SaveManager.LoadData<UserMyInfoData>(UserDataFileName);
        if(userMyInfoData == null)
        {
            userMyInfoData= new UserMyInfoData();
            userMyInfoData.nickname = System.Guid.NewGuid().ToString();
        }

        if (IsMaxLv)
            userMyInfoData.exp = 0;

        MarkLoginDay();
        RequestSave();
    }

    // (2026-12-18) 접속 일차 = 게임을 켠 날(기기 날짜) 수. 첫 접속일 = 1 (강제 광고 ForcedAdSystem 조건)
    public int LoginDays => Mathf.Max(1, userMyInfoData.loginDays);

    // 불러올 때·로비 들어올 때 (켜 둔 채 날짜가 바뀐 경우)
    public void MarkLoginDay()
    {
        if (userMyInfoData == null || DailyCheck.IsToday(userMyInfoData.lastLoginDate))
            return;
        userMyInfoData.lastLoginDate = DailyCheck.Today;
        userMyInfoData.loginDays++;
        RequestSave();
    }
    public override void SaveData()
    {
        SaveManager.SaveData(UserDataFileName, userMyInfoData);
    }


    // ---- (2026-11-27) 닉네임 (Title 씬에서 처음 정함)
    public const int NICKNAME_MIN = 2;
    public const int NICKNAME_MAX = 10;

    // 아직 안 정함 = 처음 만든 기본값(GUID)
    public bool HasNickname => !string.IsNullOrWhiteSpace(userMyInfoData.nickname) && !System.Guid.TryParse(userMyInfoData.nickname, out _);

    // 닉네임 규칙: 앞뒤 공백 정리 · 2~10자 · 글자·숫자만 (공백·특수문자 X) · 금칙어 X (씬 없이 계산). 문제가 없으면 null, 있으면 번역 key
    // 글자 = 한글(완성형) · 영문 · (2026-11-30) 일본어 히라가나·가타카나(ー 포함) · 한자(간체·번체, 々). 자모만·반각 가나·전각 영숫자는 X
    //   (2026-12-24) + 베트남어 글자 (À-ỹ: 라틴-1 문자 · ă đ ĩ ũ ơ ư · 성조 붙은 글자). 조합형 입력은 NFC로 합쳐서 검사
    static readonly System.Text.RegularExpressions.Regex NICKNAME_CHARS = new System.Text.RegularExpressions.Regex("^[가-힣A-Za-z0-9\u3041-\u3096\u309D\u309E\u30A1-\u30FA\u30FC-\u30FE\u3005\u3400-\u4DBF\u4E00-\u9FFF\u00C0-\u00D6\u00D8-\u00F6\u00F8-\u00FF\u0100-\u017F\u01A0-\u01B0\u1EA0-\u1EF9]+$");
    public static string ValidateNickname(string raw, out string nickname)
    {
        nickname = (raw ?? "").Trim().Normalize(System.Text.NormalizationForm.FormC);
        if (nickname.Length < NICKNAME_MIN || nickname.Length > NICKNAME_MAX)
            return "Nickname_Length";
        if (nickname.Contains('\n') || nickname.Contains('\t'))
            return "Nickname_Invalid";
        if (!NICKNAME_CHARS.IsMatch(nickname)) // 특수문자·공백·자모만 X (서버 key로 못 쓰는 글자도 여기서 걸림)
            return "Nickname_SpecialChar";
        if (System.Guid.TryParse(nickname, out _))
            return "Nickname_Invalid";
        if (ClearTipManager.MaskNow(nickname) != nickname)
            return "Nickname_Banned";
        return null;
    }

    public bool SetNickname(string raw)
    {
        if (ValidateNickname(raw, out string nickname) != null)
            return false;
        if (userMyInfoData.nickname != nickname)
            userMyInfoData.nickChangeCount++;
        userMyInfoData.nickname = nickname;
        RequestSave();
        GameEventBus.Publish(new ChangedUserExpEvent()); // MyInfoPanel 다시 그림 (닉네임 표시)
        return true;
    }

    // (2026-12-28 사용자) 숨긴 유저 목록(userMyInfoData.blockedUsers)을 바꾼 뒤 저장 — BlockedUsers
    public void SaveBlockedUsers() => RequestSave();

    // (2026-12-16 사용자) 닉네임 변경권: 결제 성공 때 +1 (InAppPurchaseManager), 변경에 성공하면 -1 (NicknameChange)
    public int NicknameTickets => userMyInfoData.nicknameTickets;

    public void AddNicknameTicket(int count = 1)
    {
        userMyInfoData.nicknameTickets = Mathf.Max(0, userMyInfoData.nicknameTickets + count);
        RequestSave();
    }

    public void AddExp(int exp)
    {
        exp = GetGainExp(userMyInfoData.lv, exp);
        if (exp <= 0)
            return;

        userMyInfoData.exp += exp;
        RequestSave();
        GameEventBus.Publish(new ChangedUserExpEvent());
    }

    public int GetMaxExp(int lv = -1)
    {
        if (lv < 0)
        {
            lv = userMyInfoData.lv;
        }

        return CalcMaxExp(lv);
    }

    // (2026-12-01) 필요 경험치 = 50, 75, 100, 125, 150 … (Lv.0부터 레벨당 +25)
    // (2026-12-17) 규칙 = UserExpConfig (서버 게임 수치 UserExp로 바꿀 수 있음)
    public static int CalcMaxExp(int lv) => UserExpConfig.GetMaxExp(lv);

    // (2026-11-28) lv·exp에서 gain만큼 받으면 몇 레벨이 되는지 (실제 레벨업은 로비에서, 결과 화면 미리보기용). 최대 레벨이면 exp 0
    public static (int lv, float exp) AdvanceExp(int lv, float exp, float gain)
    {
        exp += Mathf.Max(0f, gain);
        while (!IsMaxLevel(lv) && exp >= CalcMaxExp(lv))
        {
            exp -= CalcMaxExp(lv);
            lv++;
        }
        if (IsMaxLevel(lv))
            exp = 0f;
        return (lv, exp);
    }

    public bool CheckLevelUp()
    {
        if (IsMaxLv)
            return false;

        int remainExp = userMyInfoData.exp - GetMaxExp(userMyInfoData.lv);
        if (remainExp >= 0)
        {
            return true;
        }
        return false;
    }

    public bool LevelUp()
    {
        if (IsMaxLv)
            return false;

        int remainExp = userMyInfoData.exp - GetMaxExp(userMyInfoData.lv);
        if (remainExp >= 0)
        {
            userMyInfoData.lv++;
            // 최대 레벨에 도달하면 남은 경험치는 버림
            userMyInfoData.exp = IsMaxLv ? 0 : remainExp;
            // 이 레벨에 해금된 미니언 (로비 레벨업 창 뒤에 토스트). (2026-11-27) 자동 해금 용사·미니언은 여기서 바로 보유
            // (2026-12-01) 이미 보유한 것(업데이트로 먼저 받은 것 등)은 해금 창에서 뺌
            var udm = UserDataManager.Instance;
            lastUnlockedMinionKeys = new List<string>(UserMinionManager.GetLevelUnlockKeysAt(userMyInfoData.lv));
            lastUnlockedHeroKeys = new List<string>(UserHeroManager.GetLevelUnlockKeysAt(userMyInfoData.lv));
            if (udm != null)
            {
                lastUnlockedMinionKeys.RemoveAll(k => udm.userMinionManager?.userMinionData != null && udm.userMinionManager.GetUserMinion(k).own);
                lastUnlockedHeroKeys.RemoveAll(k => udm.userHeroManager?.userHeroData != null && udm.userHeroManager.GetUserHero(k).own);
            }
            udm?.GrantAutoUnlocks();
            RequestSave();
            GameEventBus.Publish(new ChangedUserExpEvent());
            return true;
        }
        return false;
    }
}



// 유저 경험치/레벨 변경 시 발행 (MyInfoPanel 갱신)
public class ChangedUserExpEvent { }

[System.Serializable]
public class UserMyInfoData
{
    public int exp;
    public int lv;
    public string nickname;
    public int nickChangeCount;
    // (2026-12-16 사용자) 닉네임 변경권 (인앱 NicknameChange $0.99, 소모성). 결제 성공 = +1, 변경 완료 = -1 → 결제 후 창을 닫아도 남음
    public int nicknameTickets;
    // (2026-12-18) 접속 일차 (MarkLoginDay): 접속한 날 수 · 마지막 접속 날짜(yyyyMMdd)
    public int loginDays;
    public string lastLoginDate;
    // (2026-12-28 사용자) 내가 숨긴(차단한) 유저 — BlockedUsers
    public List<BlockedUser> blockedUsers = new List<BlockedUser>();
}
