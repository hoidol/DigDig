using System.Collections.Generic;
using UnityEngine;

public class BulletSpawner : MonoSingleton<BulletSpawner>
{

    Dictionary<string, Stack<AllyBulletObject>> bulletPool = new();

    public AllyBulletObject GetBulletObject(string key)
    {
        if (bulletPool.TryGetValue(key, out var stack) && stack.Count > 0)
        {
            var pooled = stack.Pop();
            pooled.gameObject.SetActive(true);
            return pooled;
        }

        return Instantiate(BulletManager.Instance.bulletPrefabDic[key]);
    }

    // (2026-12-11) 직접 연결한 탄 프리팹(용사별 탄 등)으로 꺼냄. 풀은 프리팹의 key로 나눔 → 처음 쓸 때 BulletManager 목록에 등록
    public AllyBulletObject GetBulletObject(AllyBulletObject prefab)
    {
        var dic = BulletManager.Instance.bulletPrefabDic;
        if (!dic.TryGetValue(prefab.key, out var registered))
            dic[prefab.key] = prefab;
        else if (registered != prefab)
            Debug.LogWarning($"[BulletSpawner] 탄 key '{prefab.key}'가 다른 프리팹({registered.name})과 겹침 → {prefab.name}의 key를 바꿔 주세요");
        return GetBulletObject(prefab.key);
    }

    public void ReturnPlayerBulletObject(string key, AllyBulletObject obj)
    {
        if (!bulletPool.ContainsKey(key))
            bulletPool[key] = new Stack<AllyBulletObject>();

        obj.gameObject.SetActive(false);
        bulletPool[key].Push(obj);
    }


}