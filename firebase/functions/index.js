// (2026-12-18) 결제 영수증 서버 확인 — Callable 함수 verifyPurchase
// 앱: Assets/1.Scripts/Util/InAppPurchase/PurchaseVerifier.cs (REGION·함수 이름을 같게)
//
// 받는 값 (request.data): platform(google/apple) · productId · productType(NonConsumable/Consumable/Subscription)
//                         · transactionId(Google = 구매 토큰) · receipt(Unity IAP 통합 영수증, 토큰 예비) · jws(Apple StoreKit 2 서명 거래)
// 돌려주는 값: { valid, reason, expiryTimeMillis }
//   valid false = 가짜·취소·환불·다른 상품 → 앱은 지급 안 함
//   오류(throw) = 스토어·서버 문제 → 앱은 지급도 확정도 안 하고 다음 실행 때 다시 확인
//
// 기록: 서버 공용 DB(dreamofslime-37cb2-default-rtdb) purchases/{platform}/{sha256(영수증 key)} = { uid, productId, ... }
//   소모성 = 다른 계정이 같은 영수증을 쓰면 거부 (같은 계정의 재확인은 통과 → 응답을 못 받고 다시 물어도 안전)
//   비소모성·구독 = 계정이 달라도 통과 (익명 계정 재설치 후 복원), uids에 기록만
//   규칙(shared.rules.json)이 루트 읽기·쓰기를 막고 있어 앱은 이 기록을 못 봄 (Admin SDK만)
//
// 설정: README.md "결제 영수증 확인" 참고 (Play Console 서비스 계정 권한, APPLE_APP_ID)

const { onCall, HttpsError } = require("firebase-functions/v2/https");
const { onSchedule } = require("firebase-functions/v2/scheduler");
const { defineString, defineSecret } = require("firebase-functions/params");
const logger = require("firebase-functions/logger");
const { initializeApp } = require("firebase-admin/app");
const { getDatabaseWithUrl } = require("firebase-admin/database");
const { androidpublisher } = require("@googleapis/androidpublisher");
const { GoogleAuth } = require("google-auth-library");
const { SignedDataVerifier, Environment } = require("@apple/app-store-server-library");
const crypto = require("crypto");
const fs = require("fs");
const path = require("path");

const REGION = "asia-northeast3"; // 서울
const ANDROID_PACKAGE = "com.BEI.BeHero";
const IOS_BUNDLE_ID = "com.BEI.BeHero";
const PURCHASE_DB_URL = "https://dreamofslime-37cb2-default-rtdb.firebaseio.com/";
// App Store Connect 앱 정보의 Apple ID (숫자). 비어 있으면 Sandbox(TestFlight·심사) 결제만 확인됨
const APPLE_APP_ID = defineString("APPLE_APP_ID", { default: "" });

const app = initializeApp();
const db = getDatabaseWithUrl(PURCHASE_DB_URL, app);

// ---- Google Play
const googleAuth = new GoogleAuth({ scopes: ["https://www.googleapis.com/auth/androidpublisher"] });
const play = androidpublisher({ version: "v3", auth: googleAuth });

// Unity IAP 통합 영수증 {"Store","TransactionID","Payload"} → Payload {"json","signature"} → json.purchaseToken
function tokenFromReceipt(receipt) {
  try {
    const unified = JSON.parse(receipt);
    const payload = typeof unified.Payload === "string" ? JSON.parse(unified.Payload) : unified.Payload;
    const json = typeof payload.json === "string" ? JSON.parse(payload.json) : payload.json;
    return json.purchaseToken || null;
  } catch (e) {
    return null;
  }
}

function isNotFound(e) {
  const code = e?.code ?? e?.response?.status;
  return code === 400 || code === 404 || code === 410;
}

