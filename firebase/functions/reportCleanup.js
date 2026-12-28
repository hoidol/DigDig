// (2026-12-28 사용자) 신고 정보 보유 기간 1년 (docs/개인정보처리방침.html 제3조와 같게)
const RETENTION_MS = 365 * 24 * 60 * 60 * 1000;

// 지난 기록의 경로 목록. at(기록 시각)이 숫자가 아니면 건드리지 않음 (콘솔에서 손으로 넣은 기록 등)
//   reports = { 대상 uid: { 신고자 uid: { at, … } } } · bans = { uid: { at, … } }
function expiredPaths(reports, bans, now) {
  const isOld = (v) => typeof v?.at === "number" && v.at > 0 && v.at < now - RETENTION_MS;
  const paths = [];
  for (const [target, byReporter] of Object.entries(reports || {}))
    for (const [reporter, report] of Object.entries(byReporter || {}))
      if (isOld(report)) paths.push(`reports/${target}/${reporter}`);
  for (const [uid, ban] of Object.entries(bans || {}))
    if (isOld(ban)) paths.push(`clearTipBans/${uid}`);
  return paths;
}

module.exports = { expiredPaths, RETENTION_MS };
