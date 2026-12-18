# Firebase Realtime Database 보안 규칙 (원본)

콘솔(Realtime Database → 규칙)에 붙여 넣어 게시. 규칙을 바꾸면 이 파일도 같이 고칠 것.

- `ranking.rules.json` → 랭킹 DB (`dreamofslime-ranking`): rankings · shardMap · clearTips(.indexOn updatedAt·pinned) · clearTipConfig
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
4. App Store Connect 앱이 생기면 앱 정보의 **Apple ID(숫자)**를 `functions/.env`에 `APPLE_APP_ID=1234567890` (비어 있으면 Sandbox = TestFlight·심사 결제만 통과)

배포 (이 폴더 `firebase/`에서):
```
cd functions && npm install && cd ..
firebase deploy --only functions
```
로그: `firebase functions:log --only verifyPurchase`

- Apple 루트 인증서 = `functions/certs/` (apple.com/certificateauthority, G3·G2. 2039년까지)
- 테스트: Play Console 라이선스 테스터 결제 / TestFlight Sandbox 결제도 정상 통과 (기록에 `test: true`)
