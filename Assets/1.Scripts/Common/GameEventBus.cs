using System;
using System.Collections.Generic;

public static class GameEventBus
{
    static readonly Dictionary<Type, List<Delegate>> handlers
        = new Dictionary<Type, List<Delegate>>();

    // 구독
    public static void Subscribe<T>(Action<T> handler)
    {
        Type type = typeof(T);
        if (!handlers.ContainsKey(type))
            handlers[type] = new List<Delegate>();

        handlers[type].Add(handler);
    }

    // 구독 해제
    public static void Unsubscribe<T>(Action<T> handler)
    {
        Type type = typeof(T);
        if (handlers.ContainsKey(type))
            handlers[type].Remove(handler);
    }

    // 발행
    public static void Publish<T>(T evt)
    {
        Type type = typeof(T);
        if (!handlers.ContainsKey(type)) return;

        // 핸들러 안에서 구독/해제해도 되도록 복사본으로 순회 (BossWave가 BossDeadEvent 처리 중 구독 해제)
        // (2026-12-11) 한 핸들러가 예외를 내도 나머지는 실행 + 발행한 쪽(선택·드래그 시작 등)이 끊기지 않게 (에러는 그대로 로그)
        foreach (Delegate handler in handlers[type].ToArray())
        {
            try { (handler as Action<T>)?.Invoke(evt); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }
    }

    // 씬 전환 시 전체 초기화
    public static void Clear()
    {
        handlers.Clear();
    }

}