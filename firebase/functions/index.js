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
const { defineString } = require("firebase-functions/params");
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

const db = getDatabaseWithUrl(PURCHASE_DB_URL, initializeApp());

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
