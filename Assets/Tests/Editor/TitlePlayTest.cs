using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// (2026-11-27) 닉네임 규칙 (2~10자 · 금칙어 X · 기본값(GUID) X)
public class NicknameRuleTest
{
    [TestCase("슬라임", true)]
    [TestCase("  슬라임슬  ", true)] // 앞뒤 공백은 정리 (2자)
    [TestCase("Slime99", true)]
    [TestCase("슬라임 슬", false)]   // 가운데 공백 X
    [TestCase("슬라임!", false)]     // 특수문자 X
    [TestCase("ㅋㅋ", false)]     // 자모만 X
    [TestCase("슬라임_슬", false)]
    [TestCase("a", false)]       // 너무 짧음
    [TestCase("12345678901", false)] // 11자
    [TestCase("시발놈", false)]   // 금칙어
    [TestCase("", false)]
    [TestCase("すらいむ", true)]   // (2026-11-30) 일본어 히라가나·가타카나·한자
    [TestCase("スライムー", true)]
    [TestCase("勇者見習い", true)]
    [TestCase("史莱姆", true)]     // 간체
    [TestCase("史萊姆勇者", true)] // 번체
    [TestCase("ｽﾗｲﾑ", false)]     // 반각 가나 X
    [TestCase("勇者・魔王", false)] // 가운뎃점 X
    [TestCase("死ね死ね", false)]   // 금칙어
    [TestCase("傻逼勇者", false)]
    public void Validate(string raw, bool ok)
    {
        Assert.AreEqual(ok, UserMyInfoManager.ValidateNickname(raw, out _) == null);
    }

    [TestCase("a.b")]
    [TestCase("a/b")]
    [TestCase("[슬라임]")]
    public void ServerKeyChars_NotAllowed(string raw) => Assert.IsNotNull(UserMyInfoManager.ValidateNickname(raw, out _));

    // (2026-11-30) AI 봇 닉네임: 언어마다 목록, 모두 닉네임 규칙 통과, 방장 언어가 대부분
    [Test]
    public void AiNicknames_Valid()
    {
        foreach (string name in MultiGame.AllAiNames)
        {
            Assert.IsNull(UserMyInfoManager.ValidateNickname(name, out _), "봇 이름: " + name);
            Assert.IsNull(UserMyInfoManager.ValidateNickname(name + "999".Substring(0, System.Math.Max(0, System.Math.Min(3, UserMyInfoManager.NICKNAME_MAX - name.Length))), out _), "봇 이름+숫자: " + name);
        }
        var rng = new System.Random(1);
        int ja = 0;
        for (int i = 0; i < 1000; i++)
        {
            string n = MultiGame.RandomAiNickname(rng, LanguageType.ja);
            Assert.IsNull(UserMyInfoManager.ValidateNickname(n, out _), n);
            if (System.Linq.Enumerable.Any(n, ch => ch >= 0x3041 && ch <= 0x30FF))
                ja++;
        }
        Assert.Greater(ja, 550, "방장이 일본어면 대부분 일본어 이름");
    }

    [Test]
    public void Guid_IsNotNickname()
    {
        Assert.IsNotNull(UserMyInfoManager.ValidateNickname(System.Guid.NewGuid().ToString(), out _), "기본값(GUID)은 닉네임이 아님");
    }
}

// (2026-11-27) Title 씬: (에디터 = 로그인 단계 건너뜀) 닉네임이 없으면 입력 창 → 잘못된 값은 오류 → 정하면 Lobby
public class TitlePlayTest : InGamePlayTestBase
{
    const string TITLE_SCENE = "Assets/4.Scenes/Title.unity";

    [UnityTest]
    public IEnumerator Title_Nickname_ThenLobby()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(TITLE_SCENE); yield return new EnterPlayMode(); }
        yield return WaitUntilReady(() => UserDataManager.Instance != null && Object.FindFirstObjectByType<TitleManager>() != null, "Title이 안 열림");
        yield return Body();
        AssertNoErrors();
    }

    static IEnumerator WaitFor(System.Func<bool> cond, string msg, float seconds = 20f)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (!cond())
        {
            Assert.Less(EditorApplication.timeSinceStartup, end, msg);
            if (EditorApplication.isPaused)
                EditorApplication.isPaused = false;
            yield return null;
        }
    }

    // (2026-12-29) 2026-12-13 타이틀 인트로(Timeline)·2026-12-25 게임 소개 툰(처음 실행 때, 컷마다 5초 자동 = 약 1분)이
    //   닉네임 창보다 먼저 나옴 → 테스트는 둘 다 건너뛰고 닉네임 창을 기다림. 툰 [건너뛰기]가 남기는 "봤음" 기록은 끝나고 되돌림
    static void SkipIntros()
    {
        IntroToon toon = Object.FindFirstObjectByType<IntroToon>();
        if (toon != null && toon.gameObject.activeInHierarchy && toon.skipButton != null)
            toon.skipButton.onClick.Invoke();
        TitleIntro intro = Object.FindFirstObjectByType<TitleIntro>();
        if (intro != null && !intro.IsDone)
            intro.Skip();
    }

    IEnumerator Body()
    {
        int prevToonSeen = PlayerPrefs.GetInt(IntroToon.SEEN_KEY, 0);
        try
        {
            yield return BodyInner();
        }
        finally
        {
            PlayerPrefs.SetInt(IntroToon.SEEN_KEY, prevToonSeen);
            PlayerPrefs.Save();
        }
    }

    IEnumerator BodyInner()
    {
        var info = UserDataManager.Instance.userMyInfoManager.userMyInfoData;
        if (UserDataManager.Instance.userMyInfoManager.HasNickname)
        {
            // 저장 데이터에 닉네임이 있으면 기본값으로 돌려놓고 Title을 다시 (저장 파일은 테스트 뒤 복원)
            info.nickname = System.Guid.NewGuid().ToString();
            SceneManager.LoadScene("Title");
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "Title" && Object.FindFirstObjectByType<TitleManager>() != null, "Title 다시 열기");
            yield return WaitFrames(2);
        }
        NicknamePanel panel = Object.FindFirstObjectByType<NicknamePanel>(FindObjectsInactive.Include);
        yield return WaitFor(() => { SkipIntros(); return panel.gameObject.activeInHierarchy; }, "닉네임 창이 안 열림");
        Assert.AreEqual("Title", SceneManager.GetActiveScene().name, "닉네임 전에 로비로 감");

        panel.inputField.text = "a";
        panel.Confirm();
        Assert.IsFalse(UserDataManager.Instance.userMyInfoManager.HasNickname, "짧은 닉네임이 저장됨");

        // 중복 닉네임 = 저장 안 됨 (서버 대신 메모리)
        NicknameRegistry.fakeTaken["중복닉"] = "someone";
        panel.inputField.text = "중복닉";
        panel.Confirm();
        Assert.IsFalse(UserDataManager.Instance.userMyInfoManager.HasNickname, "이미 쓰는 닉네임이 저장됨");
        Assert.AreEqual(string.Format(TranslateManager.GetText("Nickname_Taken"), 2, 10), panel.errorText.text, "중복 안내");

        panel.inputField.text = "테스트킹";
        panel.Confirm();
        Assert.AreEqual("테스트킹", info.nickname);
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Lobby", "닉네임을 정했는데 로비로 안 감");
    }
}