async function verifyGoogle(d) {
  const token = d.transactionId || tokenFromReceipt(d.receipt);
  if (!token) return { valid: false, reason: "no_token" };

  if (d.productType === "Subscription") {
    let data;
    try {
      ({ data } = await play.purchases.subscriptionsv2.get({ packageName: ANDROID_PACKAGE, token }));
    } catch (e) {
      if (isNotFound(e)) return { valid: false, reason: "not_found" };
      throw e;
    }
    const item = (data.lineItems || []).find((li) => li.productId === d.productId);
    if (!item) return { valid: false, reason: "product_mismatch" };
    const expiry = Date.parse(item.expiryTime) || 0;
    const state = data.subscriptionState;
    const active = state === "SUBSCRIPTION_STATE_ACTIVE"
      || state === "SUBSCRIPTION_STATE_IN_GRACE_PERIOD"
      || (state === "SUBSCRIPTION_STATE_CANCELED" && expiry > Date.now()); // 해지했지만 기간 남음
    return { valid: active, reason: state, expiryTimeMillis: expiry, key: token, test: !!data.testPurchase };
  }

  let data;
  try {
    ({ data } = await play.purchases.products.get({ packageName: ANDROID_PACKAGE, productId: d.productId, token }));
  } catch (e) {
    if (isNotFound(e)) return { valid: false, reason: "not_found" };
    throw e;
  }
  // purchaseState 0 = 결제 완료, 1 = 취소, 2 = 대기
  if (data.purchaseState !== 0) return { valid: false, reason: `state_${data.purchaseState}` };
  return { valid: true, reason: "purchased", key: token, test: data.purchaseType === 0 };
}

// ---- Apple (StoreKit 2 JWS를 Apple 루트 인증서로 확인, 비밀 키 필요 없음)
let appleRootCerts = null;
function rootCerts() {
  if (!appleRootCerts) {
    const dir = path.join(__dirname, "certs");
    appleRootCerts = fs.readdirSync(dir).filter((f) => f.endsWith(".cer")).map((f) => fs.readFileSync(path.join(dir, f)));
  }
  return appleRootCerts;
}

async function decodeAppleTransaction(jws) {
  const appId = Number(APPLE_APP_ID.value()) || undefined;
  const envs = appId ? [Environment.PRODUCTION, Environment.SANDBOX] : [Environment.SANDBOX];
  let lastError = null;
  for (const env of envs) {
    try {
      const verifier = new SignedDataVerifier(rootCerts(), true, env, IOS_BUNDLE_ID, env === Environment.PRODUCTION ? appId : undefined);
      const tx = await verifier.verifyAndDecodeTransaction(jws);
      return { tx, sandbox: env !== Environment.PRODUCTION };
    } catch (e) {
      lastError = e;
    }
  }
  logger.warn("Apple JWS 확인 실패", { error: String(lastError?.message || lastError) });
  return null;
}

async function verifyApple(d) {
  if (!d.jws) return { valid: false, reason: "no_jws" };
  const decoded = await decodeAppleTransaction(d.jws);
  if (!decoded) return { valid: false, reason: "bad_signature" };
  const { tx, sandbox } = decoded;
  if (tx.productId !== d.productId) return { valid: false, reason: "product_mismatch" };
  if (tx.revocationDate) return { valid: false, reason: "revoked" };
  const key = d.productType === "Consumable" ? tx.transactionId : (tx.originalTransactionId || tx.transactionId);
  if (d.productType === "Subscription") {
    const expiry = tx.expiresDate || 0;
    return { valid: expiry > Date.now(), reason: expiry > Date.now() ? "active" : "expired", expiryTimeMillis: expiry, key, test: sandbox };
  }
  return { valid: true, reason: "purchased", key, test: sandbox };
}

// ---- 기록 (같은 영수증 재사용 막기)
async function recordPurchase(uid, platform, d, result) {
  const hash = crypto.createHash("sha256").update(result.key).digest("hex");
  const ref = db.ref(`purchases/${platform}/${hash}`);
  const consumable = d.productType === "Consumable";
  let rejected = false;
  await ref.transaction((cur) => {
    rejected = false;
    if (cur == null) {
      return { uid, uids: { [uid]: true }, productId: d.productId, productType: d.productType, test: !!result.test, firstAt: Date.now(), lastAt: Date.now() };
    }
    if (cur.productId !== d.productId) { rejected = true; return; } // 다른 상품 영수증 끼워 넣기
    if (consumable && cur.uid !== uid) { rejected = true; return; } // 소모성 = 처음 계정만
    cur.uids = { ...(cur.uids || {}), [uid]: true };
    cur.lastAt = Date.now();
    return cur;
  });
  return !rejected;
}

