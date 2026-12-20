#!/usr/bin/env node
// AAB → Google Play 트랙(기본 internal) 업로드. 의존 패키지 없음 (Node 18+ fetch·crypto).
//   node Tools/play-upload.mjs <aab> [-m 릴리스 노트]
// 환경 변수 (~/.kingslime-release/config.sh):
//   PLAY_SERVICE_ACCOUNT_JSON  서비스 계정 키 JSON 경로 (Play Console → 사용자 및 권한에서 이 계정에 앱 권한 부여)
//   PLAY_PACKAGE               기본 com.BEI.BeHero
//   PLAY_TRACK                 기본 internal (alpha = 비공개, beta = 공개 테스트)
//   PLAY_NOTES_LANG            릴리스 노트 언어, 기본 ko-KR (스토어 등록정보에 있는 언어여야 함)
import { readFileSync } from 'node:fs';
import { createSign } from 'node:crypto';

const args = process.argv.slice(2);
const aab = args[0];
const mi = args.indexOf('-m');
const notes = mi >= 0 ? (args[mi + 1] ?? '') : '';
if (!aab || !aab.endsWith('.aab')) die('사용법: node Tools/play-upload.mjs <file.aab> [-m 노트]');

const keyPath = process.env.PLAY_SERVICE_ACCOUNT_JSON || die('PLAY_SERVICE_ACCOUNT_JSON 없음 (~/.kingslime-release/config.sh)');
const pkg = process.env.PLAY_PACKAGE || 'com.BEI.BeHero';
const track = process.env.PLAY_TRACK || 'internal';
const lang = process.env.PLAY_NOTES_LANG || 'ko-KR';
const API = `https://androidpublisher.googleapis.com/androidpublisher/v3/applications/${pkg}`;
const UPLOAD = `https://androidpublisher.googleapis.com/upload/androidpublisher/v3/applications/${pkg}`;

function die(msg) { console.error(msg); process.exit(1); }

async function accessToken() {
  const key = JSON.parse(readFileSync(keyPath, 'utf8'));
  const now = Math.floor(Date.now() / 1000);
  const b64 = o => Buffer.from(JSON.stringify(o)).toString('base64url');
  const body = `${b64({ alg: 'RS256', typ: 'JWT' })}.${b64({
    iss: key.client_email, scope: 'https://www.googleapis.com/auth/androidpublisher',
    aud: 'https://oauth2.googleapis.com/token', iat: now, exp: now + 3600,
  })}`;
  const jwt = `${body}.${createSign('RSA-SHA256').update(body).sign(key.private_key, 'base64url')}`;
  const res = await fetch('https://oauth2.googleapis.com/token', {
    method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({ grant_type: 'urn:ietf:params:oauth:grant-type:jwt-bearer', assertion: jwt }),
  });
  const j = await res.json();
  if (!res.ok) die(`서비스 계정 인증 실패: ${JSON.stringify(j)}`);
  return j.access_token;
}

const token = await accessToken();
async function call(method, url, body, contentType = 'application/json') {
  const res = await fetch(url, {
    method, body: body === undefined ? undefined : (contentType === 'application/json' ? JSON.stringify(body) : body),
    headers: { Authorization: `Bearer ${token}`, 'Content-Type': contentType },
  });
  const text = await res.text();
  const json = text ? JSON.parse(text) : {};
  return { ok: res.ok, json, msg: json.error?.message ?? text };
}
async function must(method, url, body, contentType) {
  const r = await call(method, url, body, contentType);
  if (!r.ok) die(`Play API 실패 (${method} ${url.replace(API, '').replace(UPLOAD, '')}): ${r.msg}`);
  return r.json;
}

const edit = await must('POST', `${API}/edits`, {});
console.log(`AAB 업로드 중 … (${pkg}, ${track})`);
const bundle = await must('POST', `${UPLOAD}/edits/${edit.id}/bundles?uploadType=media`,
  readFileSync(aab), 'application/octet-stream');
const versionCode = String(bundle.versionCode);

const release = status => ({
  track,
  releases: [{
    versionCodes: [versionCode], status,
    ...(notes ? { releaseNotes: [{ language: lang, text: notes.slice(0, 500) }] } : {}),
  }],
});
let status = 'completed';
let r = await call('PUT', `${API}/edits/${edit.id}/tracks/${track}`, release(status));
if (!r.ok && /draft app/i.test(r.msg)) { // 한 번도 출시 안 한 앱은 초안만 가능 → 콘솔에서 [출시 시작]
  status = 'draft';
  r = await call('PUT', `${API}/edits/${edit.id}/tracks/${track}`, release(status));
}
if (!r.ok) die(`트랙 지정 실패: ${r.msg}`);
await must('POST', `${API}/edits/${edit.id}:commit`);

console.log(`Play ${track} 업로드 완료: versionCode ${versionCode} (${status === 'draft'
  ? '초안 — 앱이 아직 출시 전이라 Play Console에서 [출시 검토 → 출시 시작]을 눌러야 테스터에게 감'
  : '테스터에게 바로 배포'})`);
