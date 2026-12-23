#!/bin/zsh
# (2026-12-20 사용자) AI 봇용 기록 만들기: 테스트 복사본에서 AI 플레이어(MultiAiPlayer)가 멀티 판을 실제로 플레이 (MultiAiRecordRun)
# → 기록 JSON을 메인 프로젝트 Assets/Resources/AiPlayRecords/ 로 복사 (앱에 들어감, AiPlayRecordLibrary)
#   Tools/make-ai-records.sh              10판, 6배속
#   Tools/make-ai-records.sh 30 8         30판, 8배속
#   REPLACE=1 Tools/make-ai-records.sh 30 기존 기록을 지우고 새로 (밸런스가 크게 바뀌었을 때)
#   SEED=123 Tools/make-ai-records.sh     같은 시드 = 같은 성향·덱 순서 (게임 진행은 랜덤이라 결과는 다를 수 있음)
# 판마다 결과 = 테스트 복사본 Library/AiPlayRecords/run_*/summary.tsv (탈락 wave·덱·성향), 끝나면 탈락 wave 분포를 보여 줌
set -e
MAIN=${0:A:h:h}
TEST=${TEST:-$HOME/KingSlime-Test}
COUNT=${1:-10}
SCALE=${2:-6}
RUN=run_$(date +%Y%m%d_%H%M%S)
OUT_REL=Library/AiPlayRecords/$RUN
DEST=$MAIN/Assets/Resources/AiPlayRecords

mkdir -p "$TEST/Library"
{
  echo "count=$COUNT"
  echo "timeScale=$SCALE"
  echo "out=$OUT_REL"
  [[ -n $SEED ]] && echo "seed=$SEED"
} > "$TEST/Library/AiRecordRun.txt"
echo "AI 기록 만들기: ${COUNT}판 · ${SCALE}배속 → $TEST/$OUT_REL"

set +e
"$MAIN/Tools/run-tests.sh" "MultiAiRecordRun.MakeRecords"
code=$?
set -e

files=("$TEST/$OUT_REL"/*.json(N))
if (( ${#files} == 0 )); then
  echo "만든 기록 없음 (exit $code). 로그: $TEST/TestResults/editor.log"
  exit 1
fi

mkdir -p "$DEST"
if [[ -n $REPLACE ]]; then
  rm -f "$DEST"/ai_*.json(N) "$DEST"/ai_*.json.meta(N) # (N) = 없으면 빈 목록 (meta가 없으면 zsh no matches로 멈췄음)
  echo "기존 기록 지움"
fi
cp "${files[@]}" "$DEST/"
echo "복사: ${#files}개 → $DEST (모두 $(ls "$DEST"/ai_*.json | wc -l | tr -d ' ')개)"

python3 - "$TEST/$OUT_REL/summary.tsv" "$DEST" <<'PY'
import csv, sys, os, glob
rows = list(csv.DictReader(open(sys.argv[1], encoding='utf-8'), delimiter='\t'))
if rows:
    waves = sorted(int(r['finalWave']) for r in rows)
    clear = sum(r['cleared'] == 'True' for r in rows)
    print(f"\n이번 {len(rows)}판: 탈락 wave {waves} · 클리어 {clear}판 · 평균 W{sum(waves)/len(waves):.1f}")
    bins = {}
    for w in waves:
        b = min(w // 10 * 10, 60)
        bins[b] = bins.get(b, 0) + 1
    for b in sorted(bins):
        label = 'W60 클리어/도달' if b == 60 else f'W{b:>2}~{b+9}'
        print(f"  {label:<14} {'■' * bins[b]} {bins[b]}")
size = sum(os.path.getsize(f) for f in glob.glob(os.path.join(sys.argv[2], 'ai_*.json')))
print(f"앱에 들어가는 AI 기록 크기 합계: {size/1024:.0f} KB")
PY
exit $code
