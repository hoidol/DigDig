using UnityEngine;

// (2026-12-17) 유저(계정) 경험치 규칙. 기본값 = 아래 코드 값, 서버(RemoteGameData 표 UserExp)에 값이 있으면 그 값
//   필요 경험치 = LevelExps 칸이 있으면 그 값(칸 0 = 시작 레벨 Lv.0 → 다음 레벨), 없으면 BaseExp + lv × ExpPerLevel (기본 50, 75, 100 …)
//   판 보상 경험치 = 지난 wave 수 × ExpPerWave (소수점 버림, 기본 wave 1당 1)
//   최대 레벨(UserMyInfoManager.MAX_LEVEL)은 해금 레벨과 묶여 있어 코드 값 그대로
public static class UserExpConfig
{
    public const int DEFAULT_BASE_EXP = 50;
    public const int DEFAULT_EXP_PER_LEVEL = 25;
    public const float DEFAULT_EXP_PER_WAVE = 1f;

    public static int baseExp = DEFAULT_BASE_EXP;
    public static int expPerLevel = DEFAULT_EXP_PER_LEVEL;
    public static float expPerWave = DEFAULT_EXP_PER_WAVE;
    public static int[] levelExps; // null·빈 칸 = 공식

    public static int GetMaxExp(int lv)
    {
        if (levelExps != null && lv >= 0 && lv < levelExps.Length && levelExps[lv] > 0)
            return levelExps[lv];
        return Mathf.Max(1, baseExp + lv * expPerLevel);
    }

    public static int GetWaveRewardExp(int passedWaveCount) => Mathf.Max(0, Mathf.FloorToInt(passedWaveCount * expPerWave + 0.0001f));

    public static void ResetToDefault()
    {
        baseExp = DEFAULT_BASE_EXP;
        expPerLevel = DEFAULT_EXP_PER_LEVEL;
        expPerWave = DEFAULT_EXP_PER_WAVE;
        levelExps = null;
    }
}
