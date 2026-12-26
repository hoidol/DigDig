# DigDig 기획 노트 (요약)

- **사용자에게는 항상 한글로 답한다.**
- 자세한 기획·변경 이력은 `docs/기획노트_전체.md`(자동으로 읽히지 않음). 특정 기능의 의도·수치·씬 경로가 필요할 때만 그 파일에서 해당 부분을 검색해서 읽는다.
- 이 파일은 짧게 유지한다. 새 기획·변경 기록은 `docs/기획노트_전체.md`에 쓰고, 여기엔 모든 작업에 해당하는 규칙만 둔다.

## 게임 한 줄 요약
용사가 되고 싶은 슬라임(플레이어, 코드 `Slime`)이 경로를 따라오는 적을 막는 머지 디펜스. 브레이크타임에 주사위 코인으로 미니언 카드(장착 5종 중 3장)를 칸에 놓고, 같은 종·같은 레벨끼리 합성(최대 Lv.5 → 진화). 슬라임은 레벨업으로 용사를 고르고 정예 칸·스킬로 미니언과 연계. 마지막 wave 보스 처치 = 클리어(싱글 45 · 멀티 60).
- 기획 판단 기준: "플레이어가 무엇을 고민하게 되는가(배치·선택의 트레이드오프)". 단순 수치 성장은 지양.

## UI 작성 규칙 (반드시)
- 새 UI는 실행 중 코드로 만들지 않는다. **씬/프리팹에 실제 오브젝트로 만들고 컴포넌트 필드에 연결** → 사용자가 에디터에서 직접 수정.
- 만드는 방법 = `Editor/` 메뉴 빌더(`Tools/…/Add … To … Scene`). 열린 에디터가 있으면 `unity` CLI로 메뉴 실행 + 씬 저장(`unity command editor invoke_menu --path …` → `unity command scene save`), 저장 안 한 변경이 있으면 먼저 확인(`scene list_open`의 isDirty). 에디터가 없으면 사용자에게 메뉴 실행 안내.
- **UI 개편 = 후보 여러 개 비교 후 선택**: Layer Lab 부품으로 후보 프리팹(`3.Prefabs/UI/Candidates/{대상}`) → `Tools/UI/UI Picker`(`UiPickerWindow`, 미리보기·[씬에 적용])에 대상 추가. 도우미 `UiKit`.
- 실행 중 코드는 연결된 오브젝트를 쓰기만(없으면 경고 로그). 여러 칸이 필요하면 씬에 템플릿 1개를 두고 복사. 작은 효과(색·Outline)는 코드여도 됨. 테스트 도구 패널은 예외.

## 이름 규칙
- 코드·데이터에 `King` 단어 금지 → `Slime`(예외: `Toad_King`, `kingdom.png`, 폴더 경로). 번들 ID `com.BEI.BeHero`.
- `Slime` = 플레이어 캐릭터, `Minion` = 소환·합성 유닛, `Ally` = 둘 다. 화면 글씨는 "슬라임"/"미니언"/"룬"(코드 `Rune`).
- `Manager` = 씬을 넘어 유지, `Controller` = 씬 한 영역 싱글톤, `Spawner` = 생성 부품, `System` = 풀링·static 규칙.
- 정예 칸(용사 버프 칸) 관련 코드는 `Elite`+Area/Buff/Tile/Minion, 적 엘리트(`EliteEnemy`)와 구분.

## 작업 규칙
- **enum은 프리팹·에셋에 번호로 저장 → 항상 맨 뒤에만 추가**(EffectType, SFXType, StatType 등).
- 화면 글씨는 번역 key로(`Json/Translate.csv`, 열 Key/Kr/En/Ja/ZhHans/ZhHant/Vi, 6개 언어 모두 채움 · 베트남어는 짧고 간결하게). 데이터 시트 문구도 번역 key가 우선 → 시트 한글을 바꾸면 Translate.csv도 같이. 씬 고정 글씨는 `TranslateText`.
- 기획 데이터 = `Assets/Json/**/*.csv` → DataTableImporter(`Tools/Data/Import …`, Play 시 자동)로 에셋 반영. 사용자가 고친 CSV는 그대로 임포트(예전 값으로 덮어쓰지 않음). 구글 시트가 로컬보다 오래됐을 수 있으니 시트 받기는 신중히.
- 미니언 고유 수치는 코드(데이터 클래스 초기값)가 기준, 임포트 때 에셋에 덮어씀.
- 서버 게임 수치(`RemoteGameData`, Firebase `gamedata-prod`/`gamedata-dev` DB `gameData`)가 에셋 값을 런타임에 덮어씀(열 이름 = CSV 열 이름, 올리기 = `Tools/Data/Remote Game Data`). 서버로 조정할 수치 열을 새로 만들면 `RemoteGameDataEntries`에도 추가. 멀티 판은 방을 만들 때의 Firebase 값.
- UI 안 이펙트 = UIParticle 프리팹 `Resources/UIEffect`(`Tools/Effect/Make UI Effect From Selected Particle Prefab`) → `UIEffectSystem.Play(UIEffectType, RectTransform)`. 일반 파티클은 Overlay 캔버스 위에 안 보임.
- 새 캐릭터 그림은 왼쪽을 보게(크기 x 양수), 오른쪽은 코드가 뒤집음. 이펙트 정렬 = OverDefault, 발밑 = UnderDefault. 이펙트 글씨에 회색 금지.
- 새 피해 경로에는 출처(`DamageData.source`/Attacker)를 넣어 피해 집계가 되게.
- 사운드 팩 원본은 git 제외 → 쓸 소리는 `Assets/7.Sounds`로 복사해서 연결. 재생 = `SoundManager.Play(SFXType.X)`.
- 사거리(AttackRange)는 화면에 ×100 표시, 공속(AttackSpeed)은 "분당 N발"(공속 50 = 분당 60발) — 둘 다 `StatData.ToDisplay`/`GetValueToString`으로.
- **사거리 입력 = 화면 값**(450 = 실제 4.5): CSV(Minion·Hero·Slime·Rune·Item)·레벨 스탯·강화 카드 모두. 임포트(또는 적용) 때 `StatData.RangeFromDisplay`로 실제 값 → 에셋·서버 값은 실제 값. 용사 스킬 값의 사거리 자리는 `HeroDataTable.RANGE_SKILL_PARAMS`에 등록. 반경·길이 등 다른 거리 값은 실제 값 그대로.
- 용사 스킬 수치 = 스킬마다 프리팹 `3.Prefabs/Hero/Skill/{용사}/{번호}_{스킬}`(`HeroSkillConfig` 하위), 용사 클래스는 읽기만. 새 스킬도 이 구조로.

## 테스트·빌드
- 테스트는 사용자가 요청할 때만(평소엔 컴파일 확인까지).
- 테스트는 복사본 `~/KingSlime-Test`에서: `Tools/run-tests.sh [필터]`. EditMode 테스트 `Assets/Tests/Editor/`(asmdef 없음). 플레이 테스트 기본 클래스 `InGamePlayTestBase`.
- 미니언 피해 측정은 바뀐 미니언만: `Tools/bench-minions.sh`.
- 빌드·배포: `Tools/build-release.sh android|ios|all` (복사본 `~/KingSlime-Build`).