exports.verifyPurchase = onCall({ region: REGION, memory: "256MiB", timeoutSeconds: 30 }, async (request) => {
  const uid = request.auth?.uid;
  if (!uid) throw new HttpsError("unauthenticated", "로그인이 필요합니다");
  const d = request.data || {};
  if (!d.productId || !d.productType || (d.platform !== "google" && d.platform !== "apple")) {
    throw new HttpsError("invalid-argument", "platform·productId·productType 필요");
  }

  let result;
  try {
    result = d.platform === "google" ? await verifyGoogle(d) : await verifyApple(d);
  } catch (e) {
    logger.error("스토어 확인 오류", { uid, productId: d.productId, error: String(e?.message || e) });
    throw new HttpsError("unavailable", "스토어 확인 실패");
  }

  if (result.valid && result.key) {
    const ok = await recordPurchase(uid, d.platform, d, result);
    if (!ok) result = { valid: false, reason: "already_used" };
  }

  logger.info("영수증 확인", { uid, platform: d.platform, productId: d.productId, valid: result.valid, reason: result.reason, test: !!result.test });
  return { valid: !!result.valid, reason: result.reason || "", expiryTimeMillis: result.expiryTimeMillis || 0 };
});

// =====================================================================================
// (2026-12-28 사용자) 닉네임·클리어 팁 검사 + 신고
// 앱: Assets/1.Scripts/Util/Moderation/ (TextModeration.cs · UserReport.cs, REGION·함수 이름을 같게)
// 설정: README.md "닉네임·팁 검사 / 신고" 참고 (OPENAI_API_KEY 비밀값)
// =====================================================================================
const { checkRules } = require("./moderationRules");
const { expiredPaths } = require("./reportCleanup");

const OPENAI_API_KEY = defineSecret("OPENAI_API_KEY");
const RANKING_DB_URL = "https://dreamofslime-ranking.asia-southeast1.firebasedatabase.app/";
const rankingDb = getDatabaseWithUrl(RANKING_DB_URL, app);

const MODERATION_MODEL = "omni-moderation-latest"; // OpenAI Moderation API (무료)
const MAX_TEXT_LENGTH = 40;          // 팁 최대 길이 (닉네임은 10자)
const CHECK_DAILY_LIMIT = 60;        // 한 사람이 하루에 검사받을 수 있는 횟수 (API 비용 보호)
const REPORT_DAILY_LIMIT = 30;       // 한 사람이 하루에 신고할 수 있는 횟수
const REPORT_HIDE_COUNT = 5;         // 서로 다른 사람 5명이 신고하면 그 유저의 팁을 모두 숨기고 더 못 올리게 함
const HIDE_DAILY_LIMIT = 30;         // (2026-12-29) 한 사람이 하루에 숨기기를 기록할 수 있는 횟수
const SAFETY_ALERT_STEP = 10;        // (2026-12-29 사용자) 신고하거나 숨긴 사람(중복 제외)이 10명·20명·30명…이 될 때마다 디스코드 알림

// (2026-12-29 사용자) 운영자 알림 = 디스코드 웹훅 (나만 있는 서버·비공개 채널의 웹훅 주소). 설정: README.md "신고·숨김 디스코드 알림"
const DISCORD_SAFETY_WEBHOOK = defineSecret("DISCORD_SAFETY_WEBHOOK");

// 항목별 기준 점수(0~1). 넘으면 거부. violence는 "보스 죽이기" 같은 게임 말이 걸려서 뺌
// 정상 글이 자주 막히면 올리고, 나쁜 글이 새면 내림 (점수는 functions:log에 남음)
const MODERATION_LIMITS = {
  "sexual": 0.3, "sexual/minors": 0.2,
  "hate": 0.5, "hate/threatening": 0.5,
  "harassment": 0.6, "harassment/threatening": 0.7,
  "self-harm": 0.5, "self-harm/intent": 0.5, "self-harm/instructions": 0.5,
  "illicit": 0.85, "illicit/violent": 0.85,
};

