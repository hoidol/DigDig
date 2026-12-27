using System;
using UnityEngine;
using Cysharp.Threading.Tasks;

// 로그인 버튼 공통: 진행 중 화면 막기 → 로그인 → 완료 콜백(OnSignInCompleted)
public abstract class FirebaseLoginButtonBase : ButtonUI
{
    protected abstract string LoginName { get; }
    protected abstract UniTask<bool> SignInAsync(FirebaseAuth auth);

    public override void OnClickedBtn()
    {
        LoginAsync().Forget();
    }

    async UniTaskVoid LoginAsync()
    {
        FirebaseAuth auth = FirebaseManager.Instance != null ? FirebaseManager.Instance.firebaseAuth : null;
        if (auth == null || !auth.IsReady)
        {
            ToastCanvas.Toast(TranslateManager.GetText("Server_Connecting_Retry"));
            return;
        }
        if (auth.IsSigningIn)
            return;

        BlockCanvas.Instance.OpenCanvas(string.Format(TranslateManager.GetText("Login_InProgress"), LoginName));
        button.interactable = false;
        try
        {
            bool success = await SignInAsync(auth);
            // (2026-12-25) 로비 등에서 로그인(계정 전환 포함) → 서버 저장 번호가 기기와 다르면 받아서 씬 다시 로드.
            // 타이틀은 TitleManager가 로그인 뒤에 직접 함
            if (success && FindFirstObjectByType<TitleManager>() == null)
            {
                BlockCanvas.Instance.OpenCanvas(TranslateManager.GetText("Loading"));
                FirebaseDatabase.SyncResult sync = await FirebaseManager.Instance.firebaseDB.SyncOnLoginAsync();
                if (sync == FirebaseDatabase.SyncResult.Loaded)
                    UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
        }
        catch (Exception e)
        {
            Debug.LogError(e);
        }
        finally
        {
            BlockCanvas.Instance.CloseCanvas();
            if (this != null)
                button.interactable = true;
        }
    }

    // 세 로그인 버튼 공통 완료 처리 : 성공하면 토스트(설정 창은 그대로 두고 버튼만 갱신), 실패하면 실패 토스트
    protected void OnSignInCompleted(bool success)
    {
        if (!success)
        {
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("Login_Failed"), LoginName));
            return;
        }

        ToastCanvas.Toast(TranslateManager.GetText("Login_Done"));
    }
}
