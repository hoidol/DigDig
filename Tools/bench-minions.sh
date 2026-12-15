#!/bin/zsh
# (2026-12-03) 미니언 피해 측정 = 바뀐 미니언만 (테스트 복사본에서 MinionDamageBenchmarkRun 실행)
#   Tools/bench-minions.sh                 마지막 측정 때 MinionData.csv와 비교해 측정에 영향 주는 칸이 바뀐 미니언만
#   Tools/bench-minions.sh Iron Orbit      지정한 미니언만 (코드만 바꿨을 때)
#   Tools/bench-minions.sh all             전부
#   TILE=32 Tools/bench-minions.sh Orbit  칸 (3,2)에서 (wave 49만, 기본 33)
#   TILE=32 EVO=1 Tools/bench-minions.sh Orbit  Lv.1~4 기본형 + Lv.5 진화형 (칸 32만 있음)
#   WAVE=1920 Tools/bench-minions.sh       칸 (3,2) · wave 19, 20 차례로 · Lv.1~5 · wave 20 엘리트 포함 · 상성 무시 (EVO=1 → Lv.5 진화형)
#   WAVE=30 Tools/bench-minions.sh         테스트 이름 고르기 (기본 49 = Wave49_Tile33_AllMinions_NoDefence)
# 결과는 종·레벨별로 쌓이므로 엑셀에는 안 잰 미니언의 지난 결과도 같이 나옴
set -e
MAIN=${0:A:h:h}
TEST=${TEST:-$HOME/KingSlime-Test}
WAVE=${WAVE:-49}
SNAP=$TEST/Library/MinionDamageLastCsv-Wave$WAVE${TILE:+-Tile$TILE}${EVO:+-Evo}.csv
KEYS_FILE=$TEST/Library/MinionDamageKeys.txt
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
# 측정(진화 없이 Lv.1~5)에 영향 주는 열만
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

case $WAVE in
  49) if [[ -n $EVO ]]; then name="MinionDamageBenchmarkRun.Wave49_Tile${TILE:-33}_Lv1To4_Lv5Evolved_NoDefence"
      else name="MinionDamageBenchmarkRun.Wave49_Tile${TILE:-33}_AllMinions_NoDefence"; fi ;;
  30) name="MinionDamageBenchmarkRun.Wave30_Tile33_AllMinions_NoDefence" ;;
  1920) if [[ -n $EVO ]]; then name="MinionDamageBenchmarkRun.Wave19And20_Tile32_AllMinions_NoDefence" # Lv.1~4 + Lv.5 진화형
        else name="MinionDamageBenchmarkRun.Wave19And20_Tile32_Lv1To5_NoDefence"; fi ;; # 칸 (3,2) 고정, wave 20 엘리트 포함
  *) echo "WAVE는 30, 49, 1920"; exit 1 ;;
esac

set +e
out=$("$MAIN/Tools/run-tests.sh" "$name" 2>&1)
code=$?
set -e
echo "$out" | tail -5
rm -f "$KEYS_FILE"
if [[ $code -eq 0 && $out == *"통과 1"* ]]; then
  cp "$MAIN/Assets/Json/MinionData.csv" "$SNAP" # 다음 비교 기준
fi
exit $code