// 글만 보냄 (uid는 안 보냄). 돌려주는 값: { category(걸린 항목, 없으면 null), score }
async function moderate(text) {
  const res = await fetch("https://api.openai.com/v1/moderations", {
    method: "POST",
    headers: { "Content-Type": "application/json", Authorization: `Bearer ${OPENAI_API_KEY.value().trim()}` },
    body: JSON.stringify({ model: MODERATION_MODEL, input: text }),
    signal: AbortSignal.timeout(10000),
  });
  if (!res.ok) throw new Error(`HTTP ${res.status} ${(await res.text()).slice(0, 200)}`);
  const scores = (await res.json()).results?.[0]?.category_scores;
  if (!scores) throw new Error("응답에 category_scores 없음");
  let hit = { category: null, score: 0 };
  for (const [name, limit] of Object.entries(MODERATION_LIMITS))
    if (scores[name] >= limit && scores[name] > hit.score) hit = { category: name.split("/")[0], score: scores[name] };
  return hit;
}

function today() {
  return new Date().toISOString().slice(0, 10).replace(/-/g, "");
}

// 하루 사용 횟수 +1 (서버 공용 DB limits/…, 앱은 못 읽음). 한도를 넘으면 false
async function bumpDaily(kind, uid, limit) {
  let over = false;
  await db.ref(`limits/${kind}/${uid}/${today()}`).transaction((cur) => {
    const n = (cur || 0) + 1;
    over = n > limit;
    return over ? cur : n;
  });
  return !over;
}

// 받는 값: kind(nickname/tip) · text
// 순서: 서버 규칙(moderationRules.js) → 걸리면 바로 거부 → 통과한 글만 Moderation API
// 돌려주는 값: { allowed, category }  — 오류(throw)면 앱은 1차 금칙어 검사만 믿고 통과시킴
exports.checkText = onCall({ region: REGION, memory: "256MiB", timeoutSeconds: 30, secrets: [OPENAI_API_KEY] }, async (request) => {
  const uid = request.auth?.uid;
  if (!uid) throw new HttpsError("unauthenticated", "로그인이 필요합니다");
  const d = request.data || {};
  const kind = d.kind === "nickname" ? "nickname" : d.kind === "tip" ? "tip" : null;
  const text = typeof d.text === "string" ? d.text.trim() : "";
  if (!kind || !text || text.length > MAX_TEXT_LENGTH) throw new HttpsError("invalid-argument", "kind·text(1~40자) 필요");
  if (!(await bumpDaily("check", uid, CHECK_DAILY_LIMIT))) throw new HttpsError("resource-exhausted", "오늘 검사 횟수 초과");

  let category = checkRules(kind, text);
  let by = "rule", score = 0;
  if (!category) {
    by = "api";
    try {
      ({ category, score } = await moderate(text));
    } catch (e) {
      logger.error("검사 API 오류", { uid, kind, error: String(e?.message || e) });
      throw new HttpsError("unavailable", "검사 실패");
    }
  }

  const result = { allowed: !category, category: category || "ok" };
  logger.info("닉네임·팁 검사", { uid, kind, text, ...result, by, score });
  return result;
});

const UID_PATTERN = /^[A-Za-z0-9_-]{1,128}$/;
const TIP_KEY_PATTERN = /^[A-Za-z0-9_]{1,64}$/;
const clip = (v, n) => (typeof v === "string" ? v.slice(0, n) : "");

