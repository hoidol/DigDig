using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-15) 웨이브 끝 버벅임 수정: 적 그림 폴더의 프리팹 경로 목록 (Resources/Enemy/EnemyBodySkinIndex.asset)
// 게임 중엔 이 목록으로 그 wave 그림 1개만 골라 읽음 (예전 = 폴더 전체 Resources.LoadAll → 클리어 프레임에 수십 ms 멈춤)
// 직접 고치지 않음: 에디터가 그림 프리팹을 추가·삭제·이동할 때와 빌드 전에 자동으로 다시 만듦 (EnemyBodySkinIndexBuilder)
//   수동 = 메뉴 Tools/Enemy/Rebuild Enemy Body Skin Index
public class EnemyBodySkinIndex : ScriptableObject
{
    [Serializable]
    public class Folder
    {
        public string dir;                           // Resources 기준 폴더 (예: Enemy/Normal/Armored, Enemy/Boss)
        public List<string> paths = new List<string>(); // Resources.Load 경로 (확장자 없음, 시작 wave 순)
    }

    public List<Folder> folders = new List<Folder>();

    public Folder Find(string dir)
    {
        foreach (Folder f in folders)
            if (f != null && f.dir == dir)
                return f;
        return null;
    }
}
