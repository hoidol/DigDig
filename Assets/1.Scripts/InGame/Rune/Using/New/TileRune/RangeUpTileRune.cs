using System;
using UnityEngine;

public class RangeUpTileRune  : StatBuffTileRune //타일 위에 설치되는 아이템
{
    protected override StatType StatType => StatType.AttackRange;
    // (2026-12-01) 설명의 사거리 증가량도 화면 표시 배율(× 100)
    // (2026-12-21 사용자) RuneData.csv 값도 화면 값(+100 = 실제 +1)으로 입력 → 설명은 그대로, 적용할 때 실제 값으로
    protected override string FormatLevelValue(float v) => opType == StatOpType.Multiply ? FormatMulPercent(v) : FormatNumber(v);
    protected override void ApplyLevelValue(float v) => base.ApplyLevelValue(opType == StatOpType.Multiply ? v : StatData.RangeFromDisplay(v));

    // 프리팹 생성(AddComponent) 시 기본 수치: 사거리 +3 (실제 값)
    void Reset()
    {
        opType = StatOpType.Add;
        value = 3f;
    }
}