// 받는 값: targetUid · nickname · text(신고한 글) · source(tip/multi) · tipKey(팁이면 clearTips 아래 key)
// 기록: 랭킹 DB reports/{targetUid}/{신고자 uid} (앱은 못 읽음, 콘솔에서 확인)
// 서로 다른 신고자가 REPORT_HIDE_COUNT명 이상이면 clearTipBans/{targetUid} 기록 + 신고된 팁 삭제
//   → 앱은 그 유저 팁을 안 보여 주고, 규칙(ranking.rules.json)이 새 팁 쓰기를 막음. 풀어 주려면 콘솔에서 clearTipBans/{uid} 삭제
exports.reportUser = onCall({ region: REGION, memory: "256MiB", timeoutSeconds: 30, secrets: [DISCORD_SAFETY_WEBHOOK] }, async (request) => {
  const uid = request.auth?.uid;
  if (!uid) throw new HttpsError("unauthenticated", "로그인이 필요합니다");
  const d = request.data || {};
  const targetUid = typeof d.targetUid === "string" ? d.targetUid : "";
  const source = d.source === "multi" ? "multi" : "tip";
  const tipKey = typeof d.tipKey === "string" && TIP_KEY_PATTERN.test(d.tipKey) ? d.tipKey : "";
  if (!UID_PATTERN.test(targetUid)) throw new HttpsError("invalid-argument", "targetUid 필요");
  if (targetUid === uid) throw new HttpsError("invalid-argument", "자기 자신은 신고할 수 없음");
  if (!(await bumpDaily("report", uid, REPORT_DAILY_LIMIT))) throw new HttpsError("resource-exhausted", "오늘 신고 횟수 초과");

  const reportsRef = rankingDb.ref(`reports/${targetUid}`);
  await reportsRef.child(uid).set({
    source,
    tipKey,
    nickname: clip(d.nickname, 20),
    text: clip(d.text, MAX_TEXT_LENGTH),
    at: Date.now(),
  });

  const snap = await reportsRef.get();
  const count = snap.numChildren();
  let hidden = false;
  if (count >= REPORT_HIDE_COUNT) {
    const banRef = rankingDb.ref(`clearTipBans/${targetUid}`);
    if (!(await banRef.get()).exists()) {
      await banRef.set({ nickname: clip(d.nickname, 20), count, at: Date.now() });
      logger.warn("신고 누적 → 팁 숨김", { targetUid, nickname: d.nickname, count });
    }
    // 신고된 팁 삭제 (금지 목록을 모르는 예전 앱에서도 안 보이게)
    const tipKeys = new Set();
    snap.forEach((c) => { const k = c.child("tipKey").val(); if (k && TIP_KEY_PATTERN.test(k)) tipKeys.add(k); });
    await Promise.all([...tipKeys].map((k) => rankingDb.ref(`clearTips/${k}/${targetUid}`).remove()));
    hidden = true;
  }

  logger.info("신고", { reporter: uid, targetUid, source, tipKey, count });
  await checkSafetyAlert(targetUid, clip(d.nickname, 20), { kind: "신고", source, text: clip(d.text, MAX_TEXT_LENGTH) });
  return { count, hidden };
});

// (2026-12-29 사용자) 숨기기 기록: 랭킹 DB blocks/{targetUid}/{숨긴 사람 uid} (앱은 못 읽음). 화면에서 숨기는 건 앱이 이미 함
//   받는 값: targetUid · nickname · source(tip/multi). 신고와 합쳐 운영자 알림(checkSafetyAlert)에 씀
//   앱에서 숨김을 풀어도 기록은 남음 (= "숨기기를 누른 사람 수")
exports.hideUser = onCall({ region: REGION, memory: "256MiB", timeoutSeconds: 30, secrets: [DISCORD_SAFETY_WEBHOOK] }, async (request) => {
  const uid = request.auth?.uid;
  if (!uid) throw new HttpsError("unauthenticated", "로그인이 필요합니다");
  const d = request.data || {};
  const targetUid = typeof d.targetUid === "string" ? d.targetUid : "";
  const source = d.source === "multi" ? "multi" : "tip";
  if (!UID_PATTERN.test(targetUid)) throw new HttpsError("invalid-argument", "targetUid 필요");
  if (targetUid === uid) throw new HttpsError("invalid-argument", "자기 자신은 숨길 수 없음");
  if (!(await bumpDaily("hide", uid, HIDE_DAILY_LIMIT))) throw new HttpsError("resource-exhausted", "오늘 숨기기 횟수 초과");

  await rankingDb.ref(`blocks/${targetUid}/${uid}`).set({ source, nickname: clip(d.nickname, 20), at: Date.now() });
  logger.info("숨기기", { blocker: uid, targetUid, source });
  await checkSafetyAlert(targetUid, clip(d.nickname, 20), { kind: "숨기기", source, text: "" });
  return { ok: true };
});

