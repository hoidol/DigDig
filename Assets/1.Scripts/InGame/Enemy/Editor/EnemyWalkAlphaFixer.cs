using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// (2026-12-01) 적 그림 Walk 클립 첫 프레임 키 정리
//   ① SpriteRenderer 전부 알파 1(255): Dead 클립이 알파를 0으로 내리는데 Walk엔 알파 커브가 없어서, 풀링으로 다시 소환된 적이 투명하게 남을 수 있음
//   ② 이름이 "Dead"인 오브젝트 비활성화: Dead 클립이 켜는 죽음 연출 오브젝트가 재소환 뒤에도 켜져 있지 않게
//   기존 첫 프레임 m_IsActive = 1 키와 같은 방식 (0초 키 하나, 계단식)
// 대상 = Resources/Enemy 아래 적 그림 프리팹(일반·엘리트·보스)의 Animator 컨트롤러에서 이름이 Walk인 상태의 클립
//   클립을 여러 프리팹이 같이 쓰면 경로를 합쳐서 넣음. 이미 같은 커브가 있으면 0초 키만 맞춤 (다른 키는 그대로)
public static class EnemyWalkAlphaFixer
{
    const string ROOT = "Assets/Resources/Enemy";
    const string ALPHA = "m_Color.a";
    const string IS_ACTIVE = "m_IsActive";
    const string DEAD_NAME = "Dead";

    class ClipTargets
    {
        public readonly HashSet<string> spritePaths = new HashSet<string>();
        public readonly HashSet<string> deadPaths = new HashSet<string>();
    }

    [MenuItem("Tools/Enemy/Fix Walk First Frame (Alpha 255, Dead Off)")]
    public static void Run()
    {
        var targets = new Dictionary<AnimationClip, ClipTargets>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ROOT }))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null)
                continue;
            foreach (Animator animator in prefab.GetComponentsInChildren<Animator>(true))
            {
                AnimationClip walk = FindWalkClip(animator.runtimeAnimatorController);
                if (walk == null)
                    continue;
                if (!targets.TryGetValue(walk, out var t))
                    targets[walk] = t = new ClipTargets();
                foreach (SpriteRenderer sr in animator.GetComponentsInChildren<SpriteRenderer>(true))
                    t.spritePaths.Add(AnimationUtility.CalculateTransformPath(sr.transform, animator.transform));
                foreach (Transform tr in animator.GetComponentsInChildren<Transform>(true))
                    if (tr != animator.transform && tr.name == DEAD_NAME)
                        t.deadPaths.Add(AnimationUtility.CalculateTransformPath(tr, animator.transform));
            }
        }

        int clipCount = 0, alphaCount = 0, deadCount = 0;
        foreach (var pair in targets)
        {
            AnimationClip clip = pair.Key;
            int alpha = 0, dead = 0;
            foreach (string path in pair.Value.spritePaths.OrderBy(p => p))
                if (SetFirstKey(clip, EditorCurveBinding.FloatCurve(path, typeof(SpriteRenderer), ALPHA), 1f))
                    alpha++;
            foreach (string path in pair.Value.deadPaths.OrderBy(p => p))
                if (SetFirstKey(clip, EditorCurveBinding.FloatCurve(path, typeof(GameObject), IS_ACTIVE), 0f))
                    dead++;
            if (alpha + dead > 0)
            {
                EditorUtility.SetDirty(clip);
                clipCount++;
                alphaCount += alpha;
                deadCount += dead;
                Debug.Log($"[EnemyWalkFix] {AssetDatabase.GetAssetPath(clip)} : 알파 키 {alpha}개, Dead 끄기 {dead}개");
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[EnemyWalkFix] Walk 클립 {targets.Count}개 검사 → {clipCount}개 수정 (알파 키 {alphaCount}개, Dead 끄기 {deadCount}개)");
    }

    // 0초 키를 value로 (없으면 커브 또는 키를 새로 만듦). 이미 그 값이면 false
    static bool SetFirstKey(AnimationClip clip, EditorCurveBinding binding, float value)
    {
        AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
        if (curve == null || curve.length == 0)
        {
            curve = new AnimationCurve(new Keyframe(0f, value));
            // 계단식(값 유지): 기존 m_IsActive 키와 같은 모양
            AnimationUtility.SetKeyLeftTangentMode(curve, 0, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(curve, 0, AnimationUtility.TangentMode.Constant);
        }
        else
        {
            int idx = System.Array.FindIndex(curve.keys, k => Mathf.Approximately(k.time, 0f));
            if (idx >= 0)
            {
                if (Mathf.Approximately(curve.keys[idx].value, value))
                    return false;
                Keyframe k = curve.keys[idx];
                k.value = value;
                curve.MoveKey(idx, k);
            }
            else
            {
                curve.AddKey(new Keyframe(0f, value));
            }
        }
        AnimationUtility.SetEditorCurve(clip, binding, curve);
        return true;
    }

    static AnimationClip FindWalkClip(RuntimeAnimatorController rac)
    {
        AnimatorController controller = rac as AnimatorController;
        if (controller == null && rac is AnimatorOverrideController oc)
            controller = oc.runtimeAnimatorController as AnimatorController;
        if (controller == null)
            return null;
        foreach (AnimatorControllerLayer layer in controller.layers)
            foreach (ChildAnimatorState s in layer.stateMachine.states)
                if (s.state.name == "Walk" && s.state.motion is AnimationClip clip)
                    return rac is AnimatorOverrideController ov ? (ov[clip] ?? clip) : clip;
        return null;
    }
}
