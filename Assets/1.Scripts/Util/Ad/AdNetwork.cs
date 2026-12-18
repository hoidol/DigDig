using System;
using UnityEngine;

// 광고 네트워크 공통 기반 클래스 (현재는 AdMob 구현체만 존재)
// placement = 광고를 띄운 곳 이름(로그용, 예 "resurrection"). 광고 단위 ID는 구현체가 종류별로 고름
public abstract class AdNetwork : MonoBehaviour
{
    public bool IsInitialized { get; protected set; }

    public abstract void ShowInterstitial(string placement, Action<bool> callback);
    public abstract void ShowRewarded(string placement, Action<bool> callback);
    public abstract void ShowBanner(string placement, Action<bool> callback);
    public abstract void HideBanner();
}