// 신고하거나 숨긴 사람(중복 제외) 수가 SAFETY_ALERT_STEP의 배수를 새로 넘으면 디스코드로 알림 (10명 → 20명 → …)
//   알림 기록 = 랭킹 DB safetyAlerts/{targetUid} = { count(마지막으로 알린 사람 수), nickname, at }
async function checkSafetyAlert(targetUid, nickname, last) {
  try {
    const [reports, blocks] = await Promise.all([rankingDb.ref(`reports/${targetUid}`).get(), rankingDb.ref(`blocks/${targetUid}`).get()]);
    const reporters = new Set(Object.keys(reports.val() || {}));
    const blockers = new Set(Object.keys(blocks.val() || {}));
    const total = new Set([...reporters, ...blockers]).size;
    if (total < SAFETY_ALERT_STEP) return;

    let alerted = 0;
    const res = await rankingDb.ref(`safetyAlerts/${targetUid}`).transaction((cur) => {
      const prev = cur?.count || 0;
      if (Math.floor(total / SAFETY_ALERT_STEP) <= Math.floor(prev / SAFETY_ALERT_STEP)) return; // 이미 이 단계 알림을 보냄
      alerted = total;
      return { count: total, nickname, at: Date.now() };
    });
    if (!res.committed || !alerted) return;

    // 최근 신고 글 3개 (내용 확인용)
    const texts = [];
    reports.forEach((c) => { const t = c.child("text").val(); if (t) texts.push({ t, at: c.child("at").val() || 0 }); });
    texts.sort((a, b) => b.at - a.at);
    const lines = [
      `🚨 **신고·숨김 ${alerted}명 도달**`,
      `닉네임: ${nickname || "-"}`,
      `uid: \`${targetUid}\``,
      `신고 ${reporters.size}명 · 숨기기 ${blockers.size}명 (겹치는 사람 빼고 ${total}명)`,
      `마지막: ${last.kind} (${last.source === "multi" ? "멀티" : "클리어 팁"})`,
    ];
    if (texts.length) lines.push(`최근 신고 글: ${texts.slice(0, 3).map((x) => `"${x.t}"`).join(" / ")}`);
    lines.push(`확인: 랭킹 DB reports/${targetUid} · blocks/${targetUid}`);
    await sendDiscord(lines.join("\n"));
    logger.warn("신고·숨김 알림", { targetUid, nickname, total, reporters: reporters.size, blockers: blockers.size });
  } catch (e) {
    logger.error("신고·숨김 알림 실패", { targetUid, error: String(e?.message || e) });
  }
}

async function sendDiscord(content) {
  const url = (DISCORD_SAFETY_WEBHOOK.value() || "").trim();
  if (!url) { logger.warn("DISCORD_SAFETY_WEBHOOK 없음 → 알림 안 보냄", { content }); return; }
  const res = await fetch(url, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    // allowed_mentions 비움 = 닉네임에 @everyone 같은 글이 있어도 아무도 호출 안 됨
    body: JSON.stringify({ content: content.slice(0, 1900), allowed_mentions: { parse: [] } }),
    signal: AbortSignal.timeout(10000),
  });
  if (!res.ok) throw new Error(`디스코드 HTTP ${res.status} ${(await res.text()).slice(0, 200)}`);
}

// (2026-12-28 사용자) 매일 새벽 4시(한국): 1년 지난 신고 기록(reports)·숨김 유저(clearTipBans) 삭제
//   (2026-12-29) 숨기기 기록(blocks)·알림 기록(safetyAlerts)도 1년
//   숨김이 지워진 유저는 다시 팁을 쓸 수 있음. 기간 = reportCleanup.js RETENTION_MS
exports.cleanupReports = onSchedule({ schedule: "0 4 * * *", timeZone: "Asia/Seoul", region: REGION, memory: "256MiB", timeoutSeconds: 120, retryCount: 1 }, async () => {
  const [reports, bans, blocks, alerts] = await Promise.all(["reports", "clearTipBans", "blocks", "safetyAlerts"].map((k) => rankingDb.ref(k).get()));
  const paths = expiredPaths(reports.val(), bans.val(), Date.now(), blocks.val(), alerts.val());
  if (paths.length > 0) await rankingDb.ref().update(Object.fromEntries(paths.map((p) => [p, null])));
  logger.info("신고 기록 정리", { deleted: paths.length });
});
