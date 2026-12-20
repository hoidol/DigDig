#!/bin/zsh
# 테스트 배포: 빌드 전용 복사본(~/KingSlime-Build, git worktree)에서 빌드 → Firebase App Distribution / Play 테스트 트랙 업로드.
# 메인 에디터·테스트 복사본(~/KingSlime-Test)의 플랫폼을 건드리지 않는다.
#   Tools/build-release.sh android              Android APK
#   Tools/build-release.sh ios                  iOS IPA (Unity iOS 모듈 + Apple Team ID 필요)
#   Tools/build-release.sh all -m "릴리스 노트"  둘 다 (노트 생략 시 마지막 커밋 메시지)
#   Tools/build-release.sh play                 Android AAB → Play 내부 테스트 트랙 (Tools/play-upload.mjs, PLAY_SERVICE_ACCOUNT_JSON 필요)
#   NO_UPLOAD=1 ...                             빌드만
#   UPLOAD_ONLY=1 ...                           빌드 없이 마지막 빌드 결과(APK·IPA·AAB)만 업로드
# 설정·비밀 값: ~/.kingslime-release/config.sh (git에 넣지 않음, 아래 기본값을 덮어씀)
set -e
MAIN=${MAIN:-${0:A:h:h}}
BUILD=${BUILD:-$HOME/KingSlime-Build}
UNITY=${UNITY:-/Applications/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$MAIN/ProjectSettings/ProjectVersion.txt")/Unity.app/Contents/MacOS/Unity}

# Firebase 앱 ID (com.BEI.BeHero, Assets/google-services.json·GoogleService-Info.plist의 mobilesdk_app_id/GOOGLE_APP_ID)
FIREBASE_ANDROID_APP=1:327107647483:android:ec79d1d6d0db2ed1a21d5e
FIREBASE_IOS_APP=1:327107647483:ios:14939aa6849ce1aba21d5e
FIREBASE_GROUPS=${FIREBASE_GROUPS:-testers}   # App Distribution 테스터 그룹 alias (쉼표 구분)
CONFIG=$HOME/.kingslime-release/config.sh
[[ -f $CONFIG ]] && { set -a; source "$CONFIG"; set +a } # set -a = Unity(ReleaseBuild)가 환경 변수로 읽게 export

PLATFORM=$1; shift || true
NOTES=""
while [[ $# -gt 0 ]]; do
  case $1 in -m) NOTES=$2; shift 2 ;; *) echo "알 수 없는 인자: $1"; exit 1 ;; esac
done
[[ $PLATFORM == (android|ios|all|play) ]] || { echo "사용법: $0 android|ios|all|play [-m 노트]"; exit 1 }
[[ -z $NOTES ]] && NOTES="$(git -C "$MAIN" log -1 --pretty=%s) ($(git -C "$MAIN" rev-parse --short HEAD))"
# 빌드 번호(Android versionCode·iOS build) = 1부터 1씩. 마지막 번호 = ~/.kingslime-release/build-number (Unity 빌드 성공 때 기록)
# Play·Firebase는 같은 번호를 다시 못 쓰므로 이 파일을 지우거나 줄이지 말 것. BUILD_NUMBER=N 으로 직접 지정 가능.
BUILD_NUMBER_FILE=$HOME/.kingslime-release/build-number
LAST_BUILD_NUMBER=$(cat "$BUILD_NUMBER_FILE" 2>/dev/null || echo 0)
if [[ -n $UPLOAD_ONLY ]]; then BUILD_NUMBER=${BUILD_NUMBER:-$LAST_BUILD_NUMBER}
else BUILD_NUMBER=${BUILD_NUMBER:-$((LAST_BUILD_NUMBER + 1))}; fi

# 동시에 두 빌드 금지 (터미널·에디터 창 [Tools/Build/Release Build] 공용, 창은 이 파일로 진행 중 표시)
LOCK=$HOME/.kingslime-release/build.lock
mkdir -p "${LOCK:h}"
if [[ -f $LOCK ]] && kill -0 "$(cat "$LOCK")" 2>/dev/null; then
  echo "다른 빌드가 진행 중입니다 (pid $(cat "$LOCK"))"; exit 1
fi
echo $$ > "$LOCK"
trap 'rm -f "$LOCK"' EXIT

check_keystore() { # 긴 빌드 전에 서명 값 확인. $1 = required(Play는 업로드 키 필수)
  if [[ -n $KS_KEYSTORE_PATH ]]; then
    [[ -f $KS_KEYSTORE_PATH ]] || { echo "키스토어 파일 없음: $KS_KEYSTORE_PATH"; exit 1 }
    keytool -list -keystore "$KS_KEYSTORE_PATH" -storepass "$KS_KEYSTORE_PASS" -alias "$KS_KEY_ALIAS" >/dev/null 2>&1 \
      || { echo "키스토어 비밀번호 또는 별칭(KS_KEY_ALIAS)이 틀림 ($CONFIG)"; exit 1 }
  elif [[ $1 == required ]]; then
    echo "KS_KEYSTORE_PATH 없음 → Play 업로드 불가 ($CONFIG)"; exit 1
  else
    echo "경고: KS_KEYSTORE_PATH 없음 → 디버그 키로 서명 (Play에 올릴 수 없음)"
  fi
}
[[ -z $UPLOAD_ONLY ]] && check_keystore $([[ $PLATFORM == play ]] && echo required)
if [[ $PLATFORM == play && -z $NO_UPLOAD ]]; then
  [[ -f $PLAY_SERVICE_ACCOUNT_JSON ]] || { echo "PLAY_SERVICE_ACCOUNT_JSON 파일 없음 ($CONFIG)"; exit 1 }
fi

OUT=$BUILD/Builds

# 빌드 복사본 준비 + 메인의 커밋·작업 중 변경 동기화
if [[ -n $UPLOAD_ONLY ]]; then
  echo "업로드만 (빌드 생략)"
elif [[ ! -d $BUILD ]]; then
  echo "빌드 복사본 생성: $BUILD (첫 빌드는 에셋 임포트로 오래 걸림)"
  git -C "$MAIN" worktree add --detach "$BUILD" HEAD
fi
if [[ -z $UPLOAD_ONLY ]]; then
TEST=$BUILD "$MAIN/Tools/sync-test-project.sh"
if unity status 2>/dev/null | awk -v p="$BUILD" '$3 == p' | grep -q .; then
  echo "빌드 복사본 에디터가 열려 있습니다. 닫고 다시 실행하세요."; exit 1
fi
fi
mkdir -p "$OUT"

unity_build() { # $1 = method, $2 = buildTarget, $3 = outputPath, $4 = log
  if [[ -n $UPLOAD_ONLY ]]; then
    [[ -e $3 ]] || { echo "업로드할 빌드 결과 없음: $3 (먼저 빌드)"; exit 1 }
    echo "마지막 빌드 사용: $3 ($(stat -f '%Sm' "$3"))"; return
  fi
  echo "Unity 빌드 ($2, #$BUILD_NUMBER) … log: $4"
  if ! "$UNITY" -batchmode -nographics -quit -projectPath "$BUILD" -buildTarget "$2" \
      -executeMethod "ReleaseBuild.$1" -buildNumber "$BUILD_NUMBER" -outputPath "$3" -logFile "$4"; then
    echo "빌드 실패. 로그 발췌:"; grep -E "error CS|\[ReleaseBuild\]|Exception|BuildFailed|FAILURE" "$4" | head -30; exit 1
  fi
  (( BUILD_NUMBER > $(cat "$BUILD_NUMBER_FILE" 2>/dev/null || echo 0) )) && echo $BUILD_NUMBER > "$BUILD_NUMBER_FILE"
}

distribute() { # $1 = file, $2 = app id
  [[ -n $NO_UPLOAD ]] && { echo "업로드 생략: $1"; return }
  firebase appdistribution:distribute "$1" --app "$2" --release-notes "$NOTES" --groups "$FIREBASE_GROUPS"
}

if [[ $PLATFORM == (android|all) ]]; then
  APK=$OUT/Android/Slime.apk
  unity_build BuildAndroid Android "$APK" "$OUT/android.log"
  distribute "$APK" $FIREBASE_ANDROID_APP
fi

if [[ $PLATFORM == play ]]; then
  AAB=$OUT/Android/Slime.aab
  unity_build BuildAndroid Android "$AAB" "$OUT/android-play.log"
  if [[ -n $NO_UPLOAD ]]; then echo "업로드 생략: $AAB"
  else node "$MAIN/Tools/play-upload.mjs" "$AAB" -m "$NOTES"; fi
fi

if [[ $PLATFORM == (ios|all) ]]; then
  XC=$OUT/iOS/Xcode
  if [[ -n $UPLOAD_ONLY ]]; then
    ls "$OUT"/iOS/ipa/*.ipa >/dev/null 2>&1 || { echo "업로드할 IPA 없음 (먼저 빌드)"; exit 1 }
  else
  [[ -n $KS_APPLE_TEAM_ID ]] || { echo "KS_APPLE_TEAM_ID 없음 ($CONFIG)"; exit 1 }
  unity_build BuildIOS iOS "$XC" "$OUT/ios.log"

  # Firebase SDK(CocoaPods)가 있으면 workspace가 생김
  if [[ -d $XC/Unity-iPhone.xcworkspace ]]; then proj=(-workspace "$XC/Unity-iPhone.xcworkspace")
  else proj=(-project "$XC/Unity-iPhone.xcodeproj"); fi
  ARCHIVE=$OUT/iOS/Slime.xcarchive
  echo "Xcode archive … log: $OUT/ios-xcode.log"
  xcodebuild "${proj[@]}" -scheme Unity-iPhone -configuration Release -destination generic/platform=iOS \
    -archivePath "$ARCHIVE" -allowProvisioningUpdates DEVELOPMENT_TEAM=$KS_APPLE_TEAM_ID CODE_SIGN_STYLE=Automatic \
    archive > "$OUT/ios-xcode.log" 2>&1 || { tail -30 "$OUT/ios-xcode.log"; exit 1 }

  # Ad Hoc(release-testing) 서명: 테스터 기기 UDID가 Apple Developer에 등록돼 있어야 설치됨
  cat > "$OUT/iOS/ExportOptions.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>method</key><string>release-testing</string>
  <key>teamID</key><string>$KS_APPLE_TEAM_ID</string>
  <key>signingStyle</key><string>automatic</string>
</dict></plist>
EOF
  rm -rf "$OUT/iOS/ipa"
  xcodebuild -exportArchive -archivePath "$ARCHIVE" -exportPath "$OUT/iOS/ipa" \
    -exportOptionsPlist "$OUT/iOS/ExportOptions.plist" -allowProvisioningUpdates >> "$OUT/ios-xcode.log" 2>&1 \
    || { tail -30 "$OUT/ios-xcode.log"; exit 1 }
  fi
  distribute "$(ls "$OUT"/iOS/ipa/*.ipa | head -1)" $FIREBASE_IOS_APP
fi

echo "완료 #$BUILD_NUMBER: $NOTES"
