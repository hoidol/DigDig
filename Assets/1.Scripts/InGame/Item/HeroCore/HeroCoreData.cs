using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-19 사용자) 각인 = 보급품(wave 10·20·30·40 끝)에서 고르는 용사 스킬 강화. 기존 아이템(ItemData.csv)을 대체
//   데이터 = Json/HeroCoreData.csv → DataTableImporter → Resources/HeroCoreData.asset (HeroCoreDataTable)
//   열: Key · Slot(A / B / Epic / Legend) · Wave("10/20") · Class(효과 클래스, HeroCoreManager.FACTORY) · Stat · Name · Desc · Values("/")
//       · SkillTags(한글 스킬 태그 = HeroData.csv SkillNTags, "|" 구분) · AnyTags(MinionTag 이름, 용사 Tags·장착 미니언) · Memo · Icon
//   카드 구성 (HeroCoreManager.RollOffers):
//     wave 10·20 = A(스킬 1·2 강화) + B(용사 강화·상성) 짝 카드 / wave 30 = Epic 중 1장 / wave 40 = Legend 중 1장 (모두 3장 중 1장)
//   진열 조건: 스킬 1·2 중 하나라도 그 태그가 있으면 (A = SkillTags 모두, Epic·Legend = SkillTags 하나라도 또는 AnyTags 하나라도, 둘 다 비면 조건 없음)
//     A는 효과가 실제로 걸리는 자리가 있어야 나옴 (HeroData.csv SkillNValueKinds, 피해·범위는 코드가 직접 연결)
//   등급 = 받은 wave: 10 일반 · 20 희귀 · 30 영웅 · 40 전설. 4개는 서로 따로 적용 (한 각인을 등급업하지 않음)
//   이름·설명 = 번역 HeroCore_{Key}_Name / _Desc (없으면 시트 Name·Desc). 짝 카드 이름 = "B · A", 설명 = B 줄 + A 줄
//   저장 key: "E{wave}:{A}+{B}" (짝) · "E{wave}:{Key}" (Epic·Legend) → HeroCoreManager.Get
// (2026-12-20 사용자) 속성 각인: Element(1단계 wave 10, 속성 3개 중 1) · Branch(2단계 wave 20, 2개 중 1) · Infuse(3단계 wave 30, 자동) · Awaken(4단계 wave 40, 자동)
//   열 추가: Element(Fire/Wind/Earth/Ice/Lightning/Metal) · Branch(2단계 갈래 이름, 4단계는 "|"로 여러 개) · Form(Ranged = 원거리 용사만, Close = 근거리·회전 용사만)
public enum HeroCoreSlot { A, B, Epic, Legend, Element, Branch, Infuse, Awaken } // 맨 뒤에만 추가

[Serializable]
public class HeroCoreData : ItemData
{
    public HeroCoreSlot slot;
    public int[] waves = new int[0];
    public string[] skillTags = new string[0];
    public string statText; // A = 손댈 수치 이름(Damage·Duration…), B = StatType 이름
    public string element = "";              // (2026-12-20) 속성 각인: Fire · Wind · Earth · Ice · Lightning · Metal
    public string[] branches = new string[0]; // (2026-12-20) 2단계 = 갈래 이름 1개, 4단계 = 어느 갈래에서 열리는지
    public string form = "";                 // (2026-12-20) Ranged · Close · "" (모두)

    public bool IsElementStage => slot >= HeroCoreSlot.Element;
    public string Branch => branches.Length > 0 ? branches[0] : "";
    public bool HasBranch(string b) => !string.IsNullOrEmpty(b) && Array.IndexOf(branches, b) >= 0;

    public bool HasWave(int wave) => Array.IndexOf(waves, wave) >= 0;
}
