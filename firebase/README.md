# Firebase Realtime Database 보안 규칙 (원본)

콘솔(Realtime Database → 규칙)에 붙여 넣어 게시. 규칙을 바꾸면 이 파일도 같이 고칠 것.

- `ranking.rules.json` → 랭킹 DB (`dreamofslime-ranking`): rankings · shardMap · clearTips(.indexOn updatedAt·pinned, 금지된 유저는 쓰기 X) · clearTipConfig · clearTipBans(읽기만) · reports(앱 접근 X, 함수만)
- `userdata.rules.json` → 유저 데이터 DB (`dreamofslime-userdatas-1`, `-2`): users/{uid} 본인만
- `shared.rules.json` → 서버 공용 DB (`dreamofslime-37cb2-default-rtdb`): nicknames/{소문자 닉네임} = uid (닉네임 중복 확인, 본인만 선점·해제)
- `common.rules.json` → 플레이 기록 DB (`dreamofslime-multigame-common-data`): meta/nextIndex(올린 판 수) · index/{0~99}(요약) · records/{0~99}(기록 JSON) — 100칸 돌려쓰기, 멀티 AI 봇이 읽음
- `gamedata-prod.rules.json` → 서버 게임 수치 프로덕션 DB (`gamedata-prod`): gameData 누구나 읽기, 쓰기 = 관리자 키(Database secret)만 — 앱이 읽는 곳
- `gamedata-dev.rules.json` → 서버 게임 수치 개발 DB (`gamedata-dev`): 로그인 없이 읽기·쓰기 (에디터 창 Tools/Data/Remote Game Data에서 올려 확인, 테스트 모드 '개발 DB' 체크 시 앱도 여기서 읽음)
- `multi.rules.json` → 멀티 게임 DB (`dreamofslime-mutlgame-data1`): lobby(대기열) · rooms/{방 번호}(.indexOn createdAt, gameData = 방을 만든 사람의 게임 수치 JSON 문자열, 시작 전 한 번만). 방 삭제는 시작(fullAt, 없으면 createdAt) 5시간이 지난 방만 허용 — 앱이 대기열에 들어갈 때 오래된 방을 지움

콘솔에서 직접 넣는 데이터(운영자 고정 팁 `pinned: true`, 금칙어 `clearTipConfig/bannedWords`)는 규칙과 상관없이 들어감.
운영자 팁 예: `clearTips/Normal_0/admin_1 = { nickname, text, updatedAt: 0, pinned: true }` (key 이름은 `updatedAt`)

## 결제 영수증 확인 (Cloud Functions `verifyPurchase`, 2026-12-18)

앱(`PurchaseVerifier.cs`)이 결제마다 이 함수를 불러 진짜 결제인지 확인한 뒤에만 지급한다. 코드 = `functions/index.js`, 지역 = 서울(`asia-northeast3`).
기록 = 서버 공용 DB `purchases/{google|apple}/{영수증 해시}` (규칙상 앱은 못 읽고 Admin SDK만 씀 → `shared.rules.json` 수정 필요 없음).

처음 한 번 설정:
1. Firebase 프로젝트를 **Blaze(종량제) 요금제**로 (Functions는 Blaze만 가능. 이 정도 호출량은 무료 한도 안)
2. Google Cloud 콘솔(프로젝트 `dreamofslime-37cb2`) → API 및 서비스 → **Google Play Android Developer API 사용**
3. Play Console → 사용자 및 권한 → 새 사용자 초대 → 이메일 = `{프로젝트 번호}-compute@developer.gserviceaccount.com`
   (Functions 기본 서비스 계정. 함수를 한 번 배포한 뒤 Cloud 콘솔 IAM에서 정확한 이메일 확인) → 앱 권한: **재무 데이터 보기, 주문 및 구독 관리**
   → 권한이 퍼지는 데 최대 하루 걸릴 수 있음 (그동안 확인 실패 = 앱은 "확인이 늦어짐"으로 보류)
4. App Store Connect 앱이 생기면 앱 정보의 **Apple ID(숫자)**를 `functions/.env`에 `APPLE_APP_ID=…` (2026-12-28 넣음: 6852370196) (비어 있으면 Sandbox = TestFlight·심사 결제만 통과)

배포 (이 폴더 `firebase/`에서):
```
cd functions && npm install && cd ..
firebase deploy --only functions
```
로그: `firebase functions:log --only verifyPurchase`

- Apple 루트 인증서 = `functions/certs/` (apple.com/certificateauthority, G3·G2. 2039년까지)
- 테스트: Play Console 라이선스 테스터 결제 / TestFlight Sandbox 결제도 정상 통과 (기록에 `test: true`)

## 닉네임·팁 검사 / 신고 (Cloud Functions `checkText`·`reportUser`, 2026-12-28)

