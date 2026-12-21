#!/bin/zsh
# 미니언 피해 측정 (테스트 복사본에서 MinionDamageBenchmarkRun 실행)
# (2026-12-18 사용자) 조건 하나로 고정: 칸 (3,2) · wave 19, 20 · Lv.1~4 기본형 + Lv.5 진화형 · 상성 무시 · wave 20 엘리트 포함
#   Tools/bench-minions.sh                 마지막 측정 때 MinionData.csv와 비교해 측정에 영향 주는 칸이 바뀐 미니언만
#   Tools/bench-minions.sh Ray Orbit      지정한 미니언만 (코드만 바꿨을 때)
#   Tools/bench-minions.sh all             전부
#   TILE=22 Tools/bench-minions.sh Ray     칸 (2,2)에서 (결과·엑셀은 칸별로 따로: ..._Tile22.xlsx, 기본 칸 = 32)
# 결과 = 테스트 복사본 Assets/MinionDamageTest/MinionDamage_{난이도}_Wave19_20_Tile32.xlsx
#   (요약 = 미니언마다 wave 19 · wave 20 · 합계, 상세 = 측정 한 번에 한 줄)
# 결과는 종·wave·레벨별로 쌓이므로 엑셀에는 안 잰 미니언의 지난 결과도 같이 나옴
set -e
MAIN=${0:A:h:h}
TEST=${TEST:-$HOME/KingSlime-Test}
SNAP=$TEST/Library/MinionDamageLastCsv.csv
KEYS_FILE=$TEST/Library/MinionDamageKeys.txt
TILE_FILE=$TEST/Library/MinionDamageTile.txt
mkdir -p "$TEST/Library"

if [[ $1 == all ]]; then
  keys=""
elif [[ -n $1 ]]; then
  keys=${(j:,:)@}
elif [[ ! -f $SNAP ]]; then
  keys="" # 처음엔 전부
else
  keys=$(python3 -X utf8 - "$SNAP" "$MAIN/Assets/Json/MinionData.csv" <<'PY'
import csv, sys
# 측정에 영향 주는 열만
COLS = ['AttackType', 'AttackPower', 'AttackSpeed', 'AttackRange', 'CritChance', 'Tags', 'HasSkill']
def load(p):
    r = list(csv.reader(open(p, encoding='utf-8'), delimiter='\t')); h = r[0]
    return {x[0]: dict(zip(h, x)) for x in r[1:] if x}
a, b = load(sys.argv[1]), load(sys.argv[2])
changed = [k for k in b if k not in a or any(a[k].get(c) != b[k].get(c) for c in COLS)]
print(','.join(changed) if changed else 'NONE')
PY
)
fi

if [[ $keys == NONE ]]; then
  echo "바뀐 미니언 없음 (마지막 측정과 측정 관련 칸이 같음). 다시 재려면 Tools/bench-minions.sh all 또는 미니언 이름"
  exit 0
fi
if [[ -n $keys ]]; then echo "$keys" > "$KEYS_FILE"; echo "측정: $keys"; else rm -f "$KEYS_FILE"; echo "측정: 전부"; fi

if [[ -n $TILE && $TILE != 32 ]]; then echo "${TILE[1]},${TILE[2]}" > "$TILE_FILE"; echo "칸: (${TILE[1]},${TILE[2]})"; else rm -f "$TILE_FILE"; fi

name="MinionDamageBenchmarkRun.Wave19And20_Tile32_Lv1To4_Lv5Evolved_NoDefence"

set +e
out=$("$MAIN/Tools/run-tests.sh" "$name" 2>&1)
code=$?
set -e
echo "$out" | tail -5
rm -f "$KEYS_FILE" "$TILE_FILE"
if [[ $code -eq 0 && $out == *"통과 1"* && ( -z $TILE || $TILE == 32 ) ]]; then
  cp "$MAIN/Assets/Json/MinionData.csv" "$SNAP" # 다음 비교 기준
fi
exit $code
