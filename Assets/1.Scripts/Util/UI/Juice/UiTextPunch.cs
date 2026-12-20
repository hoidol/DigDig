using System.Text.RegularExpressions;
using DG.Tweening;
using TMPro;
using UnityEngine;

// (2026-12-19) 숫자 글씨가 바뀌면 한 번 통 튀고, 늘어난 숫자는 촤르륵 올라감(예: 3 → 4 → 5).
// "5/5"처럼 앞 숫자만 바뀌는 형식도 됨. 글씨를 쓰는 코드는 그대로 두고, 바뀐 걸 보고 따라 움직임.
// 붙이기 = 메뉴 Tools/UI/Juice/Apply To Open Scene (재화·주사위 코인 글씨).
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class UiTextPunch : MonoBehaviour
{
    public float punch = 0.22f;
    public float punchTime = 0.3f;
    [Tooltip("늘어난 숫자를 굴려서 보여주기")]
    public bool rollUp = true;
    public float rollTime = 0.45f;

    static readonly Regex numberRx = new Regex(@"^(\D*?)(\d+)(.*)$");

    TMP_Text text;
    string lastSeen;
    string lastWritten;
    Tween punchTween;
    Vector3 baseScale = Vector3.one;
    bool rolling;
    string rollPrefix, rollSuffix;
    int rollFrom, rollTo;
    float rollStart;

    void Awake()
    {
        text = GetComponent<TMP_Text>();
        baseScale = transform.localScale;
        if (baseScale.sqrMagnitude < 0.0001f)
            baseScale = Vector3.one;
    }

    void OnEnable()
    {
        // 켜질 때 값은 그대로 받아들임 (켜질 때마다 튀지 않게)
        lastSeen = text.text;
        lastWritten = null;
        rolling = false;
    }

    void LateUpdate()
    {
        string now = text.text;
        if (rolling)
        {
            if (now != lastWritten)
            {
                // 굴리는 중에 코드가 새 값을 씀 → 그 값 기준으로 다시
                rolling = false;
                OnChanged(DisplayedValue(), now);
                return;
            }
            float k = Mathf.Clamp01((Time.unscaledTime - rollStart) / Mathf.Max(0.05f, rollTime));
            int v = Mathf.RoundToInt(Mathf.Lerp(rollFrom, rollTo, 1f - (1f - k) * (1f - k)));
            Write($"{rollPrefix}{v}{rollSuffix}");
            if (k >= 1f)
            {
                rolling = false;
                lastSeen = text.text;
            }
            return;
        }
        if (now == lastSeen)
            return;
        OnChanged(lastSeen, now);
    }

    string DisplayedValue() => lastWritten ?? lastSeen;

    void OnChanged(string before, string after)
    {
        lastSeen = after;
        Punch();
        if (!rollUp || before == null)
            return;
        Match a = numberRx.Match(before);
        Match b = numberRx.Match(after);
        if (!a.Success || !b.Success || a.Groups[1].Value != b.Groups[1].Value || a.Groups[3].Value != b.Groups[3].Value)
            return;
        if (!int.TryParse(a.Groups[2].Value, out int from) || !int.TryParse(b.Groups[2].Value, out int to) || to <= from + 1)
            return;
        rolling = true;
        rollPrefix = b.Groups[1].Value;
        rollSuffix = b.Groups[3].Value;
        rollFrom = from;
        rollTo = to;
        rollStart = Time.unscaledTime;
        Write($"{rollPrefix}{from}{rollSuffix}");
    }

    void Write(string s)
    {
        lastWritten = s;
        text.text = s;
    }

    void Punch()
    {
        if (punch <= 0f)
            return;
        punchTween?.Kill();
        transform.localScale = baseScale;
        punchTween = transform.DOPunchScale(baseScale * punch, punchTime, 6, 0.6f).SetUpdate(true);
    }

    void OnDisable()
    {
        punchTween?.Kill();
        transform.localScale = baseScale;
        if (rolling)
        {
            rolling = false;
            Write($"{rollPrefix}{rollTo}{rollSuffix}");
        }
    }
}
