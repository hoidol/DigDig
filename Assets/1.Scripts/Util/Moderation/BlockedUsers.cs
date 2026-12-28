using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-28 사용자) 내가 숨긴 유저 (차단). 유저 데이터 UserMyInfoData.blockedUsers에 저장 → 서버 저장·불러오기에도 따라감
// - 숨긴 유저의 클리어 팁은 띠지에서 빠지고(ClearTipManager), 멀티 빠른 채팅 말풍선이 안 뜸(MultiPlayersPanel)
// - 신고하면 자동으로 숨김(UserReport). 설정 창 [신고·숨김] → UserSafetyCanvas 관리 화면에서 해제
public static class BlockedUsers
{
    public const int MAX_COUNT = 200; // 넘으면 오래된 것부터 지움

    public static event Action Changed;

    static readonly List<BlockedUser> empty = new List<BlockedUser>();

    static UserMyInfoManager MyInfo => UserDataManager.Instance != null ? UserDataManager.Instance.userMyInfoManager : null;

    static List<BlockedUser> List
    {
        get
        {
            UserMyInfoManager my = MyInfo;
            if (my == null || my.userMyInfoData == null)
                return null;
            return my.userMyInfoData.blockedUsers ??= new List<BlockedUser>();
        }
    }

    public static IReadOnlyList<BlockedUser> All => List ?? empty;
    public static int Count => All.Count;

    public static bool IsBlocked(string uid)
    {
        if (string.IsNullOrEmpty(uid))
            return false;
        List<BlockedUser> list = List;
        return list != null && list.Exists(b => b.uid == uid);
    }

    public static void Add(string uid, string nickname)
    {
        List<BlockedUser> list = List;
        if (list == null || string.IsNullOrEmpty(uid) || list.Exists(b => b.uid == uid))
            return;
        list.Add(new BlockedUser { uid = uid, nickname = nickname ?? "", at = DateTime.UtcNow.Ticks });
        while (list.Count > MAX_COUNT)
            list.RemoveAt(0);
        MyInfo.SaveBlockedUsers();
        Debug.Log($"[BlockedUsers] 숨김 {uid} ({nickname})");
        Changed?.Invoke();
    }

    public static void Remove(string uid)
    {
        List<BlockedUser> list = List;
        if (list == null || list.RemoveAll(b => b.uid == uid) == 0)
            return;
        MyInfo.SaveBlockedUsers();
        Debug.Log($"[BlockedUsers] 숨김 해제 {uid}");
        Changed?.Invoke();
    }
}

[Serializable]
public class BlockedUser
{
    public string uid;
    public string nickname;
    public long at; // 숨긴 시각 (UTC Ticks)
}