앱 = `Assets/1.Scripts/Util/Moderation/` (`TextModeration.cs`, `UserReport.cs`). 지역 = 서울(`asia-northeast3`).

- `checkText` : 닉네임·클리어 팁을 **저장할 때만** 2차 검사 (1차 = 앱의 금칙어 목록)
  - 서버 규칙(`functions/moderationRules.js`: 변형 욕설·링크·연락처·광고·운영자 사칭) → 통과한 글만 OpenAI Moderation API(`omni-moderation-latest`, 무료: 혐오·괴롭힘·성적·자해·불법). 기준 점수 = `index.js` `MODERATION_LIMITS`
  - 돌려주는 값 `{ allowed, category }`. 오류면 앱은 1차 검사만 믿고 통과(서버 장애로 닉네임을 못 정하는 일 없게)
  - 한 사람 하루 60회까지 (`limits/check/{uid}/{날짜}`, 서버 공용 DB, 앱은 못 읽음)
  - 로그에 검사한 글·결과가 남음: `firebase functions:log --only checkText`
- `reportUser` : 팁·멀티 상대 신고 → 랭킹 DB `reports/{대상 uid}/{신고자 uid} = { source, tipKey, nickname, text, at }`
  - 서로 다른 5명이 신고하면 `clearTipBans/{대상 uid}` 기록 + 신고된 팁 삭제 → 앱이 그 유저 팁을 안 보여 주고, 규칙이 새 팁 쓰기를 막음
  - **잘못 숨겨졌으면** 콘솔에서 `clearTipBans/{uid}` 삭제 (+ 필요하면 `reports/{uid}` 삭제)
  - 한 사람 하루 30회까지 (`limits/report/…`)
- `cleanupReports` : 매일 04:00(한국) 1년 지난 `reports`·`clearTipBans` 삭제 (개인정보처리방침 제3조, 기간 = `functions/reportCleanup.js`). 숨김이 지워지면 그 유저는 다시 팁을 쓸 수 있음

처음 한 번 설정:
1. OpenAI API 키 만들기 (platform.openai.com → API keys. ChatGPT 구독과 별개)
2. 비밀값 등록 (이 폴더 `firebase/`에서): `firebase functions:secrets:set OPENAI_API_KEY` → 키 붙여 넣기
3. `ranking.rules.json`을 랭킹 DB 규칙에 붙여 넣고 게시 (clearTipBans 읽기 · 금지 유저 쓰기 막기)
4. 배포: `cd functions && npm install && cd .. && firebase deploy --only functions`

신고 확인: 콘솔 → 랭킹 DB → `reports` (대상 uid별, 신고자 수 = 자식 수). 앱 설정 창 [신고·숨김] → [문의하기]로 메일도 올 수 있음

## 신고·숨김 디스코드 알림 (Cloud Functions `hideUser` + `reportUser`, 2026-12-29)

- `hideUser` : 앱에서 [숨기기]를 누르면 랭킹 DB `blocks/{대상 uid}/{숨긴 사람 uid} = { source, nickname, at }` (한 사람 하루 30회, `limits/hide/…`). 앱에서 숨김을 풀어도 기록은 남음
- 신고(`reports`)나 숨기기(`blocks`)를 한 사람이 **겹치는 사람 빼고 10명·20명·30명…이 될 때마다** 디스코드 웹훅으로 메시지 (닉네임·uid·신고/숨김 수·최근 신고 글). 보낸 단계 = `safetyAlerts/{대상 uid}.count`
- 1년 지난 `blocks`·`safetyAlerts`도 `cleanupReports`가 지움
- 메시지는 아무도 멘션하지 않음(`allowed_mentions` 비움) → 알림을 받으려면 그 채널 알림 설정을 "모든 메시지"로

처음 한 번 설정:
1. 디스코드에서 **나만 있는 서버**를 만들거나(왼쪽 + → 직접 만들기) 기존 서버에 **비공개 채널**(채널 만들기 → 비공개 채널 켬, 나만 추가)
2. 그 채널 ⚙ 채널 편집 → 연동 → 웹후크 → 새 웹후크 → **웹후크 URL 복사**
3. 비밀값 등록 (이 폴더 `firebase/`에서): `firebase functions:secrets:set DISCORD_SAFETY_WEBHOOK` → URL 붙여 넣기
   - URL을 아는 사람은 그 채널에 글을 쓸 수 있으니 공유·커밋하지 말 것 (새어 나가면 디스코드에서 웹후크 삭제 후 새로 만들어 다시 등록)
4. 배포: `firebase deploy --only functions:reportUser,functions:hideUser,functions:cleanupReports`
   - 비밀값을 등록하기 전에 배포하면 실패함 (함수가 비밀값을 씀)
5. 확인: 테스트 계정 10개로 한 유저를 신고·숨기기 하거나, 로그 `firebase functions:log --only hideUser`
