using System.Collections.Generic;
using System.Linq;

// (2026-12-17 사용자) 서버 게임 수치 버전 "a.b.c" (0.0.0부터, 값을 바꿔 올릴 때마다 올림)
public static class GameDataVersion
{
    public const string FIRST = "0.0.0";

    public static bool IsValid(string v) => !string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d+\.\d+\.\d+$");
    static int[] Parse(string v) => IsValid(v) ? v.Split('.').Select(int.Parse).ToArray() : null;

    // 다음 버전 (패치 +1). 없거나 형식이 틀리면 0.0.0
    public static string Bump(string v)
    {
        int[] p = Parse(v);
        return p == null ? FIRST : $"{p[0]}.{p[1]}.{p[2] + 1}";
    }

    // 큰 쪽 (형식이 틀린 건 없는 것으로). 둘 다 없으면 null
    public static string Max(string a, string b)
    {
        int[] pa = Parse(a), pb = Parse(b);
        if (pa == null) return pb == null ? null : b;
        if (pb == null) return a;
        for (int i = 0; i < 3; i++)
            if (pa[i] != pb[i]) return pa[i] > pb[i] ? a : b;
        return a;
    }

    // 버전·메모를 뺀 수치 내용 비교용 글씨 (키 정렬, 숫자 형식 통일) → 같으면 같은 값
    public static string Content(Dictionary<string, object> data)
    {
        if (data == null)
            return null;
        var normalized = GameDataJson.Parse(GameDataJson.Serialize(data)); // float/double·int/long 형식 통일
        normalized.Remove(RemoteGameData.VERSION_KEY);
        normalized.Remove(RemoteGameData.MEMO_KEY);
        return GameDataJson.Serialize(Sort(normalized));
    }

    static object Sort(object v)
    {
        if (v is Dictionary<string, object> d)
        {
            var sorted = new SortedDictionary<string, object>(System.StringComparer.Ordinal);
            foreach (var pair in d)
                if (pair.Value != null && !(pair.Value is string str && str.Length == 0)) // 빈 값은 서버가 안 남길 수 있어 비교에서 뺌
                    sorted[pair.Key] = Sort(pair.Value);
            return sorted;
        }
        if (v is IList<object> list)
            return list.Select(Sort).ToList();
        return v;
    }
}
