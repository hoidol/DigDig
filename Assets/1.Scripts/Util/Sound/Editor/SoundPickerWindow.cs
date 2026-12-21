using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-10 사용자) 사운드 테스터: 씬 없이 에디터 창에서 후보 소리를 들어 보고 골라 게임 소리에 연결
// - 창 = Tools/Sound/Sound Picker. 위에서 용도(SFXType)를 고르면 후보 목록 → ▶ 듣기 / 선택
// - 선택 = 팩 원본(git 제외)을 Assets/7.Sounds/SFX/{SFXType}.{확장자}로 복사 + SoundManager 프리팹(Resources/Init/SoundManager) sfxDatas 칸에 클립·볼륨·피치 연결
// - 새 용도 = 아래 SLOTS에 SFXType + 후보 경로 추가 (팩이 없는 PC에선 그 후보만 회색)
public class SoundPickerWindow : EditorWindow
{
    const string SOUND_MANAGER_PREFAB = "Assets/Resources/Init/SoundManager.prefab";
    const string SFX_DIR = "Assets/7.Sounds/SFX";
    const string U = "Assets/Universal Sound FX/";
    const string RPG = "Assets/SoundPackage/RPG_Essentials_Free/";

    class Slot
    {
        public string title;
        public SFXType type;
        public string minionKey; // (2026-12-11) 미니언 칸 (묶음 = 미니언 데이터 attackSfx·evolvedAttackSfx·skillSfx·evolutionSkillSfx)
        public (string label, string path)[] candidates;
        public Group[] groups; // (2026-12-11) 후보를 묶음으로 나눠 묶음마다 다른 소리에 연결 (비면 전부 type)
        public string[] shareMinionKeys; // (2026-12-12) 선택하면 이 미니언들의 기본 공격(attackSfx)도 같은 소리로 (공용 소리를 쓰던 미니언만)
    }

    // 후보 from~to(0부터, 포함)를 type(또는 미니언 데이터 칸)에 연결
    class Group
    {
        public string title;
        public SFXType type;
        public string minionKey; // 있으면 미니언 데이터 칸 (kind)
        public MinionSfxKind kind;
        public int from, to;
    }

    public enum MinionSfxKind { Attack, EvolvedAttack, Skill, EvolutionSkill }

    // (2026-12-11) 저장 대상 = SoundManager 프리팹 칸(SFXType) 또는 미니언 데이터 칸(MinionData.{field})
    public class Target
    {
        public SFXType type;
        public string minionKey;
        public MinionSfxKind kind;
        public bool IsMinion => !string.IsNullOrEmpty(minionKey);
        public string Id => IsMinion ? $"{minionKey}.{kind}" : type.ToString();
        public string Label => IsMinion ? $"{minionKey}.{Field}" : type.ToString();
        public string FileBase => IsMinion ? $"{SFX_DIR}/Minion/{minionKey}_{kind}" : $"{SFX_DIR}/{type}";
        public string Field => kind == MinionSfxKind.Attack ? "attackSfx" : kind == MinionSfxKind.EvolvedAttack ? "evolvedAttackSfx"
            : kind == MinionSfxKind.Skill ? "skillSfx" : "evolutionSkillSfx";
        public static Target Of(SFXType t) => new Target { type = t };
        public static Target Minion(string key, MinionSfxKind kind) => new Target { minionKey = key, kind = kind };
    }

    static Target TargetOf(Slot slot, int i)
    {
        if (slot.groups != null)
            foreach (var g in slot.groups)
                if (i >= g.from && i <= g.to)
                    return GroupTarget(g);
        return Target.Of(slot.type);
    }

    static Target GroupTarget(Group g) => string.IsNullOrEmpty(g.minionKey) ? Target.Of(g.type) : Target.Minion(g.minionKey, g.kind);

    static Group GroupStartingAt(Slot slot, int i)
    {
        if (slot.groups != null)
            foreach (var g in slot.groups)
                if (g.from == i)
                    return g;
        return null;
    }

    static readonly Slot[] HERO_SLOTS =
    {
        new Slot
        {
            title = "용사 스킬 발동 (반짝임과 함께)",
            type = SFXType.HeroSkillCast,
            candidates = new[]
            {
                ("밝은 패드 짧게 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Distinct_Thrust_Bright_Pad_Subtle_mono.wav"),
                ("빠른 마법 터짐 (0.9초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Short_Fast_Burst_Quick_Fade_mono.wav"),
                ("밝고 짧은 반짝 (0.7초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Bright_Sci-Fi_Subtle_mono.wav"),
                ("보호막 울림 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Shield_mono.wav"),
                ("마법 변형 01 (1.1초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Variation_01_mono.wav"),
                ("밝은 꼬리 울림 (2.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flanger_Bright_Tail_mono.wav"),
                ("올라가는 종소리 (3.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Attacking_Climbing_Bells_mono.wav"),
                ("휘감는 밝은 소리 (2.9초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Swooping_Bright_mono.wav"),
                ("만화 마법 반짝 (4.0초)", U + "CARTOON/CARTOON_Magic_01_mono.wav"),
                ("레트로 주문 (2.1초)", U + "RETRO_LOFI/RETRO_Spell_01_mono.wav"),
                ("RPG 공격 버프", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
                ("RPG 방어 버프", RPG + "8_Buffs_Heals_SFX/17_Def_buff_01.wav"),
                ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
                ("RPG 마법 충전", RPG + "8_Atk_Magic_SFX/45_Charge_05.wav"),
            },
        },
        // (2026-12-11 사용자) 기사 스킬 소리: 1~5 = 1단계 심판의 대검(칼이 땅에 꽂힐 때), 6~10 = 2단계 칼날 회오리(도는 동안 루프), 11~14 = 3단계 용사가 될거야!(모든 용사 공통)
        new Slot
        {
            title = "기사 스킬 (1~5 스킬1 착탄 · 6~10 스킬2 루프 · 11~14 스킬3 공통)",
            type = SFXType.KnightSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 심판의 대검 (칼이 땅에 꽂힐 때)", type = SFXType.KnightSkill1, from = 0, to = 4 },
                new Group { title = "스킬 2 · 칼날 회오리 (도는 동안 루프)", type = SFXType.KnightSkill2, from = 5, to = 9 },
                new Group { title = "스킬 3 · 용사가 될거야! (모든 용사 공통)", type = SFXType.HeroSkill3, from = 10, to = 13 },
            },
            candidates = new[]
            {
                ("묵직한 대검 내려침 - 깊은 쇳소리 (1.0초)", U + "WEAPONS/Melee/Swords/SWORD_Swing_Hit_Solid_Metal_Deep_mono.wav"),
                ("휘둘러 돌바닥에 쿵 (0.6초)", U + "WEAPONS/Melee/Blunt/BLUNT_Swing_Hit_Stone_02_mono.wav"),
                ("울리는 쾅 - 공용 가능 (3.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Reverbed_Bang_mono.wav"),
                ("짧은 힘 모으기 - 공용 가능 (0.7초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Power_mono.wav"),
                ("오버드라이브 터짐 - 공용 가능 (0.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Overdrive_mono.wav"),
                ("날카로운 칼바람 (0.4초)", U + "WHOOSHES/Air/WHOOSH_Air_Blade_RR3_mono.wav"),
                ("넓고 빠른 휙 (0.2초)", U + "WHOOSHES/Classic/WHOOSH_Wide_Fast_mono.wav"),
                ("칼날 미끄러지는 쇳소리 (1.4초)", U + "WEAPONS/Melee/Swords/SWORD_Blade_Slide_02_mono.wav"),
                ("금속 겹겹이 휘감기 (2.3초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Layers_Whoosh_mono.wav"),
                ("RPG 베기 (1.3초)", RPG + "10_Battle_SFX/22_Slash_04.wav"),
                ("RPG 공격 버프 (3.3초)", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
                ("오케스트라 전투 짧은 연주 (5.2초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Orchestral_Battle_Neutral_stereo.wav"),
                ("부딪히는 밝은 빛 (2.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Clashing_Brightness_mono.wav"),
                ("밝은 승리 멜로디 (4.9초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Platform_Positive_01_stereo.wav"),
            },
        },
        // (2026-12-11 사용자) 레인저 스킬 소리: 1~7 = 1단계 화살비(루프 켜면 화살비 동안 계속, 끄면 화살비 동안 랜덤하게 초당 5~6번·볼륨 0.6~0.7, 2026-12-12), 8~13 = 2단계 매의 눈(켤 때)
        new Slot
        {
            title = "레인저 스킬 (1~7 스킬1 화살비 · 8~13 스킬2 매의 눈)",
            type = SFXType.RangerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 화살비 (루프 = 내내 / 아니면 초당 5~6번 랜덤, 볼륨 0.6~0.7 코드 고정)", type = SFXType.RangerSkill1, from = 0, to = 6 },
                new Group { title = "스킬 2 · 매의 눈 (켤 때)", type = SFXType.RangerSkill2, from = 7, to = 12 },
            },
            candidates = new[]
            {
                ("화살 날아가는 소리 - 루프용 (3.1초)", U + "WEAPONS/Bow_Arrow/ARROW_Flying_01_loop_mono.wav"),
                ("쇠 빗방울 쏟아짐 짧게 (1.3초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Rain_Down_Subtle_mono.wav"),
                ("쇠 빗방울 쏟아짐 길게 (5.1초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Rain_Down_mono.wav"),
                ("화살 꽂힘 - 몸 (0.5초)", U + "WEAPONS/Bow_Arrow/ARROW_Hit_Body_mono.wav"),
                ("화살 꽂혀 떨림 (짧게)", U + "WEAPONS/Bow_Arrow/ARROW_Wobble_01_mono.wav"),
                ("활 시위 놓기 (0.2초)", U + "WEAPONS/Bow_Arrow/BOW_Release_Arrow_mono.wav"),
                ("빠른 휘파람 휙 (1.9초)", U + "WHOOSHES/Mixed/WHOOSH_Whistle_Fast_01_mono.wav"),
                ("매 울음 짧게 A (1.0초)", U + "ANIMALS/ANIMAL_Eagle_03_mono.wav"),
                ("매 울음 짧게 B (0.9초)", U + "ANIMALS/ANIMAL_Eagle_05_mono.wav"),
                ("매 울음 길게 (2.9초)", U + "ANIMALS/ANIMAL_Eagle_01_mono.wav"),
                ("새 날갯짓 (0.6초)", U + "WING_FLAPS/WING_FLAP_Bird_Flock_01_mono.wav"),
                ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
                ("RPG 마법 충전", RPG + "8_Atk_Magic_SFX/45_Charge_05.wav"),
            },
        },
        // (2026-12-11 사용자) 네크로맨서 스킬 소리: 1~7 = 1단계 망령 소환(루프 켜면 도는 동안 계속, 끄면 소환할 때), 8~14 = 2단계 저주(걸 때)
        new Slot
        {
            title = "네크로맨서 스킬 (1~7 스킬1 망령 · 8~14 스킬2 저주 · 15~20 망령 할퀴기)",
            type = SFXType.NecromancerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 망령 소환 (루프 = 도는 동안 / 아니면 소환할 때)", type = SFXType.NecromancerSkill1, from = 0, to = 6 },
                new Group { title = "스킬 2 · 저주 (걸 때)", type = SFXType.NecromancerSkill2, from = 7, to = 13 },
                new Group { title = "망령 할퀴기 (적에 닿을 때마다)", type = SFXType.NecromancerGhostClaw, from = 14, to = 19 },
            },
            candidates = new[]
            {
                ("유령 쇳소리 휘잉 짧게 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Ghost_Metallic_Whoosh_Subtle_mono.wav"),
                ("유령 쇳소리 휘잉 길게 (4.2초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Ghost_Metallic_Whoosh_mono.wav"),
                ("으스스한 떨림 울림 (3.3초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Rumble_Spooky_Vibrato_Fade_In_Out_mono.wav"),
                ("거꾸로 올라오는 소름 (1.2초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Scary_Raising_Reverse_Rain_Subtle_mono.wav"),
                ("망자 신음 (1.8초)", U + "MONSTERS_CREATURES/ZOMBIE_Moan_04_mono.wav"),
                ("어두운 낮은 웅웅 - 루프용 (3.4초)", U + "ENGINES_MOTORS_GENERATORS/GENERATOR_Dark_Deep_01_loop_mono.wav"),
                ("어둡게 울리는 음 - 루프용 (3.0초)", U + "VEHICLES/Space/SPACECRAFT_Tone_17_Dark_Resonant_loop_mono.wav"),
                ("어둠 파동 메아리 짧게 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Dark_Pulse_Echo_Subtle_mono.wav"),
                ("어둠 파동 메아리 길게 (2.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Dark_Pulse_Echo_mono.wav"),
                ("천천히 다가와 둔탁한 쾅 (2.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Slow_In_Muffled_Boom_mono.wav"),
                ("빠르고 낮은 공격 메아리 (2.2초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Quick_Deep_Fast_Attack_Echo_Fade_mono.wav"),
                ("어두운 쿵 (1.0초)", U + "THUDS_THUMPS/THUD_Dark_01_mono.wav"),
                ("낮은 거품 지지직 (1.6초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Deep_Tone_Bubbling_Zaps_Subtle_mono.wav"),
                ("RPG 약화 (디버프)", RPG + "8_Buffs_Heals_SFX/21_Debuff_01.wav"),
                // (2026-12-19 사용자) 망령 할퀴기
                ("만화 할퀴기 3 (지금)", U + "CARTOON/CARTOON_Scratch_03_mono.wav"),
                ("만화 할퀴기 1", U + "CARTOON/CARTOON_Scratch_01_mono.wav"),
                ("만화 할퀴기 2", U + "CARTOON/CARTOON_Scratch_02_mono.wav"),
                ("살 찢기 짧게 (높게)", U + "GORE_SPLATS/GORE_High_Short_Tear_01_mono.wav"),
                ("찢기 1", U + "RIPS_TEARS/RIP_Tear_01_mono.wav"),
                ("RPG 할퀴기", RPG + "10_Battle_SFX/03_Claw_03.wav"),
            },
        },
        // (2026-12-11 사용자) 화염 마법사 스킬 소리: 스킬1 불길(쓸 때), 스킬2 화염 폭발(터질 때)
        new Slot
        {
            title = "화염 마법사 스킬 (1~3 스킬1 · 4~10 스킬2)",
            type = SFXType.FireMageTrail,
            groups = new[]
            {
                new Group { title = "스킬 1 · 불길 (쓸 때)", type = SFXType.FireMageTrail, from = 0, to = 2 },
                new Group { title = "스킬 2 · 화염 폭발 (터질 때)", type = SFXType.FireMageExplode, from = 3, to = 9 },
            },
            candidates = new[]
            {
                ("휘감는 밝은 소리 (2.9초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Swooping_Bright_mono.wav"),
                ("불꽃 확 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_01_mono.wav"),
                ("불꽃 기계음 (짧게)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_Mechanical_01_mono.wav"),
                ("RPG 불 폭발 (2.0초)", RPG + "8_Atk_Magic_SFX/04_Fire_explosion_04_medium.wav"),
                ("모았다 터지는 폭발 (4.1초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Gather_Blast_mono.wav"),
                ("불꽃 확 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_01_mono.wav"),
                ("불꽃 짧게 (0.5초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_03_mono.wav"),
                ("레트로 폭발 (1.0초)", U + "RETRO_LOFI/RETRO_Explosion_04_mono.wav"),
                ("둔탁한 폭발 (1.1초)", U + "RETRO_LOFI/LOFI_Explosion_06_mono.wav"),
                ("천천히 다가와 둔탁한 쾅 (2.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Slow_In_Muffled_Boom_mono.wav"),
            },
        },
        // (2026-12-11 사용자) 검성 스킬 소리: 루프 켜면 그 스킬 동안 계속
        new Slot
        {
            title = "검성 스킬 (1~6 스킬1 닿을 때 · 7~12 스킬2 · 13~14 스킬1 출발)",
            type = SFXType.SwordmasterSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 검기 질주 (적에 닿을 때마다)", type = SFXType.SwordmasterSkill1, from = 0, to = 5 },
                new Group { title = "스킬 2 · 검성의 자세 (루프 = 자세 동안 / 아니면 켤 때)", type = SFXType.SwordmasterSkill2, from = 6, to = 11 },
                new Group { title = "스킬 1 출발 · 검기 질주 (발동 소리와 같이)", type = SFXType.SwordmasterDash, from = 12, to = 13 },
            },
            candidates = new[]
            {
                ("아주 빠른 휙 (0.1초)", U + "WHOOSHES/Air/WHOOSH_Air_Super_Fast_RR1_mono.wav"),
                ("빠른 바람 휙 (0.2초)", U + "WHOOSHES/Air/WHOOSH_Air_Fast_Wind_RR1_mono.wav"),
                ("칼날 미끄러짐 A (0.9초)", U + "WEAPONS/Melee/Swords/SWORD_Blade_Slide_01_mono.wav"),
                ("칼날 베는 소리 - 루프용 (3.1초)", U + "HAZARDS_TRAPS/HAZARD_Blade_Cut_01_loop_mono.wav"),
                ("RPG 순간이동 (4.0초)", RPG + "12_Player_Movement_SFX/88_Teleport_02.wav"),
                ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
                ("칼 뽑는 쇳소리 (1.8초)", U + "WEAPONS/Melee/Swords/SWORD_Blade_Slide_03_mono.wav"),
                ("칼 맞부딪힘 챙 (0.4초)", U + "WEAPONS/Melee/Swords/SWORD_Hit_Sword_Cling_01_RR1_mono.wav"),
                ("밝은 칼 휘둘러 챙 (0.6초)", U + "WEAPONS/Melee/Swords/SWORD_Swing_Hit_Metal_Sword_Bright_mono.wav"),
                ("RPG 장착 (1.3초)", RPG + "10_UI_Menu_SFX/070_Equip_10.wav"),
                ("짧은 힘 모으기 (0.7초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Power_mono.wav"),
                ("RPG 공격 버프 (3.3초)", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
                ("RPG 순간이동 (4.0초)", RPG + "12_Player_Movement_SFX/88_Teleport_02.wav"),
                ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
            },
        },
        // (2026-12-11 사용자) 건슬링어 스킬 소리
        // (2026-12-21 사용자) 두 칸 다 새 후보: 스킬1 = 속사 중 사격마다(기본 공격 소리 대신, 자주 나니 짧은 소리) · 스킬2 = 난사 타격마다(묵직한 소리)
        new Slot
        {
            title = "건슬링어 스킬 (1~8 속사 중 사격 · 9~16 난사 타격)",
            type = SFXType.GunslingerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 짜릿한 속사 (속사 중 사격마다, 기본 공격 소리 대신)", type = SFXType.GunslingerSkill1, from = 0, to = 7 },
                new Group { title = "스킬 2 · 난사 (타격 0.3초마다)", type = SFXType.GunslingerSkill2, from = 8, to = 15 },
            },
            candidates = new[]
            {
                ("블래스터 밝고 짧게 (0.1초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Bright_Short_mono.wav"),
                ("블래스터 빠르게 (0.1초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Medium_Quick_mono.wav"),
                ("기관단총 한 발 (0.9초)", U + "WEAPONS/Firearms/Fire_First_Person_Shooter_FPS/FIREARM_Sub_Machine_Gun_Model_01_Fire_Single_RR1_mono.wav"),
                ("권총 P30 탕 (1.7초)", U + "WEAPONS/Firearms/Fire_First_Person_Shooter_FPS/FIREARM_Handgun_H_P30L_9mm_Fire_RR1_mono.wav"),
                ("권총 FS92 탕 (2.9초, 울림)", U + "WEAPONS/Firearms/Fire_First_Person_Shooter_FPS/FIREARM_Handgun_B_FS92_9mm_Fire_RR1_mono.wav"),
                ("소총 한 발 (2.8초, 울림)", U + "WEAPONS/Firearms/Fire_First_Person_Shooter_FPS/FIREARM_Assault_Rifle_Model_02_Fire_Single_RR1_mono.wav"),
                ("총알 튕김 핑 (1.2초)", U + "WEAPONS/Firearms/Ricochets/RICOCHET_Bullet_05_mono.wav"),
                ("쇼크 라이플 날카롭게 (2.2초)", U + "WEAPONS/SciFi/Shock_Rifle/SHOCK_RIFLE_Sharp_Dropping_Tail_01_mono.wav"),
                ("샷건 쾅 A (1.3초)", U + "WEAPONS/Firearms/Fire_First_Person_Shooter_FPS/FIREARM_Shotgun_Model_01_Fire_Single_RR1_mono.wav"),
                ("샷건 쾅 B (3.0초, 울림)", U + "WEAPONS/Firearms/Fire_First_Person_Shooter_FPS/FIREARM_Shotgun_Model_03_Fire_Single_RR1_mono.wav"),
                ("세 발 빠른 연사 (0.3초)", U + "WEAPONS/Firearms/Fire_Real_Time_Strategy_RTS/FIREARM_RTS_Machine_Gun_Model_06_Fire_Burst_1000RPM_3x_mono.wav"),
                ("여섯 발 연사 (0.5초)", U + "WEAPONS/Firearms/Fire_Real_Time_Strategy_RTS/FIREARM_RTS_Machine_Gun_Model_03_Fire_Burst_880RPM_6x_mono.wav"),
                ("개틀링 드르륵 (1.1초)", U + "WEAPONS/SciFi/Gatling_Gun/WEAPON_Gatling_Gun_01_mono.wav"),
                ("저격총 한 방 (2.3초)", U + "WEAPONS/Firearms/Fire_First_Person_Shooter_FPS/FIREARM_Sniper_Rifle_Model_01_Fire_Single_RR1_mono.wav"),
                ("블래스터 세 번 반동 (0.6초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Double_Medium_Triple_Kickback_mono.wav"),
                ("쇼크 라이플 천둥 (2.5초)", U + "WEAPONS/SciFi/Shock_Rifle/SHOCK_RIFLE_Clap_Thunder_Tail_01_mono.wav"),
            },
        },
        // (2026-12-11 사용자) 드래곤 슬레이어 스킬 소리
        // (2026-12-12 사용자) 비검 발동 후보 새로 + 비검 칼이 부딪힐 때(날카로운 칼 스침) 칸 DragonSlayerSwordHit 추가 (비면 OrbitHit)
        new Slot
        {
            title = "드래곤 슬레이어 스킬 (1~7 비검 발동 · 8~16 비검 부딪힘 · 17~21 드래곤 슬래시)",
            type = SFXType.DragonSlayerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 비검 발동 (루프 = 도는 동안 / 아니면 쓸 때)", type = SFXType.DragonSlayerSkill1, from = 0, to = 6 },
                new Group { title = "스킬 1 · 비검 부딪힘 (칼이 적에 닿을 때마다, 비면 회전체 소리)", type = SFXType.DragonSlayerSwordHit, from = 7, to = 15 },
                new Group { title = "스킬 2 · 드래곤 슬래시 (휘두를 때)", type = SFXType.DragonSlayerSkill2, from = 16, to = 20 },
            },
            candidates = new[]
            {
                ("칼 뽑는 쇳소리 (1.8초)", U + "WEAPONS/Melee/Swords/SWORD_Blade_Slide_03_mono.wav"),
                ("칼날 미끄러짐 짧게 (0.9초)", U + "WEAPONS/Melee/Swords/SWORD_Blade_Slide_04_mono.wav"),
                ("쇳소리 솟아오름 (1.6초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Rain_Up_Subtle_mono.wav"),
                ("금속 겹겹이 휘감기 (2.3초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Layers_Whoosh_mono.wav"),
                ("밝은 칼 휘둘러 챙 (0.6초)", U + "WEAPONS/Melee/Swords/SWORD_Swing_Hit_Metal_Sword_Bright_mono.wav"),
                ("유령 쇳소리 휘잉 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Ghost_Metallic_Whoosh_Subtle_mono.wav"),
                ("불꽃 확 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_01_mono.wav"),
                ("날카로운 칼바람 A (0.4초)", U + "WHOOSHES/Air/WHOOSH_Air_Blade_RR1_mono.wav"),
                ("날카로운 칼바람 B (0.4초)", U + "WHOOSHES/Air/WHOOSH_Air_Blade_RR3_mono.wav"),
                ("칼끝 스치는 챙 (0.4초)", U + "WEAPONS/Melee/Swords/SWORD_Hit_Sword_RR1_mono.wav"),
                ("칼날 맞부딪힘 챙 (0.7초)", U + "WEAPONS/Melee/Swords/SWORD_Hit_Sword_Cling_01_RR3_mono.wav"),
                ("쇠를 긁고 지나감 (0.9초)", U + "WEAPONS/Melee/Swords/SWORD_Swing_Hit_Glide_Metal_Armor_mono.wav"),
                ("짧게 베임 (0.6초)", U + "GORE_SPLATS/GORE_Mid_Short_Cut_01_mono.wav"),
                ("아주 짧은 휘익 (0.1초)", U + "WHOOSHES/Classic/WHOOSH_Short_01_Whistle_mono.wav"),
                ("채찍처럼 휙 (0.5초)", U + "WHOOSHES/Mixed/WHOOSH_Whip_RR1_mono.wav"),
                ("지금 회전체 소리 (OrbitHit)", S + "OrbtHit.wav"),
                ("묵직한 대검 내려침 (1.0초)", U + "WEAPONS/Melee/Swords/SWORD_Swing_Hit_Solid_Metal_Deep_mono.wav"),
                ("휘둘러 칼 강타 (1.5초)", U + "WEAPONS/Melee/Swords/SWORD_Whoosh_Hit_Sword_Hard_RR1_mono.wav"),
                ("불꽃 휘두름 (0.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_02_mono.wav"),
                ("RPG 베기 (1.3초)", RPG + "10_Battle_SFX/22_Slash_04.wav"),
                ("RPG 불 폭발 (2.0초)", RPG + "8_Atk_Magic_SFX/04_Fire_explosion_04_medium.wav"),
            },
        },
        // (2026-12-12 사용자) 가디언 쉴드 방패 돌진 발동 소리 (비면 예전 "쿵" GuardianSlam)
        // (2026-12-12 사용자) 가디언 쉴드 방패 부딪힘 = 돌진이 적에 부딪힐 때 · 방패 벽에 적이 막힐 때마다 (0.1초에 한 번)
        Single("가디언 쉴드 · 방패 부딪힘 (돌진이 적에 부딪힐 때 · 벽에 막힐 때마다)", SFXType.ShieldBump,
            ("지금 소리: 갑옷 맞음 03 (ShieldBump)", S + "ShieldBump.wav"),
            ("갑옷 맞음 01 (0.7초)", U + "IMPACTS/Medieval_Armor/IMPACT_Medieval_Armor_Hit_01_mono.wav"),
            ("갑옷 맞음 05 (0.5초)", U + "IMPACTS/Medieval_Armor/IMPACT_Medieval_Armor_Hit_05_mono.wav"),
            ("갑옷 맞음 08 (1.0초)", U + "IMPACTS/Medieval_Armor/IMPACT_Medieval_Armor_Hit_08_mono.wav"),
            ("칼이 갑옷에 단단히 (1.0초)", U + "WEAPONS/Melee/Swords/SWORD_Hit_Armor_Hard_RR2_mono.wav"),
            ("중간 쿵 (0.4초)", U + "THUDS_THUMPS/THUD_Medium_01_mono.wav"),
            ("어두운 짧은 쿵 (0.4초)", U + "THUDS_THUMPS/THUD_Dark_03_Short_mono.wav"),
            ("밝은 짧은 쿵 (0.2초)", U + "THUDS_THUMPS/THUD_Bright_01_mono.wav"),
            ("주먹 퍽 (0.2초)", U + "ACTIONS/ACTION_Punch_01_RR1_mono.wav"),
            ("발차기·주먹 퍽 (0.2초)", U + "WHOOSHES/Martial_Arts/MARTIAL_ARTS_Kick_Punch_RR1_mono.wav"),
            ("나무 막대 탁 (0.3초)", U + "IMPACTS/Wood/IMPACT_Wood_Stick_On_Wood_Post_01_mono.wav"),
            ("레트로 쿵 (0.4초)", U + "RETRO_LOFI/RETRO_Thump_01_mono.wav")),
        Single("가디언 쉴드 스킬 2 · 방패 돌진 (발동할 때)", SFXType.GuardianCharge,
            ("지금 소리: 묵직한 쿵 (GuardianSlam)", S + "GuardianSlam.wav"),
            ("오크 짧은 기합 (0.3초)", U + "MONSTERS_CREATURES/MONSTER_Grunt_Short_01_mono.wav"),
            ("오크 기합 + 숨 (0.8초)", U + "MONSTERS_CREATURES/MONSTER_Grunt_Breath_01_mono.wav"),
            ("괴물 포효 (2.9초)", U + "MONSTERS_CREATURES/MONSTER_Roar_01_mono.wav"),
            ("남자 기합 외침 (0.2초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Male_B_Shout_05_mono.wav"),
            ("묵직한 휙 (0.4초)", U + "WHOOSHES/Classic/WHOOSH_Deep_mono.wav"),
            ("넓고 묵직한 휘익 (0.9초)", U + "WHOOSHES/Classic/WHOOSH_Wide_Deep_Slow_mono.wav"),
            ("갑옷 덜컹 (1.3초)", U + "MOVEMENT/Fabrics_Metal_Rattles/MOVEMENT_Fabrics_and_Metal_Rattles_01_mono.wav"),
            ("돌바닥 긁힘 (0.7초)", U + "SCRAPES_SCRATCHES/SCRAPE_Concrete_Slab_on_Concrete_Slab_Short_mono.wav"),
            ("방패 마법 (MAGIC Shield)", U + "MAGIC_SPELLS/MAGIC_SPELL_Shield_mono.wav")),
    };

    // ===== (2026-12-11 사용자) 미니언 소리: 미니언마다 칸 하나, 묶음 = 기본 공격 · 진화 공격 · 기본 스킬(있는 종만) · 진화 스킬(발동형만)
    //   저장 = 미니언 데이터 에셋 attackSfx / evolvedAttackSfx / skillSfx / evolutionSkillSfx (MinionData), 파일 = 7.Sounds/SFX/Minion/{Key}_{묶음}
    //   진화 공격이 비면 기본 공격, 기본 스킬이 비면 예전 소리(FlameSkill·PowerUp·BerserkerHit, 없으면 무음), 진화 스킬은 루프면 스킬 도는 동안 계속
    const string S = "Assets/7.Sounds/SFX/";
    const string CG = "Assets/SoundPackage/Cartoon Game Sound 2.0/";
    const string SW = "WEAPONS/Melee/Swords/";
    const string FA = "WEAPONS/Firearms/";

    static readonly (string, string)[] P_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("작은 블래스터 (가볍게)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Small_Fast_Subtle_mono.wav"),
        ("퐁 (만화)", U + "CARTOON/CARTOON_Plop_01_mono.wav"),
        ("입 팝", U + "CARTOON/POP_Mouth_mono.wav"),
        ("빠른 바람 휙 (작게)", U + "WHOOSHES/Air/WHOOSH_Air_Fast_Subtle_RR1_mono.wav"),
        ("주먹 퍽", U + "ACTIONS/ACTION_Punch_01_RR1_mono.wav"),
    };
    static readonly (string, string)[] P_MAGIC_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("마법 볼트", U + "MAGIC_SPELLS/MAGIC_SPELL_Bolt_01_mono.wav"),
        ("디지털 마법", U + "MAGIC_SPELLS/MAGIC_SPELL_Digital_01_mono.wav"),
        ("마법 생성", U + "MAGIC_SPELLS/MAGIC_SPELL_Spawn_mono.wav"),
        ("빠른 마법 터짐", U + "MAGIC_SPELLS/MAGIC_SPELL_Short_Fast_Burst_Quick_Fade_mono.wav"),
        ("작은 지직", U + "ZAPS/ZAP_Subtle_02_mono.wav"),
    };
    static readonly (string, string)[] P_FIRE_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("불꽃 짧게", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_03_mono.wav"),
        ("불꽃 확", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_01_mono.wav"),
        ("불꽃 휙", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_04_mono.wav"),
        ("작은 펑", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Foof_mono.wav"),
    };
    static readonly (string, string)[] P_FIRE_SKILL =
    {
        ("지금 소리 (FlameSkill)", S + "FlameSkill.wav"),
        ("불꽃 휘두름", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_02_mono.wav"),
        ("불꽃 휙", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_04_mono.wav"),
        ("RPG 불 폭발", RPG + "8_Atk_Magic_SFX/04_Fire_explosion_04_medium.wav"),
        ("모았다 터지는 폭발", U + "MAGIC_SPELLS/MAGIC_SPELL_Gather_Blast_mono.wav"),
    };
    static readonly (string, string)[] P_FIRE_EVO =
    {
        ("타는 공기 - 루프용", U + "THRUSTERS_FLAMES/THRUSTER_Burning_Air_loop_mono.wav"),
        ("깊고 뜨거운 불 - 루프용", U + "THRUSTERS_FLAMES/THRUSTER_Deep_Hot_Constant_loop_mono.wav"),
        ("모닥불 활활 - 루프용", U + "ELEMENTS/Fire/FIRE_Campfire_Active_01_loop_mono.wav"),
        ("지옥불 (InfernoLoop) - 루프용", S + "InfernoLoop.wav"),
        ("불꽃 기계음", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_Mechanical_01_mono.wav"),
        ("RPG 불 폭발", RPG + "8_Atk_Magic_SFX/04_Fire_explosion_04_medium.wav"),
    };
    static readonly (string, string)[] P_ICE_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("얼음 쩍", U + "ELEMENTS/Ice/ICE_Cracking_05_mono.wav"),
        ("얼음 깨짐", U + "BREAKS_SNAPS/BREAK_Ice_Crack_01_mono.wav"),
        ("유리 조각 작게", U + "SHATTER/SHATTER_Glass_Small_01_mono.wav"),
        ("부드러운 쇳소리", U + "MAGIC_SPELLS/MAGIC_SPELL_Soft_Metal_mono.wav"),
    };
    static readonly (string, string)[] P_ICE_SKILL =
    {
        ("RPG 얼음 폭발", RPG + "8_Atk_Magic_SFX/13_Ice_explosion_01.wav"),
        ("얼음 쩍쩍", U + "ELEMENTS/Ice/ICE_Cracking_01_mono.wav"),
        ("유리 깨짐 중간", U + "SHATTER/SHATTER_Glass_Medium_02_mono.wav"),
        ("보호막 울림", U + "MAGIC_SPELLS/MAGIC_SPELL_Shield_mono.wav"),
        ("울리는 결정", U + "MAGIC_SPELLS/MAGIC_SPELL_Resonating_Isotope_mono.wav"),
    };
    static readonly (string, string)[] P_ICE_EVO =
    {
        ("굴러가는 소리 - 루프용", U + "SPORTS/Bowling/BOWLING_Rolling_01_loop_mono.wav"),
        ("큰 돌 굴러감 - 루프용", U + "WEAPONS/Siege/SIEGE_WEAPON_MEDIEVAL_Catapult_Boulder_Flying_04_loop_mono.wav"),
        ("얼음 깊게 갈라짐 - 루프용", U + "ELEMENTS/Ice/ICE_Cracking_Deep_loop_mono.wav"),
        ("자갈 움직임", U + "ELEMENTS/Earth/EARTH_Rocks_Pebbles_Move_01_mono.wav"),
        ("RPG 얼음 폭발", RPG + "8_Atk_Magic_SFX/13_Ice_explosion_01.wav"),
    };
    static readonly (string, string)[] P_ELEC_SHOT =
    {
        ("지금 소리 (LightningChain)", S + "LightningChain.wav"),
        ("전기 지직", U + "ZAPS/ZAP_Electric_01_mono.wav"),
        ("밝은 지직", U + "ZAPS/ZAP_Bright_01_mono.wav"),
        ("스파크", U + "ELECTRICITY/ELECTRICITY_Spark_01_mono.wav"),
        ("전기총 튜브", U + "WEAPONS/SciFi/Shock_Rifle/SHOCK_RIFLE_Zap_Tube_Tail_01_mono.wav"),
        ("빠른 쇠 번개", U + "MAGIC_SPELLS/MAGIC_SPELL_Fast_Bolt_Metallic_Dirty_Tail_mono.wav"),
    };
    static readonly (string, string)[] P_THUNDER_SKILL =
    {
        ("천둥 쾅", U + "THUNDER/THUNDER_Clap_Rumble_01_stereo.wav"),
        ("전기총 천둥", U + "WEAPONS/SciFi/Shock_Rifle/SHOCK_RIFLE_Clap_Thunder_Tail_01_mono.wav"),
        ("RPG 번개", RPG + "8_Atk_Magic_SFX/18_Thunder_02.wav"),
        ("낮은 지직", U + "ZAPS/ZAP_Deep_02_mono.wav"),
        ("스파크 여러 번", U + "ELECTRICITY/ELECTRICITY_Sparks_01_mono.wav"),
    };
    static readonly (string, string)[] P_THUNDER_EVO =
    {
        // (2026-12-12 사용자) 구름이 움직이는 소리 루프 (스킬 도는 동안, 발동 "삥~" 없음)
        ("깊은 폭풍 바람 - 루프 (지금)", U + "WIND/WIND_Storm_Blowing_Deep_01_loop_mono.wav"),
        ("폭풍 바람 - 루프", U + "WIND/WIND_Storm_Blowing_03_loop_mono.wav"),
        ("폭풍 바람 2 - 루프", U + "WIND/WIND_Storm_Blowing_02_loop_mono.wav"),
        ("휘파람 바람 - 루프", U + "WIND/WIND_Storm_Blowing_Howling_01_loop_mono.wav"),
        ("천 펄럭임 바람 - 루프", U + "FABRIC_CLOTHING/FABRIC_Flag_or_Fabric_in_Wind_loop_mono.wav"),
        ("잔잔한 전기 - 루프용", U + "ELECTRICITY/ELECTRICITY_Subtle_loop_mono.wav"),
        ("강한 스파크 - 루프용", U + "ELECTRICITY/ELECTRICITY_Sparks_Force_01_loop_mono.wav"),
        ("천둥 우르릉", U + "THUNDER/THUNDER_Rumble_01_mono.wav"),
        ("RPG 번개", RPG + "8_Atk_Magic_SFX/18_Thunder_02.wav"),
        ("밝은 천둥 전기총", U + "WEAPONS/SciFi/Shock_Rifle/SHOCK_RIFLE_Clap_Bright_Thunder_Tail_01_mono.wav"),
    };
    static readonly (string, string)[] P_ORBIT_SHOT =
    {
        ("지금 회전체 소리 (OrbitHit)", S + "OrbtHit.wav"),
        ("부드러운 쇳소리", U + "MAGIC_SPELLS/MAGIC_SPELL_Soft_Metal_mono.wav"),
        ("총알 쇠 맞음", U + "IMPACTS/Bullets/IMPACT_Bullet_Metal_01_mono.wav"),
        ("작은 지직", U + "ZAPS/ZAP_Subtle_06_mono.wav"),
        ("에너지 펄스", U + "FORCE_FIELDS/FORCE_FIELD_Scifi_Pulse_01_mono.wav"),
        ("만화 흔들림", U + "CARTOON/CARTOON_Wobble_01_mono.wav"),
    };
    // (2026-12-15 사용자) 이클립스 스킬 중 회전체 히트 소리 다시 고르기: 자주 나니 0.5초 안쪽, 보라·남색 "일식" = 어둡게 빨려드는/둥 울리는 느낌 + 닿은 곳 범위 피해
    static readonly (string, string)[] P_ORBIT_EVO =
    {
        ("지금 이클립스 소리 (오빗 공격 소리 피치 1.5)", S + "Minion/Orbit_EvolvedAttack.wav"),
        // (2026-12-17 사용자) 이클립스 스킬 발동 중 타격 소리 다시 바꾸기: 묵직하게 "퍽" 맞는 짧은 타격음 후보 (0.35초 안쪽)
        ("[새] 에너지 묵직한 타격 1 (0.23초)", U + "IMPACTS/Energy/IMPACT_Energy_Solid_01_mono.wav"),
        ("[새] 에너지 묵직한 타격 4 (0.32초)", U + "IMPACTS/Energy/IMPACT_Energy_Solid_04_mono.wav"),
        ("[새] 에너지 묵직한 타격 8 (0.34초)", U + "IMPACTS/Energy/IMPACT_Energy_Solid_08_mono.wav"),
        ("[새] 에너지 묵직한 타격 18 (0.28초)", U + "IMPACTS/Energy/IMPACT_Energy_Solid_18_mono.wav"),
        ("[새] 에너지 스파크 타격 (0.28초)", U + "IMPACTS/Energy/IMPACT_Energy_Spark_03_mono.wav"),
        ("[새] 탁 끊기는 타격 (0.15초)", U + "IMPACTS/Snappy/IMPACT_Snappy_01_mono.wav"),
        ("[새] 슈팅 게임 타격 (0.12초)", U + "IMPACTS/Shoot_Em_Up/Short/IMPACT_ShootEmUp_Short_07_RR 01_mono.wav"),
        ("[새] 어두운 둔탁한 쿵 (0.44초)", U + "THUDS_THUMPS/THUD_Dark_03_Short_mono.wav"),
        ("어두운 작은 폭발 (0.4초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Dark_mono.wav"),
        ("먹먹한 어두운 폭발 (0.5초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Muffled_Dark_mono.wav"),
        ("텅 빈 울림 폭발 (0.36초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Hollow_mono.wav"),
        ("둥 하고 사라짐 (0.34초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Thump_Fade_mono.wav"),
        ("공간 왜곡 짧게 (0.28초)", U + "SPACE_WARPS/SPACE_WARP_Type_03_Warp_D_Subtle_mono.wav"),
        ("공간 왜곡 (0.49초)", U + "SPACE_WARPS/SPACE_WARP_Type_02_Warp_B_mono.wav"),
        ("빨려드는 역재생 지직 (0.3초)", U + "ZAPS/ZAP_Reverse_02_mono.wav"),
        ("낮은 지직 짧게 (0.27초)", U + "ZAPS/ZAP_Deep_03_mono.wav"),
        ("에너지 펄스 짧게 (0.35초)", U + "SCIFI/SCIFI_Energy_Pulse_03_mono.wav"),
        ("어두운 펄스 메아리 (1초, 볼륨 낮게)", U + "MAGIC_SPELLS/MAGIC_SPELL_Dark_Pulse_Echo_Subtle_mono.wav"),
        ("밝은 작은 폭발 (예전 후보)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Bright_mono.wav"),
        ("지금 회전체 소리 (OrbitHit)", S + "OrbtHit.wav"),
    };
    static readonly (string, string)[] P_BEAM_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("에너지 빔", U + "MAGIC_SPELLS/MAGIC_SPELL_Energy_Beam_01_mono.wav"),
        ("날카로운 빔", U + "MAGIC_SPELLS/MAGIC_SPELL_Sharp_Beam_Reverb_Tweet_Fade_Trail_mono.wav"),
        ("높은 블래스터", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Wide_High_Pitch_mono.wav"),
        ("부드러운 쇳소리", U + "MAGIC_SPELLS/MAGIC_SPELL_Soft_Metal_mono.wav"),
    };
    static readonly (string, string)[] P_BOUNCE_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("보잉", U + "CARTOON/CARTOON_Boing_01_mono.wav"),
        ("스프링 통", U + "CARTOON/CARTOON_Spring_Bounce_01_mono.wav"),
        ("삑 장난감", U + "TOYS/TOY_Squeeky_Bright_mono.wav"),
        ("퐁 (만화)", U + "CARTOON/CARTOON_Plop_01_mono.wav"),
    };
    // (2026-12-12 사용자) 페블(플릭 진화) 진화 공격 = 플릭과 다른 소리 후보 (지금 연결된 소리 + 단단한 돌 느낌)
    static readonly (string, string)[] P_PEBBLE_ATTACK =
    {
        ("지금 페블 공격 소리", S + "Minion/Bounce_EvolvedAttack.wav"),
        ("벽돌 딱 (돌끼리)", U + "IMPACTS/Bricks/IMPACT_Brick_vs_Brick_RR1_mono.wav"),
        ("벽돌 바닥에 툭", U + "IMPACTS/Bricks/IMPACT_Brick_vs_Hard_Ground_RR2_mono.wav"),
        ("콘크리트 짧고 어둡게", U + "IMPACTS/Concrete/IMPACT_Concrete_Slab_on_Concrete_Slab_Short_Dark_mono.wav"),
        ("둔탁한 타격", U + "IMPACTS/Generic/IMPACT_Generic_03_mono.wav"),
        ("자갈 떨어짐", U + "ELEMENTS/Earth/EARTH_Rocks_Pebbles_Fall_01_mono.wav"),
        ("보잉 낮게", U + "CARTOON/CARTOON_Boing_02_mono.wav"),
        ("스프링 통 (다른 것)", U + "CARTOON/CARTOON_Spring_Bounce_02_mono.wav"),
    };
    static readonly (string, string)[] P_BOUNCE_EVO =
    {
        ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
        ("스프링 통통", U + "CARTOON/CARTOON_Spring_Bounce_03_mono.wav"),
        ("짧은 힘 모으기", U + "MAGIC_SPELLS/MAGIC_SPELL_Power_mono.wav"),
        ("퐁 폭발", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Poof_02_mono.wav"),
    };
    static readonly (string, string)[] P_PIERCE_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("활 시위 놓기", U + "WEAPONS/Bow_Arrow/BOW_Release_Arrow_mono.wav"),
        ("쇠뇌 발사", U + "WEAPONS/Siege/SIEGE_WEAPON_MEDIEVAL_Ballista_Shoot_02_mono.wav"),
        ("날카로운 칼바람", U + "WHOOSHES/Air/WHOOSH_Air_Blade_RR1_mono.wav"),
        ("화살 꽂힘", U + "WEAPONS/Bow_Arrow/ARROW_Hit_Body_mono.wav"),
    };
    static readonly (string, string)[] P_PIERCE_EVO =
    {
        // (2026-12-12 사용자) 바꾸기: 여러 방향 관통탄이 한꺼번에 나가는 느낌 새 후보 (지금 = 쇳소리 겹 휙)
        ("쇳소리 겹 휙 (지금)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Layers_Whoosh_mono.wav"),
        ("유령 쇳소리 휙", U + "MAGIC_SPELLS/MAGIC_SPELL_Ghost_Metallic_Whoosh_mono.wav"),
        ("블래스터 여러 겹", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Multiple_Layers_mono.wav"),
        ("바람 칼날 휙", U + "WHOOSHES/Air/WHOOSH_Air_Blade_RR2_mono.wav"),
        ("공기 휙 지나감", U + "MAGIC_SPELLS/MAGIC_SPELL_Flyby_Whoosh_Airy_Pad_Subtle_mono.wav"),
        ("쇠뇌 크게 발사", U + "WEAPONS/Siege/SIEGE_WEAPON_MEDIEVAL_Ballista_Shoot_08_mono.wav"),
        ("빠른 휙 메아리", U + "MAGIC_SPELLS/MAGIC_SPELL_Quick_Whoosh_Echo_Out_mono.wav"),
        ("칼날 미끄러짐", U + SW + "SWORD_Blade_Slide_01_mono.wav"),
        ("빠른 휘파람 휙", U + "WHOOSHES/Mixed/WHOOSH_Whistle_Fast_01_mono.wav"),
        ("칼로 베기", U + "GORE_SPLATS/GORE_Blade_Chop_mono.wav"),
    };
    static readonly (string, string)[] P_MINE_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("지뢰 설치 (만화)", CG + "s_ef_ce_mine_s.wav"),
        ("퐁 (만화)", U + "CARTOON/CARTOON_Plop_01_mono.wav"),
        ("쇠 뚜껑 닫힘", U + "ACTIONS/ACTION_Close_Metal_Hatch_01_mono.wav"),
        ("돌 바닥에 툭", U + "IMPACTS/Bricks/IMPACT_Brick_vs_Hard_Ground_RR1_mono.wav"),
    };
    static readonly (string, string)[] P_MINE_EVO =
    {
        ("굴러가는 소리 - 루프용", U + "SPORTS/Bowling/BOWLING_Rolling_02_loop_mono.wav"),
        ("큰 돌 굴러감 - 루프용", U + "WEAPONS/Siege/SIEGE_WEAPON_MEDIEVAL_Catapult_Boulder_Flying_03_loop_mono.wav"),
        ("지금 폭발 소리 (MineExplosion)", S + "MineExplosion.wav"),
        ("오락실 폭발", U + "EXPLOSIONS/Arcade/EXPLOSION_Arcade_01_mono.wav"),
        ("지뢰 터짐 (만화)", CG + "s_ef_ce_mine_e.wav"),
    };
    static readonly (string, string)[] P_CLAW_SHOT =
    {
        // (2026-12-12 사용자) 소리가 잘 안 들려서 크고 선명한 후보
        ("만화 할퀴기 2 (0.27초, 지금)", U + "CARTOON/CARTOON_Scratch_02_mono.wav"),
        ("만화 할퀴기 1", U + "CARTOON/CARTOON_Scratch_01_mono.wav"),
        ("레트로 펀치 1 (짧고 큼)", U + "RETRO_LOFI/RETRO_Punch_01_mono.wav"),
        ("레트로 근접 타격 9", U + "RETRO_LOFI/RETRO_Melee_Attack_Kick_Punch_09_mono.wav"),
        ("지금 소리 (BerserkerHit)", S + "BerserkerHit.wav"),
        ("RPG 할퀴기", RPG + "10_Battle_SFX/03_Claw_03.wav"),
        ("주먹 퍽", U + "ACTIONS/ACTION_Punch_01_RR1_mono.wav"),
        ("칼로 베기", U + "GORE_SPLATS/GORE_Blade_Chop_mono.wav"),
        ("RPG 살 타격", RPG + "10_Battle_SFX/15_Impact_flesh_02.wav"),
    };
    static readonly (string, string)[] P_CLAW_SKILL =
    {
        // (2026-12-12 사용자) 소리가 잘 안 들려서 크고 선명한 후보
        ("짐승 으르렁 6 (0.71초, 지금)", U + "MONSTERS_CREATURES/MONSTER_Growl_Short_06_mono.wav"),
        ("짐승 으르렁 14 (짧게)", U + "MONSTERS_CREATURES/MONSTER_Growl_Short_14_mono.wav"),
        ("짐승 으르렁 18", U + "MONSTERS_CREATURES/MONSTER_Growl_Short_18_mono.wav"),
        ("괴물 포효 2", U + "MONSTERS_CREATURES/MONSTER_Roar_02_mono.wav"),
        ("만화 할퀴기 3", U + "CARTOON/CARTOON_Scratch_03_mono.wav"),
        ("지금 소리 (BerserkerHit)", S + "BerserkerHit.wav"),
        ("RPG 할퀴기", RPG + "10_Battle_SFX/03_Claw_03.wav"),
        ("RPG 물기", RPG + "10_Battle_SFX/08_Bite_04.wav"),
        ("RPG 살 베임", RPG + "10_Battle_SFX/77_flesh_02.wav"),
        ("RPG 공격 버프", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
    };
    static readonly (string, string)[] P_CLAW_EVO =
    {
        // (2026-12-12 사용자) 피스트 마구 할퀴기 = 루프로 돌림 (루프 켜고 저장). 모두 짧은 소리를 번갈아 이어 붙여 만든 끊김 없는 연타 루프 (7.Sounds/SFX/Minion/Berserker_Frenzy_*)
        ("칼바람 연타 (휙휙, 0.13초마다, 지금)", S + "Minion/Berserker_Frenzy_AirBlade.wav"),
        ("짧은 휙 연타 (0.1초마다, 가볍게)", S + "Minion/Berserker_Frenzy_Swish.wav"),
        ("칼바람 + 찢기 번갈아", S + "Minion/Berserker_Frenzy_BladeRip.wav"),
        ("찢기 연타 (북북)", S + "Minion/Berserker_Frenzy_Rip.wav"),
        ("주먹 휙 연타 (무술)", S + "Minion/Berserker_Frenzy_Punch.wav"),
        // (2026-12-12 사용자) 소리가 잘 안 들려서 크고 선명한 후보
        ("만화 할퀴기 1 (0.44초, 지금)", U + "CARTOON/CARTOON_Scratch_01_mono.wav"),
        ("만화 할퀴기 3", U + "CARTOON/CARTOON_Scratch_03_mono.wav"),
        ("레트로 근접 타격 5", U + "RETRO_LOFI/RETRO_Melee_Attack_Kick_Punch_05_mono.wav"),
        ("짐승 으르렁 14", U + "MONSTERS_CREATURES/MONSTER_Growl_Short_14_mono.wav"),
        ("칼날 베는 소리 - 루프용", U + "HAZARDS_TRAPS/HAZARD_Blade_Cut_01_loop_mono.wav"),
        ("RPG 할퀴기", RPG + "10_Battle_SFX/03_Claw_03.wav"),
        ("지금 소리 (BerserkerHit)", S + "BerserkerHit.wav"),
        ("RPG 살 베임", RPG + "10_Battle_SFX/77_flesh_02.wav"),
    };
    static readonly (string, string)[] P_MORTAR_SHOT =
    {
        ("지금 소리 (RobFire)", S + "RobFire.wav"),
        ("투석기 발사", U + "WEAPONS/Siege/SIEGE_WEAPON_MEDIEVAL_Catapult_Shoot_01_mono.wav"),
        ("먼 포탄 폭발", U + "EXPLOSIONS/Artillery/EXPLOSION_Artillery_Shell_Distant_01_mono.wav"),
        ("둔탁한 블래스터", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Dirty_Kickback_mono.wav"),
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
    };
    static readonly (string, string)[] P_MORTAR_EVO =
    {
        ("포탄 폭발", U + "EXPLOSIONS/Artillery/EXPLOSION_Artillery_Shell_01_mono.wav"),
        ("포탄 폭발 메아리", U + "EXPLOSIONS/Artillery/EXPLOSION_Artillery_Shell_Distant_Echo_01_mono.wav"),
        ("큰 돌 떨어짐", U + "WEAPONS/Siege/SIEGE_WEAPON_MEDIEVAL_Catapult_Boulder_Impact_01_mono.wav"),
        ("레트로 큰 폭발", U + "RETRO_LOFI/RETRO_Explosion_Nuclear_01_mono.wav"),
        ("지금 폭발 소리 (MineExplosion)", S + "MineExplosion.wav"),
    };
    static readonly (string, string)[] P_VINE_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("퐁 (만화)", U + "CARTOON/CARTOON_Plop_01_mono.wav"),
        ("부드럽고 밝게", U + "MAGIC_SPELLS/MAGIC_SPELL_Soft_Slow_Bright_mono.wav"),
        ("RPG 독", RPG + "8_Atk_Magic_SFX/46_Poison_01.wav"),
        ("마법 생성", U + "MAGIC_SPELLS/MAGIC_SPELL_Spawn_mono.wav"),
    };
    static readonly (string, string)[] P_VINE_EVO =
    {
        // (2026-12-12 사용자) 덩굴이 감기는 나무 삐걱 (지금 = 밝은 나무 삐걱)
        ("밝은 나무 삐걱 (지금)", U + "CREAKS/CREAK_Wood_Tree_Creak_09_Bright_mono.wav"),
        ("나무 삐걱 잔잔", U + "CREAKS/CREAK_Wood_Tree_Creak_03_Subtle_mono.wav"),
        ("나무 삐걱 길게", U + "CREAKS/CREAK_Wood_Tree_Creak_02_Long_mono.wav"),
        ("나무 삐걱 빠르게", U + "CREAKS/CREAK_Wood_Tree_Creak_04_Quick_mono.wav"),
        ("밧줄 쓸림", U + "FOLEY/ROPE/ROPE_Slide_02_mono.wav"),
        ("나무 쩍쩍 갈라짐", U + "FORESTRY_WOODWORKING/TREE_Falling_Tree_Only_Cracking_01_mono.wav"),
        ("RPG 땅", RPG + "8_Atk_Magic_SFX/30_Earth_02.wav"),
        ("하프 음계", U + "MAGIC_SPELLS/MAGIC_SPELL_Morphing_Synth_Harp_Scales_mono.wav"),
        ("RPG 독", RPG + "8_Atk_Magic_SFX/46_Poison_01.wav"),
        ("자갈 떨어짐", U + "ELEMENTS/Earth/EARTH_Rocks_Pebbles_Fall_01_mono.wav"),
    };
    static readonly (string, string)[] P_RANDOM_SHOT =
    {
        ("지금 공용 공격 소리", S + "MinionAttack.wav"),
        ("카드 던지기", U + "CARDS/CARDS_Deal_01_RR1_mono.wav"),
        ("칩 딸깍", U + "CARDS/POKER_CHIP_01_RR1_mono.wav"),
        ("퐁 (만화)", U + "CARTOON/CARTOON_Plop_01_mono.wav"),
        ("작은 블래스터 (가볍게)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Small_Fast_Subtle_mono.wav"),
    };
    // (2026-12-12 사용자) 뭉치 기본 스킬(공속 증가) 소리 다시 찾기: 짧은 파워업·빠르게 차오름·도박(슬롯·동전) 느낌
    static readonly (string, string)[] P_SPEED_SKILL =
    {
        ("지금 소리: 오버드라이브 터짐 (0.8초)", S + "Minion/Random_Skill.wav"),
        ("레트로 파워업 짧게 (0.5초)", U + "RETRO_LOFI/RETRO_Powerup_05_mono.wav"),
        ("레트로 파워업 (0.7초)", U + "RETRO_LOFI/RETRO_Powerup_06_mono.wav"),
        ("레트로 파워업 통통 (0.8초)", U + "RETRO_LOFI/RETRO_Powerup_08_mono.wav"),
        ("레트로 파워업 올라감 (1.0초)", U + "RETRO_LOFI/RETRO_Powerup_03_mono.wav"),
        ("빠르게 차오름 - 공상과학 (0.5초)", U + "CHARGE_UPS_DOWNS/CHARGE_Sci-Fi_High_Pass_Sweep_12_Semi_Up_500ms_mono.wav"),
        ("모터 회전 올라감 (0.5초)", U + "CHARGE_UPS_DOWNS/CHARGE_Servo_24_Semi_Up_500ms_mono.wav"),
        ("만화 줌 (0.4초)", U + "CARTOON/CARTOON_Reverse_Base_Zoom_01_mono.wav"),
        ("만화 피리 올라감 (0.8초)", U + "CARTOON/CARTOON_Flute_Up_01_mono.wav"),
        ("슬롯머신 동전 넣기 (0.3초)", U + "MONEY_CASH_CURRENCY/SLOT_MACHINE_Insert_Coin_01_mono.wav"),
        ("슬롯머신 동전 툭 (0.3초)", U + "MONEY_CASH_CURRENCY/SLOT_MACHINE_Win_Dispense_Coin_01_RR1_mono.wav"),
        ("슬롯머신 동전 쏟아짐 (1.3초)", U + "MONEY_CASH_CURRENCY/SLOT_MACHINE_Win_Dispense_Coins_01_mono.wav"),
        ("금전등록기 차칭 (1.9초)", U + "MONEY_CASH_CURRENCY/CASH_REGISTER_Cha-ching_01_mono.wav"),
        ("쇠 빗방울 올라감 (1.6초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Rain_Up_Subtle_mono.wav"),
        ("짧은 힘 모으기 (0.7초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Power_mono.wav"),
    };
    static readonly (string, string)[] P_JACKPOT_EVO =
    {
        ("칩 쏟아짐", U + "CARDS/POKER_CHIP_Chips_02_mono.wav"),
        ("카드 계속 돌리기 - 루프용", U + "CARDS/CARDS_Deal_02_loop_mono.wav"),
        ("올라가는 종소리", U + "MAGIC_SPELLS/MAGIC_SPELL_Attacking_Climbing_Bells_mono.wav"),
        ("밝은 승리 멜로디", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Platform_Positive_01_stereo.wav"),
        ("RPG 사고팔기 (동전)", RPG + "10_UI_Menu_SFX/079_Buy_sell_01.wav"),
        // (2026-12-12 사용자) 잭팟 버프 중 부채꼴 발사마다 새 후보 (짧게: 발사마다 나므로)
        ("칩 여러 개 짤깍 (0.32초)", U + "CARDS/POKER_CHIP_Chips_05_mono.wav"),
        ("슬롯 동전 쏟아짐 짧게 (0.3초)", U + "MONEY_CASH_CURRENCY/SLOT_MACHINE_Win_Dispense_Coin_01_RR1_mono.wav"),
        ("동전 짤랑 (0.4초)", U + "FOLEY/COINS/COINS_Rattle_03_mono.wav"),
        ("카드 촤르륵 (0.43초)", U + "CARDS/CARDS_Deal_02_RR1_mono.wav"),
        ("슬롯 동전 넣기 (0.32초)", U + "MONEY_CASH_CURRENCY/SLOT_MACHINE_Insert_Coin_01_mono.wav"),
        ("레트로 동전 (0.45초)", U + "RETRO_LOFI/LOFI_Coin_01_mono.wav"),
        ("블래스터 두 목소리 (0.41초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Small_Dual_Voice_mono.wav"),
    };
    // (2026-12-12 사용자) 잭팟(뭉치 진화) 기본 공격 = 뭉치와 다른 소리 (지금 = 예전 공용 공격 소리 복사본)
    static readonly (string, string)[] P_JACKPOT_ATTACK =
    {
        ("칩 딸깍 아주 짧게 (0.11초)", U + "CARDS/POKER_CHIP_02_RR1_mono.wav"),
        ("칩 딸깍 (0.14초)", U + "CARDS/POKER_CHIP_01_RR3_mono.wav"),
        ("칩 톡 (0.16초)", U + "CARDS/POKER_CHIP_02_RR3_mono.wav"),
        ("카드 휙 (0.23초)", U + "CARDS/CARDS_Deal_01_RR4_mono.wav"),
        ("슬롯 동전 넣기 짧게 (0.29초)", U + "MONEY_CASH_CURRENCY/SLOT_MACHINE_Insert_Coin_07_mono.wav"),
        ("블래스터 짧게 (0.23초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Simple_Model_A_Short_mono.wav"),
        ("블래스터 아주 짧게 더 밝게 (0.08초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Small_Medium_Brighter_mono.wav"),
        ("고무 오리 짧게 (0.19초)", U + "TOYS/TOY_Rubber_Duck_02_mono.wav"),
    };

    // 미니언 칸 하나 = 묶음 기본 공격 · 진화 공격(같은 후보) · 기본 스킬 · 진화 스킬 (후보가 null이면 그 묶음 없음)
    static Slot MinionSlot(string key, string name, string evoName, (string, string)[] attack,
        string skillDesc, (string, string)[] skill, string evoSkillDesc, (string, string)[] evoSkill, (string, string)[] evoAttack = null)
    {
        var cands = new List<(string label, string path)>();
        var groups = new List<Group>();
        void Add(string title, MinionSfxKind kind, (string, string)[] pool)
        {
            if (pool == null || pool.Length == 0)
                return;
            groups.Add(new Group { title = title, minionKey = key, kind = kind, from = cands.Count, to = cands.Count + pool.Length - 1 });
            foreach (var c in pool)
                cands.Add(c);
        }
        Add($"기본 공격 · {name}", MinionSfxKind.Attack, attack);
        Add($"진화 공격 · {evoName} (비면 기본 공격)", MinionSfxKind.EvolvedAttack, evoAttack ?? attack); // (2026-12-12) 진화 전용 후보가 있으면 그것
        Add($"기본 스킬 · {skillDesc}", MinionSfxKind.Skill, skill);
        Add($"진화 스킬 · {evoSkillDesc} (루프 = 스킬 도는 동안 / 아니면 발동할 때)", MinionSfxKind.EvolutionSkill, evoSkill);
        return new Slot { title = $"미니언 · {name} → {evoName} ({key})", type = SFXType.MinionAttack, minionKey = key, candidates = cands.ToArray(), groups = groups.ToArray() };
    }

    // (2026-12-12 사용자) 미니언 기본 원거리 공격 (공용): 선택 = 7.Sounds/SFX/MinionAttack + SoundManager MinionAttack 칸
    //   + 탄을 쏘는 미니언 중 아직 공용 소리(MinionAttack.wav, 또는 그 복사본 Minion/Flame_Attack.wav)를 쓰는 미니언의 attackSfx도 새 소리로
    //   (미니언 칸에서 따로 고른 소리는 안 건드림). 근접·설치형(테어·오빗·트립)은 제외
    static readonly string[] RANGED_MINION_KEYS = { "Flame", "Random", "Ice", "Lightning", "Ray", "Bounce", "Pierce", "Thunder", "Rob", "Snap" };
    static readonly string[] SHARED_ATTACK_FILES = { S + "MinionAttack.wav", S + "Minion/Flame_Attack.wav" };

    static readonly Slot[] MINION_SLOTS =
    {
        new Slot
        {
            title = "미니언 · 기본 원거리 공격 (공용, 탄 쏘는 미니언 10종)",
            type = SFXType.MinionAttack,
            shareMinionKeys = RANGED_MINION_KEYS,
            candidates = new[]
            {
                ("작은 블래스터 빠르게 (0.26초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Small_Fast_mono.wav"),
                ("블래스터 짧고 부드럽게 (0.16초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Simple_Model_A_Short_Mellow_mono.wav"),
                ("블래스터 아주 짧게 밝게 (0.08초)", U + "WEAPONS/SciFi/Blasters_Simple/BLASTER_Small_Medium_Bright_mono.wav"),
                ("레트로 퓨 (0.48초)", U + "RETRO_LOFI/RETRO_Pew_01_mono.wav"),
                ("바람 휙 밝게 (0.19초)", U + "WHOOSHES/Air/WHOOSH_Air_Fast_Bright_RR1_mono.wav"),
                ("휙 짧게 (0.12초)", U + "WHOOSHES/Classic/WHOOSH_Fast_01_mono.wav"),
                ("휙 휘파람 (0.12초)", U + "WHOOSHES/Classic/WHOOSH_Short_01_Whistle_mono.wav"),
                ("입 퐁 어둡게 (0.13초)", U + "CARTOON/POP_Mouth_Darker_mono.wav"),
                ("풍선 톡 (0.09초)", U + "FOLEY/BALLOONS/BALLOON_Pop_Real_01_mono.wav"),
                ("작은 지직 (0.16초)", U + "ZAPS/ZAP_Subtle_07_mono.wav"),
                ("지직 휙 (0.2초)", U + "USER_INTERFACES/Appear_Disappear/UI_Animate_Zap_Swoosh_Appear_stereo.wav"),
            },
        },
        // (2026-12-11 사용자) 미니언 스킬로 버프가 걸릴 때 공용 (뭉치 공속·잭팟·페블·이클립스·피스트·아크 등)
        new Slot
        {
            title = "미니언 스킬 버프 (공용)",
            type = SFXType.MinionSkillBuff,
            candidates = new[]
            {
                ("밝고 짧은 반짝 (0.7초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Bright_Sci-Fi_Subtle_mono.wav"),
                ("RPG 공격 버프", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
                ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
                ("짧은 힘 모으기 (0.7초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Power_mono.wav"),
            },
        },
        MinionSlot("Flame", "신더", "슬래그", P_FIRE_SHOT, "주변 화염", P_FIRE_SKILL, "마그마 길", P_FIRE_EVO),
        // (2026-12-12 사용자) 슬래그(구 마그미) 패시브: 마그마탄이 맞아 터질 때 약한 폭발 (자주 남 → 짧고 작은 소리, 겹침 간격 0.08초·피치/볼륨 랜덤은 SoundManager 프리팹 칸)
        Single("미니언 · 슬래그(구 마그미) 마그마탄 맞아 터짐 (약한 폭발)", SFXType.MagmaSplash,
            ("작은 쿵 사라짐 (0.34초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Thump_Fade_mono.wav"),
            ("먹먹한 펑 (0.40초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Muffled_mono.wav"),
            ("먹먹한 펑 어둡게 (0.50초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Muffled_Dark_mono.wav"),
            ("어두운 작은 폭발 (0.40초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Dark_mono.wav"),
            ("작은 쾅 (0.43초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Bang_mono.wav"),
            ("속 빈 펑 (0.36초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Hollow_mono.wav"),
            ("지저분한 펑 (0.29초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Dirty_Distorted_mono.wav"),
            ("밝은 작은 폭발 (0.28초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Bright_mono.wav"),
            ("퐁 폭발 (0.40초)", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Poof_01_mono.wav"),
            ("불꽃 짧게 화르륵 (0.53초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_03_mono.wav"),
            ("오락실 작은 폭발 (0.50초)", U + "EXPLOSIONS/Arcade/EXPLOSION_Arcade_02_mono.wav"),
            ("레트로 폭발 (0.61초)", U + "RETRO_LOFI/LOFI_Explosion_01_mono.wav")),
        MinionSlot("Random", "뭉치", "잭팟", P_RANDOM_SHOT, "공격 속도 증가", P_SPEED_SKILL, "버프 중 부채꼴 발사마다", P_JACKPOT_EVO, P_JACKPOT_ATTACK),
        MinionSlot("Ice", "예티", "빅예티", P_ICE_SHOT, "빙결", P_ICE_SKILL, "큰 눈덩이 굴러감", P_ICE_EVO),
        MinionSlot("Lightning", "플래시", "노바", P_ELEC_SHOT, null, null, null, null),
        // (2026-12-12 사용자) 노바 번개 선(전디↔피뢰침, 피뢰침끼리)이 켜져 있는 동안 잔잔한 지지직 (루프로 저장)
        Single("미니언 · 노바 번개 선 지지직 (루프)", SFXType.LightningRodLoop,
            ("잔잔한 전기 - 루프용", U + "ELECTRICITY/ELECTRICITY_Subtle_loop_mono.wav"),
            ("불꽃 튀는 전기 - 루프용", U + "ELECTRICITY/ELECTRICITY_Sparks_Force_01_loop_mono.wav"),
            ("보송한 전기 - 루프용", U + "ELECTRICITY/ELECTRICITY_Distorted_Fizzy_loop_mono.wav"),
            ("까끌한 전기 - 루프용", U + "ELECTRICITY/ELECTRICITY_Fuzzy_Spikey_loop_mono.wav"),
            ("발전기 웅웅 - 루프용", U + "ENGINES_MOTORS_GENERATORS/GENERATOR_Buzzing_01_loop_mono.wav")),
        MinionSlot("Orbit", "오빗", "이클립스", P_ORBIT_SHOT, null, null, "닿은 곳 범위 피해", P_ORBIT_EVO),
        MinionSlot("Ray", "레이", "글린트", P_BEAM_SHOT, null, null, null, null),
        // (2026-12-12 사용자) 레이·글린트 탄이 강적(엘리트·보스)에 맞을 때
        Single("미니언 · 레이·글린트 탄이 강적에 맞음 (빛이 퍼지는 느낌, 작게)", SFXType.RayBigHit,
            ("밝은 SF 반짝 작게 (0.69초, 지금)", U + "MAGIC_SPELLS/MAGIC_SPELL_Bright_Sci-Fi_Subtle_mono.wav"),
            ("밝은 반짝 아주 짧게 1 (0.18초)", U + "SCIFI/SCIFI_Bright_01_mono.wav"),
            ("밝은 반짝 아주 짧게 2 (0.18초)", U + "SCIFI/SCIFI_Bright_02_mono.wav"),
            ("밝은 패드 찌르기 작게", U + "MAGIC_SPELLS/MAGIC_SPELL_Distinct_Thrust_Bright_Pad_Subtle_mono.wav"),
            ("쇠 울림 핑퐁 작게", U + "MAGIC_SPELLS/MAGIC_SPELL_Fade_In_Metallic_Pingpong_Fade_Subtle_mono.wav"),
            ("빠른 쇠 번개 작게", U + "MAGIC_SPELLS/MAGIC_SPELL_Fast_Bolt_Metallic_Dirty_Tail_Subtle_mono.wav"),
            ("유령 쇳소리 휙 작게", U + "MAGIC_SPELLS/MAGIC_SPELL_Ghost_Metallic_Whoosh_Subtle_mono.wav"),
            ("빛 터져 퍼짐 (0.88초, 이전)", U + "MAGIC_SPELLS/MAGIC_SPELL_Short_Fast_Burst_Quick_Fade_mono.wav")),
        MinionSlot("Bounce", "플릭", "페블", P_BOUNCE_SHOT, null, null, "스플래시 + 공속", P_BOUNCE_EVO, P_PEBBLE_ATTACK),
        MinionSlot("Pierce", "피어", "랜스", P_PIERCE_SHOT, null, null, "관통 출혈탄", P_PIERCE_EVO),
        MinionSlot("Thunder", "크랙", "아크", P_ELEC_SHOT, "번개 스턴", P_THUNDER_SKILL, "번개 구름", P_THUNDER_EVO),
        // (2026-12-12 사용자) 아크 스킬 구름이 번개를 칠 때마다 (사용자가 고름)
        Single("미니언 · 아크 구름 번개 칠 때마다", SFXType.ThunderCloudStrike,
            ("천둥 쾅 우르릉 (짧은 쪽)", U + "THUNDER/THUNDER_Clap_Rumble_06_mono.wav"),
            ("천둥 쾅 우르릉 1", U + "THUNDER/THUNDER_Clap_Rumble_01_stereo.wav"),
            ("천둥 쾅 우르릉 3", U + "THUNDER/THUNDER_Clap_Rumble_03_stereo.wav"),
            ("전기총 천둥", U + "WEAPONS/SciFi/Shock_Rifle/SHOCK_RIFLE_Clap_Thunder_Tail_01_mono.wav"),
            ("밝은 천둥 전기총", U + "WEAPONS/SciFi/Shock_Rifle/SHOCK_RIFLE_Clap_Bright_Thunder_Tail_01_mono.wav"),
            ("깊은 지직 1", U + "ZAPS/ZAP_Deep_01_mono.wav"),
            ("깊은 지직 3", U + "ZAPS/ZAP_Deep_03_mono.wav"),
            ("보통 지직", U + "ZAPS/ZAP_Generic_01_mono.wav"),
            ("밝은 지직", U + "ZAPS/ZAP_Bright_01_mono.wav"),
            ("전기 스파크", U + "ELECTRICITY/ELECTRICITY_Spark_01_mono.wav")),
        MinionSlot("Mine", "트립", "폴아웃", P_MINE_SHOT, null, null, "폭탄 굴러감", P_MINE_EVO),
        MinionSlot("Berserker", "테어", "피스트", P_CLAW_SHOT, "출혈 광분", P_CLAW_SKILL, "초당 할퀴기", P_CLAW_EVO),
        MinionSlot("Rob", "로브", "시즈", P_MORTAR_SHOT, null, null, "폭격", P_MORTAR_EVO),
        MinionSlot("Snap", "스냅", "플링", P_VINE_SHOT, null, null, "덩굴 속박", P_VINE_EVO),
    };

    // ===== (2026-12-11 사용자) 게임 진행·알림 소리 (고르기 전엔 무음, 면역 쉴드는 PowerUp · 경험치는 Click)
    const string RC = "Assets/SoundPackage/Cartoon Game Sound 2.0/";
    const string CGS = "Assets/SoundPackage/Casual Game Sounds U6/CasualGameSounds/";
    static Slot Single(string title, SFXType type, params (string, string)[] cands)
        => new Slot { title = title, type = type, candidates = cands };

    static readonly Slot[] GAME_SLOTS =
    {
        Single("진행 · 슬라임 피해 (적이 끝에 닿음 등)", SFXType.SlimeHurt,
            // (2026-12-12 사용자) 바꾸기: 말랑한 "철퍽" 쪽 새 후보 (지금 = 말랑 쿵 1)
            ("말랑 쿵 1 (0.39초, 지금)", U + "THUDS_THUMPS/THUD_Squishy_01_mono.wav"),
            ("말랑 쿵 2", U + "THUDS_THUMPS/THUD_Squishy_02_mono.wav"),
            ("말랑 쿵 3 (0.7초)", U + "THUDS_THUMPS/THUD_Squishy_03_mono.wav"),
            ("말랑 쿵 4", U + "THUDS_THUMPS/THUD_Squishy_04_mono.wav"),
            ("말랑 쿵 5", U + "THUDS_THUMPS/THUD_Squishy_05_mono.wav"),
            ("슬라임 몬스터 1", U + "MONSTERS_CREATURES/MONSTER_Slime_01_mono.wav"),
            ("슬라임 몬스터 2", U + "MONSTERS_CREATURES/MONSTER_Slime_02_mono.wav"),
            ("레트로 맞음 (0.3초)", U + "RETRO_LOFI/RETRO_Impact_01_mono.wav"),
            ("레트로 퍽 짧게 (0.1초)", U + "RETRO_LOFI/RETRO_Bump_02_mono.wav"),
            ("RPG 맞음 (0.7초)", RPG + "12_Player_Movement_SFX/61_Hit_03.wav"),
            ("RPG 살 타격 (0.7초)", RPG + "10_Battle_SFX/15_Impact_flesh_02.wav"),
            ("만화 꽥 (0.5초)", U + "CARTOON/CARTOON_Squeek_01_mono.wav"),
            ("슬라임 꿀렁 A (1.9초)", U + "ALIENS/ALIEN_Slime_Communication_04_mono.wav"),
            ("슬라임 꿀렁 B (2.0초)", U + "ALIENS/ALIEN_Slime_Communication_08_mono.wav"),
            ("에너지 충돌 (2.0초)", U + "IMPACTS/Energy/IMPACT_Energy_Solid_03_mono.wav")),
        // (2026-12-14 사용자) 위기 연출: 체력 30% 이하 동안 심장 소리 루프 (LowHpWarning)
        Single("진행 · 위기 심장 소리 (체력 30% 이하, 루프 켜고 저장)", SFXType.LowHpHeartbeat,
            ("심장 박동 루프 A", U + "HUMAN/Heartbeat/Heartbeat_Pulse_04_loop_mono.wav"),
            ("심장 박동 루프 B", U + "HUMAN/Heartbeat/Heartbeat_Pulse_05_loop_mono.wav"),
            ("심장 박동 루프 C", U + "HUMAN/Heartbeat/Heartbeat_Pulse_07_loop_mono.wav"),
            ("외계 심장 웅웅 루프", U + "ALIENS/ALIEN_Heart_Pulse_Noise_01_loop_mono.wav")),
        Single("진행 · 슬라임 레벨업", SFXType.SlimeLevelUp,
            ("레트로 파워업 (1.0초)", U + "RETRO_LOFI/RETRO_Powerup_03_mono.wav"),
            ("레트로 보너스 (0.7초)", U + "RETRO_LOFI/RETRO_Bonus_02_mono.wav"),
            ("하프 세 음 올라감 (1.9초)", U + "PUZZLES/PUZZLE_Success_Harp_Three_Note_Bright_Wet_stereo.wav"),
            ("삑 세 음 올라감 (0.2초)", U + "PUZZLES/PUZZLE_Success_Beep_Three_Note_Climb_Dry_stereo.wav"),
            ("종소리 세 음 올라감 (1.6초)", U + "PUZZLES/PUZZLE_Success_Bell_Voice_Three_Note_Climb_Wet_stereo.wav"),
            ("만화 피리 올라감 (0.7초)", U + "CARTOON/CARTOON_Flute_Up_01_mono.wav"),
            ("밝은 성공 짧은 연주 (3.4초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Platform_Positive_03a_Fast_stereo.wav"),
            ("RPG 부활 (6.7초)", RPG + "8_Buffs_Heals_SFX/30_Revive_03.wav")),
        Single("진행 · 용사 변신 (용사 선택 카드)", SFXType.HeroTransform,
            ("금관 팡파레 밝게 (1.2초)", U + "PUZZLES/PUZZLE_Success_Brass_Fanfare_Bright_Wet_stereo.wav"),
            ("부딪히는 밝은 빛 (2.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Clashing_Brightness_mono.wav"),
            ("올라가는 종소리 (3.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Attacking_Climbing_Bells_mono.wav"),
            ("RPG 공격 버프 (3.3초)", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
            ("만화 마법 반짝 (4.0초)", U + "CARTOON/CARTOON_Magic_01_mono.wav"),
            ("밝은 승리 멜로디 (4.9초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Platform_Positive_01_stereo.wav"),
            ("오케스트라 전투 짧은 연주 (5.2초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Orchestral_Battle_Neutral_stereo.wav"),
            ("공간 왜곡 충전 (9.1초, 길어서 앞만)", U + "SPACE_WARPS/SPACE_WARP_Chargeup_Warp_mono.wav")),
        // (2026-12-11 사용자) 엘리트 등장·wave 시작 후보 다시 (이전 후보는 쓸 만한 게 없었음): 울음·포효 / 종·나팔·함성 위주
        Single("진행 · 엘리트 등장", SFXType.EliteAppear,
            ("괴물 포효 (1.8초)", U + "MONSTERS_CREATURES/MONSTER_Roar_02_mono.wav"),
            ("사자 포효 (2.3초, 피치 올리면 귀여움)", U + "ANIMALS/ANIMAL_Lion_Roar_03_mono.wav"),
            ("호랑이 포효 (1.7초)", U + "ANIMALS/ANIMAL_Tiger_Roar_01_mono.wav"),
            ("외계 괴물 공격 울음 A (0.9초)", U + "ALIENS/ALIEN_Attack_Roar_01_mono.wav"),
            ("외계 괴물 공격 울음 B (1.1초)", U + "ALIENS/ALIEN_Attack_Roar_05_mono.wav"),
            ("깊은 으르렁 (1.4초)", U + "MONSTERS_CREATURES/MONSTER_Growl_Deep_04_Medium_mono.wav"),
            ("짧은 으르렁 (1.4초)", U + "MONSTERS_CREATURES/MONSTER_Growl_Short_05_mono.wav"),
            ("오크 기합 (1.1초)", U + "MONSTERS_CREATURES/ORCH_Grunt_01_mono.wav"),
            ("날아와 쾅 (1.7초)", U + "IMPACTS/Incoming/IMPACT_Incoming_Bang_Plain_01_mono.wav"),
            ("휙 날아와 쾅 (2.3초)", U + "IMPACTS/Incoming/IMPACT_Incoming_Whoosh_Bang_01_mono.wav")),
        // (2026-12-11 사용자) wave 시작 후보 3차 (종·나팔·함성도 별로였음): 칼 뽑기·상승음·휙 지나감·밝은 신스·북 + 이름 없는 캐주얼 팩 소리
        Single("진행 · wave 시작", SFXType.WaveStart,
            ("칼 뽑는 쇳소리 (1.8초)", U + "WEAPONS/Melee/Swords/SWORD_Blade_Slide_03_mono.wav"),
            ("짧게 솟는 상승음 (0.5초)", U + "CHARGE_UPS_DOWNS/CHARGE_Sci-Fi_High_Pass_Sweep_12_Semi_Up_500ms_mono.wav"),
            ("물결 상승음 (1.0초)", U + "CHARGE_UPS_DOWNS/CHARGE_Complex_Wet_12_Semi_Up_1000ms_mono.wav"),
            ("SF 휙 지나감 (1.3초)", U + "WHOOSHES/SciFi/WHOOSH_SciFi_ZoomBy_01_mono.wav"),
            ("SF 휙 길게 (2.4초)", U + "WHOOSHES/SciFi/WHOOSH_SciFi_ZoomBy_03_mono.wav"),
            ("따뜻한 신스 밝은 음 A (1.5초)", U + "MUSIC_EFFECTS/Solo_Warm_Synth/MUSIC_EFFECT_Solo_Warm_Synth_Positive_01_stereo.wav"),
            ("따뜻한 신스 밝은 음 B (1.4초)", U + "MUSIC_EFFECTS/Solo_Warm_Synth/MUSIC_EFFECT_Solo_Warm_Synth_Positive_06_stereo.wav"),
            ("부족 북 (4.0초)", U + "CROWDS/Tribe/TRIBE_Drums_02_loop_mono.wav"),
            ("캐주얼 팩 05 (2.0초)", CGS + "DM-CGS-05.wav"),
            ("캐주얼 팩 11 (2.7초)", CGS + "DM-CGS-11.wav"),
            ("캐주얼 팩 12 (1.9초)", CGS + "DM-CGS-12.wav"),
            ("캐주얼 팩 43 (2.0초)", CGS + "DM-CGS-43.wav"),
            ("캐주얼 팩 48 (2.0초)", CGS + "DM-CGS-48.wav"),
            ("캐주얼 팩 49 (2.3초)", CGS + "DM-CGS-49.wav")),
        // (2026-12-11 사용자) wave 시작 둥둥둥 다음 마지막 호른 (횟수·간격 = InGame 씬 GameManager 인스펙터)
        // (2026-12-15 사용자) 호른 후보 2차: 팩에 진짜 "전쟁 뿔나팔" 파일은 없음 → 음높이 분석으로 "한 음을 길게 부는" 소리 위주로 골라 앞에 둠
        //   (선율이 바뀌는 금관 연주는 뒤쪽). 뱃고동·코끼리는 피치 1.2~1.4로 올리면 뿔나팔 느낌
        Single("진행 · wave 시작 호른 (둥둥둥 다음)", SFXType.WaveStartHorn,
            ("★ 금관 낮게 한 음 길게 (2.3초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_11_stereo.wav"),
            ("★ 금관 한 음 길게 B (1.9초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_08_stereo.wav"),
            ("★ 금관 한 음 C (1.8초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_07_stereo.wav"),
            ("★ 금관 낮고 묵직 (긴장감, 3.7초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Negative_11_stereo.wav"),
            ("★ 금관 어두운 한 음 (2.2초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Negative_13_stereo.wav"),
            ("금관 어두운 짧게 (1.7초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Negative_05_stereo.wav"),
            ("★ 오케스트라 전투 시작 (5.2초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Orchestral_Battle_Neutral_stereo.wav"),
            ("금관 한 번 빵 (1.0초)", U + "PUZZLES/PUZZLE_Success_Brass_Stab_Wet_stereo.wav"),
            ("금관 팡파레 (1.2초)", U + "PUZZLES/PUZZLE_Success_Brass_Fanfare_Wet_stereo.wav"),
            ("뱃고동 길게 (3.8초, 피치 올리면 뿔나팔)", U + "ALARMS/Foghorn/ALARM_Foghorn_loop_stereo.wav"),
            ("뱃고동 끝부분 (4.2초)", U + "ALARMS/Foghorn/ALARM_Foghorn_end_stereo.wav"),
            ("코끼리 나팔 길게 한 음 (2.3초)", U + "ANIMALS/ANIMAL_Elephant_Trunk_Trumpet_11_mono.wav"),
            ("코끼리 나팔 낮게 (2.0초)", U + "ANIMALS/ANIMAL_Elephant_Trunk_Trumpet_13_mono.wav"),
            ("금관 밝은 연주 01 (선율, 2.1초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_01_stereo.wav"),
            ("금관 밝은 연주 16 (선율, 2.3초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_16_stereo.wav")),
        Single("진행 · 강적 면역 쉴드 켜짐 (비면 PowerUp)", SFXType.ImmuneShield,
            ("지금 소리 (PowerUp)", S + "TileItemUpgradeSuceess.wav"),
            ("보호막 울림 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Shield_mono.wav"),
            ("부드러운 쇳소리 (1.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Soft_Metal_mono.wav"),
            ("RPG 막기 (1.3초)", RPG + "10_Battle_SFX/39_Block_03.wav"),
            ("만화 방벽 (2.4초)", RC + "s_ef_ce_barrier.wav"),
            ("만화 AT필드 (2.5초)", RC + "s_ef_ce_atfield.wav"),
            ("밝은 보호막 웅웅 (2.2초)", U + "FORCE_FIELDS/FORCE_FIELD_Bright_02_loop_mono.wav"),
            ("RPG 방어 버프 (4.0초)", RPG + "8_Buffs_Heals_SFX/17_Def_buff_01.wav")),
        Single("진행 · 경험치 구매 (비면 Click, 레벨업이면 레벨업 소리만)", SFXType.ExpGain,
            ("삑 두 음 올라감 (0.1초)", U + "USER_INTERFACES/Beeps/UI_Beep_Double_Clean_Up_stereo.wav"),
            ("동전 넣기 (0.3초)", U + "MONEY_CASH_CURRENCY/SLOT_MACHINE_Insert_Coin_01_mono.wav"),
            ("로파이 코인 (0.4초)", U + "RETRO_LOFI/LOFI_Coin_01_mono.wav"),
            ("유리 알림 (0.4초)", U + "NOTIFICATIONS/NOTIFICATION_Glass_03_mono.wav"),
            ("피아노 두 음 (0.5초)", U + "PUZZLES/PUZZLE_Success_Piano_Two_Note_Fast_Soft_Dry_stereo.wav"),
            ("RPG 아이템 사용 (1.3초)", RPG + "10_UI_Menu_SFX/051_use_item_01.wav"),
            ("레트로 파워업 짧게 (1.3초)", U + "RETRO_LOFI/RETRO_Powerup_01_mono.wav"),
            ("레트로 보너스 (1.8초)", U + "RETRO_LOFI/RETRO_Bonus_01_mono.wav")),
        // (2026-12-12 사용자) 후보 추가 + 원본 크기 표시(dB, 작을수록 조용). 지금 = "비 (10.6초)" 볼륨 0.18
        Single("로비 · 빗소리 (루프 켜고 저장)", SFXType.RainLoop,
            ("비 약하게 (4.7초, 아주 조용 -34dB)", U + "ELEMENTS/Water/Rain/RAIN_Suburban_Light_loop_stereo.wav"),
            ("비 보통 A (5.8초, -23dB)", U + "ELEMENTS/Water/Rain/RAIN_Moderate_5sec_loop_stereo.wav"),
            ("비 보통 B (5.6초, 조용 -27dB)", U + "ELEMENTS/Water/Rain/RAIN_Suburban_Medium_loop_stereo.wav"),
            ("비 (10.6초, -25dB)", U + "ELEMENTS/Water/Rain/RAIN_Loop_01_loop_stereo.wav"),
            ("동네 굵은 비 (5.3초, 조용 -27dB)", U + "ELEMENTS/Water/Rain/RAIN_Suburban_Heavy_loop_stereo.wav"),
            ("홈통 물 흐름 (2.5초, -19dB)", U + "ELEMENTS/Water/Rain/RAIN_Drain_Pipe_loop_mono.wav"),
            ("쇠 지붕 위 빗소리 (8.8초, -20dB)", U + "ELEMENTS/Water/Rain/RAIN_Summer_Under_Metal_Roof_8sec_loop_stereo.wav"),
            ("쇠 지붕 위 빗소리 짧게 (5.0초, 큼 -15dB)", U + "ELEMENTS/Water/Rain/RAIN_Summer_Under_Metal_Roof_5sec_loop_stereo.wav"),
            ("여름 폭우 (7.8초, -20dB)", U + "ELEMENTS/Water/Rain/RAIN_Summer_Heavy_loop_stereo.wav"),
            ("폭우 (11.5초, -18dB)", U + "ELEMENTS/Water/Rain/RAIN_Heavy_loop_stereo.wav"),
            ("폭우 짧게 (3.2초, -19dB)", U + "ELEMENTS/Water/Rain/RAIN_Heavy_3sec_loop_stereo.wav")),
        Single("UI · 튜토리얼 다음 단계", SFXType.TutorialNext,
            ("삑 부드럽게 (0.1초)", U + "USER_INTERFACES/Beeps/UI_Beep_Single_Clean_Smoth_stereo.wav"),
            ("알림 딸깍 (0.4초)", U + "NOTIFICATIONS/NOTIFICATION_Click_03_mono.wav"),
            ("디지털 알림 (0.4초)", U + "NOTIFICATIONS/NOTIFICATION_Digital_02_mono.wav"),
            ("유리 알림 (0.5초)", U + "NOTIFICATIONS/NOTIFICATION_Glass_01_mono.wav"),
            ("깔끔한 삑삑 등장 (1.1초)", U + "USER_INTERFACES/Appear_Disappear/UI_Animate_Clean_Beeps_Appear_stereo.wav"),
            ("RPG 확인 (1.3초)", RPG + "10_UI_Menu_SFX/013_Confirm_03.wav"),
            ("RPG 메뉴 넘김 (1.3초)", RPG + "10_UI_Menu_SFX/001_Hover_01.wav")),
        // (2026-12-12 사용자) 미니언 머지 소리 바꾸기 (예전 = TileItemUpgradeSuceess.wav, 강화 성공·PowerUp과 같은 소리)
        Single("진행 · 미니언 머지", SFXType.MinionMerge,
            ("예전 소리 (강화 성공, 0.7초)", S + "TileItemUpgradeSuceess.wav"),
            ("안 쓰던 MinionMerge.wav (0.1초)", S + "MinionMerge.wav"),
            ("만화 퐁 (0.5초)", U + "CARTOON/CARTOON_Plop_01_mono.wav"),
            ("팝 A (0.3초)", U + "NOTIFICATIONS/NOTIFICATION_Pop_03_mono.wav"),
            ("팝 B (0.3초)", U + "NOTIFICATIONS/NOTIFICATION_Pop_08_mono.wav"),
            ("실로폰 한 번 (0.4초)", U + "PUZZLES/PUZZLE_Success_Xylophone_2_Stab_Dry_stereo.wav"),
            ("기타 두 음 올라감 (0.4초)", U + "PUZZLES/PUZZLE_Success_Guitar_1_Very_Fast_Two_Note_Climb_Dry_stereo.wav"),
            ("피아노 두 음 (0.5초)", U + "PUZZLES/PUZZLE_Success_Piano_Two_Note_Fast_Dry_stereo.wav"),
            ("하프 두 음 (0.7초)", U + "PUZZLES/PUZZLE_Success_Harp_Two_Note_Fast_Wet_stereo.wav"),
            ("자물쇠 딸깍 팝 (0.7초)", U + "LOCKS_KEYS/LOCK_Metal_Padlock_Unlock_Pop_01_mono.wav")),
        // (2026-12-13 사용자) 타이틀 인트로 3순간 (Timeline Assets/5.Animation/Title/TitleIntro.playable의 소리 표시(SoundMarker) 시점, 비면 무음)
        Single("타이틀 · ① 슬라임 등장 (0.3초, 말랑하게 커짐)", SFXType.TitleSlimeAppear,
            ("만화 보잉 A (0.7초)", U + "CARTOON/CARTOON_Boing_01_mono.wav"),
            ("만화 보잉 B (0.7초)", U + "CARTOON/CARTOON_Boing_02_mono.wav"),
            ("스프링 통 (0.6초)", U + "CARTOON/CARTOON_Spring_Bounce_01_mono.wav"),
            ("스프링 짧게 (0.3초)", U + "CARTOON/CARTOON_Spring_Bounce_03_mono.wav"),
            ("만화 퐁 (0.5초)", U + "CARTOON/CARTOON_Plop_01_mono.wav"),
            ("만화 출렁 (0.8초)", U + "CARTOON/CARTOON_Wobble_01_mono.wav"),
            ("만화 점프 (0.8초)", U + "CARTOON/CARTOON_Jump_01_mono.wav"),
            ("말랑 쿵 (0.4초)", U + "THUDS_THUMPS/THUD_Squishy_02_mono.wav"),
            ("슬라임 몬스터 (1.0초)", U + "MONSTERS_CREATURES/MONSTER_Slime_02_mono.wav"),
            ("슬라임 외계인 소리 (0.8초)", U + "ALIENS/ALIEN_Slime_Communication_03_mono.wav")),
        // (2026-12-13 사용자) 용사들 등장 = 힘찬 기합 소리
        Single("타이틀 · ② 용사들 등장 기합 (0.9초)", SFXType.TitleHeroAppear,
            ("무술 기합 03 (0.5초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Shout_03_mono.wav"),
            ("무술 기합 07 (0.4초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Shout_07_mono.wav"),
            ("무술 기합 10 (0.5초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Shout_10_mono.wav"),
            ("무술 기합 12 (0.4초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Shout_12_mono.wav"),
            ("무술 기합 길게 16 (0.6초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Shout_16_mono.wav"),
            ("무술 기합 길게 17 (0.9초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Shout_17_mono.wav"),
            ("무술 기합 22 (0.5초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Shout_22_mono.wav"),
            ("다른 남자 기합 (0.4초)", U + "VOICES/Martial_Arts_Male/VOICE_Martial_Art_Male_C_Shout_03_mono.wav"),
            ("전투 함성 짧게 (0.7초)", U + "VOICES/Fighting/FIGHTING_Chant_Short_Male_02_mono.wav"),
            ("전투 함성 (1.2초)", U + "VOICES/Fighting/FIGHTING_Chant_Short_Male_03_mono.wav"),
            ("전투 외침 (0.9초)", U + "VOICES/Fighting/FIGHTING_Chant_Scream_Male_02_mono.wav"),
            ("전투 외침 길게 (1.5초)", U + "VOICES/Fighting/FIGHTING_Chant_Scream_Male_01_mono.wav"),
            ("\"야!\" (0.5초)", U + "VOICES/Exclamations/EXCLAMATION_Male_B_Yah_mono.wav"),
            ("중세 전투 함성 (1.7초)", U + "BATTLES/Medieval/BATTLE_Medieval_Segment_01_Crop_stereo.wav")),
        Single("타이틀 · ③ 타이틀 글씨 등장 (지금 안 씀: Timeline에서 뺌)", SFXType.TitleLogoAppear,
            // (2026-12-13 사용자) 다른 후보 추가 (위 = 새 후보, 아래 = 처음 후보)
            ("[새] 금관 밝은 연주 02 (2.2초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_02_stereo.wav"),
            ("[새] 금관 밝은 연주 05 (1.9초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_05_stereo.wav"),
            ("[새] 금관 밝은 연주 08 (1.9초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_08_stereo.wav"),
            ("[새] 하프 밝은 연주 02 (2.1초)", U + "MUSIC_EFFECTS/Solo_Harp/MUSIC_EFFECT_Solo_Harp_Positive_02_stereo.wav"),
            ("[새] 하프 밝은 연주 05 (2.6초)", U + "MUSIC_EFFECTS/Solo_Harp/MUSIC_EFFECT_Solo_Harp_Positive_05_stereo.wav"),
            ("[새] 종소리 노래 01 (2.0초)", U + "MUSIC_EFFECTS/Solo_Solo_Bell_Voice/MUSIC_EFFECT_Bell_Voice_Positive_01_stereo.wav"),
            ("[새] 종소리 노래 05 (1.9초)", U + "MUSIC_EFFECTS/Solo_Solo_Bell_Voice/MUSIC_EFFECT_Bell_Voice_Positive_05_stereo.wav"),
            ("[새] 실로폰 밝게 (1.2초)", U + "MUSIC_EFFECTS/Solo_Xylophone/MUSIC_EFFECT_Solo_Xylophone_Positive_01_stereo.wav"),
            ("[새] 레트로 칩튠 밝게 (1.0초)", U + "MUSIC_EFFECTS/Solo_Chip_Arp/MUSIC_EFFECT_Solo_Chip_Arp_Positive_01_stereo.wav"),
            ("[새] 관중 박수·환호 (2.4초)", U + "CROWDS/Medieval_Jousting_Tournament/AUDIENCE_Claps_and_Cheers_04_stereo.wav"),
            ("[새] 묵직하게 쿵 (2.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Slow_In_Muffled_Boom_mono.wav"),
            ("[새] 크게 쾅 울림 (5.7초, 길게 울림)", U + "DOORS_GATES_DRAWERS/DOOR_Sci-Fi_Large_Slam_Reverb_mono.wav"),
            ("[새] 밝은 패드 쭉 (3.9초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Distinct_Thrust_Bright_Pad_mono.wav"),
            ("[새] 반짝 흐르는 꼬리 (2.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flanger_Bright_Tail_mono.wav"),
            ("[새] 차오르는 소리 (1.0초)", U + "CHARGE_UPS_DOWNS/CHARGE_Complex_Wet_12_Semi_Up_1000ms_mono.wav"),
            ("[새] 부드러운 차임 (1.0초)", U + "USER_INTERFACES/Notifications/UI_Notification_Soft_Chime_01_stereo.wav"),
            ("금관 팡파레 (1.2초)", U + "PUZZLES/PUZZLE_Success_Brass_Fanfare_Wet_stereo.wav"),
            ("금관 팡파레 밝게 (1.2초)", U + "PUZZLES/PUZZLE_Success_Brass_Fanfare_Bright_Wet_stereo.wav"),
            ("금관 밝은 연주 01 (2.1초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_01_stereo.wav"),
            ("금관 밝은 연주 06 (1.8초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_06_stereo.wav"),
            ("금관 밝은 연주 10 (2.5초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_10_stereo.wav"),
            ("하프 세 음 밝게 (1.7초)", U + "PUZZLES/PUZZLE_Success_Harp_Three_Note_Bright_End_Wet_stereo.wav"),
            ("종소리 세 음 올라감 (1.6초)", U + "PUZZLES/PUZZLE_Success_Bell_Voice_Three_Note_Climb_Wet_stereo.wav"),
            ("올라가는 종 마법 (3.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Attacking_Climbing_Bells_mono.wav"),
            ("오케스트라 전투 (5.2초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Orchestral_Battle_Neutral_stereo.wav"),
            ("플랫폼 성공 음악 (4.9초)", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Platform_Positive_01_stereo.wav")),
        // (2026-12-13 사용자) 멀티 대기 창에서 다른 유저가 들어와 인원 수가 오를 때마다 (MultiWaitingPanel.Set, 비면 무음)
        Single("멀티 · 대기 인원 늘어남 (\"2/8\" → \"3/8\")", SFXType.MultiPlayerJoin,
            ("팝 (0.3초)", U + "NOTIFICATIONS/NOTIFICATION_Pop_03_mono.wav"),
            ("밝은 휘익 등장 (0.2초)", U + "USER_INTERFACES/Appear_Disappear/UI_Animate_Bright_Whistle_Appear_stereo.wav"),
            ("삑 두 음 올라감 (0.1초)", U + "USER_INTERFACES/Beeps/UI_Beep_Double_Clean_Up_stereo.wav"),
            ("유리 알림 (0.5초)", U + "NOTIFICATIONS/NOTIFICATION_Glass_01_mono.wav"),
            ("디지털 알림 (0.5초)", U + "NOTIFICATIONS/NOTIFICATION_Digital_01_mono.wav"),
            ("8비트 알림 (0.4초)", U + "NOTIFICATIONS/NOTIFICATION_8bit_03_mono.wav"),
            ("실로폰 한 번 (0.4초)", U + "PUZZLES/PUZZLE_Success_Xylophone_2_Stab_Dry_stereo.wav"),
            ("밝은 건반 알림 (1.0초)", U + "USER_INTERFACES/Notifications/UI_Notification_Bright_Keys_01_stereo.wav"),
            ("밝은 현 튕김 알림 (1.2초)", U + "USER_INTERFACES/Notifications/UI_Notification_Bright_Plucks_01_stereo.wav"),
            ("부드러운 종 세 번 (1.3초)", U + "USER_INTERFACES/Notifications/UI_Notification_3x_Soft_Bells_01_mono.wav"),
            ("로파이 코인 (0.4초)", U + "RETRO_LOFI/LOFI_Coin_01_mono.wav")),
        // (2026-12-11 사용자) 비워 두면 튜토리얼 다음 단계 소리를 같이 씀 (ToastCanvas)
        Single("UI · 토스트 알림 (비면 튜토리얼 다음 단계 소리)", SFXType.Toast,
            ("삑 아주 작게 (짧게)", U + "USER_INTERFACES/Beeps/UI_Beep_Single_Softer_stereo.wav"),
            ("삑 두 번 밝게 (0.1초)", U + "USER_INTERFACES/Beeps/UI_Beep_Double_Quick_Bright_Short_stereo.wav"),
            ("작은 지직 등장 (0.2초)", U + "USER_INTERFACES/Appear_Disappear/UI_Animate_Zap_Subtle_Appear_stereo.wav"),
            ("쇠 알림 (0.4초)", U + "NOTIFICATIONS/NOTIFICATION_Metal_02_mono.wav"),
            ("유리 알림 (0.5초)", U + "NOTIFICATIONS/NOTIFICATION_Glass_05_mono.wav"),
            ("8비트 알림 (0.5초)", U + "NOTIFICATIONS/NOTIFICATION_8bit_01_mono.wav"),
            ("RPG 거절 (1.3초)", RPG + "10_UI_Menu_SFX/033_Denied_03.wav")),
    };

    static readonly Slot[] SLOTS = Concat(Concat(GAME_SLOTS, HERO_SLOTS), MINION_SLOTS);

    static Slot[] Concat(Slot[] a, Slot[] b)
    {
        var r = new Slot[a.Length + b.Length];
        a.CopyTo(r, 0);
        b.CopyTo(r, a.Length);
        return r;
    }


    int slotIndex;
    Vector2 scroll;
    AudioSource previewSource;
    string playingPath;
    string playingId; // 미리 듣는 소리의 저장 대상 (그 대상 볼륨·피치를 바꾸면 듣는 중인 소리에 바로 반영)

    // (2026-12-11) 볼륨·피치·루프를 저장 대상(SFXType·미니언 칸)마다 따로
    class Setting
    {
        public float volume = 1f, pitch = 1f;
        public bool loop;
        public bool dirty; // 저장 안 한 변경
    }
    readonly Dictionary<string, Setting> settings = new Dictionary<string, Setting>();

    [MenuItem("Tools/Sound/Sound Picker")]
    public static void Open() => GetWindow<SoundPickerWindow>("Sound Picker");

    void OnEnable() => settings.Clear();

    void OnDisable()
    {
        if (previewSource != null)
            DestroyImmediate(previewSource.gameObject);
    }

    Slot Current => SLOTS[Mathf.Clamp(slotIndex, 0, SLOTS.Length - 1)];

    Setting Get(Target t)
    {
        if (settings.TryGetValue(t.Id, out Setting st))
            return st;
        SFXData d = FindData(t);
        st = new Setting
        {
            volume = d != null ? d.volume : 1f,
            pitch = d != null && d.pitch > 0f ? d.pitch : 1f,
            loop = d != null && d.loop,
        };
        settings[t.Id] = st;
        return st;
    }

    void Update()
    {
        // 듣는 중 표시(♪) 갱신 (루프가 아니면 끝나면 사라짐)
        if (playingPath != null && (previewSource == null || !previewSource.isPlaying))
        {
            playingPath = null;
            playingId = null;
            Repaint();
        }
    }

    void OnGUI()
    {
        var titles = new string[SLOTS.Length];
        for (int i = 0; i < SLOTS.Length; i++)
            titles[i] = string.IsNullOrEmpty(SLOTS[i].minionKey) ? $"{SLOTS[i].title} ({SLOTS[i].type})" : SLOTS[i].title;
        slotIndex = EditorGUILayout.Popup("용도", slotIndex, titles);
        Slot slot = Current;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("■ 멈춤"))
                Stop();
            if (GUILayout.Button("다시 읽기 (저장 안 한 값 버림)"))
                settings.Clear();
        }

        if (slot.groups == null)
            DrawTargetHeader(slot.title, Target.Of(slot.type));

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("후보 (▶ 듣기 → 선택 = 게임에 연결)", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < slot.candidates.Length; i++)
        {
            var (label, path) = slot.candidates[i];
            Target target = TargetOf(slot, i);
            Group group = GroupStartingAt(slot, i);
            if (group != null)
            {
                EditorGUILayout.Space(8);
                DrawTargetHeader(group.title, target);
            }
            SFXData td = FindData(target);
            AudioClip typeClip = td != null ? td.audioClip : null;
            bool exists = File.Exists(path);
            bool chosen = typeClip != null && exists && IsSameSource(typeClip, path);
            using (new EditorGUILayout.HorizontalScope(chosen ? "box" : GUIStyle.none))
            {
                GUI.enabled = exists;
                string mark = chosen ? "★ " : playingPath == path ? "♪ " : "";
                EditorGUILayout.LabelField($"{mark}{i + 1}. {label}", GUILayout.MinWidth(180));
                if (GUILayout.Button("▶", GUILayout.Width(32)))
                    Play(AssetDatabase.LoadAssetAtPath<AudioClip>(path), path, target);
                if (GUILayout.Button("선택", GUILayout.Width(48)))
                {
                    Setting st = Get(target);
                    Choose(target, path, st.volume, st.pitch, st.loop);
                    if (slot.shareMinionKeys != null)
                        ShareToMinions(slot.shareMinionKeys, st.volume, st.pitch);
                    st.dirty = false;
                }
                GUI.enabled = true;
            }
            if (!exists)
                EditorGUILayout.LabelField("   팩 없음: " + path, EditorStyles.miniLabel);
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.HelpBox("볼륨·피치·루프는 묶음마다 따로입니다. 듣는 중에 바꾸면 바로 반영되고, [저장] 또는 [선택]을 눌러야 게임에 들어갑니다.\n" +
            "선택하면 원본을 7.Sounds/SFX(미니언은 7.Sounds/SFX/Minion)로 복사해서 연결합니다 (팩은 git 제외). 미리 듣기도 게임과 같은 믹서(효과음 그룹)로 나옵니다.\n" +
            "미니언 칸은 미니언 데이터 에셋(AddressableResources/MinionData/Data)에 저장됩니다.", MessageType.None);
    }

    // 묶음 머리: 이름 + 지금 게임 소리 ▶ + 볼륨·피치·루프 + 저장
    void DrawTargetHeader(string title, Target target)
    {
        Setting st = Get(target);
        SFXData d = FindData(target);
        AudioClip clip = d != null ? d.audioClip : null;
        using (new EditorGUILayout.VerticalScope("box"))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{title} ({target.Label})", EditorStyles.boldLabel, GUILayout.MinWidth(180));
                EditorGUILayout.LabelField("지금: " + (clip != null ? clip.name : "(없음)"), EditorStyles.miniLabel, GUILayout.MinWidth(100));
                GUI.enabled = clip != null;
                if (GUILayout.Button("▶", GUILayout.Width(32)))
                    Play(clip, AssetDatabase.GetAssetPath(clip), target);
                GUI.enabled = true;
            }
            EditorGUI.BeginChangeCheck();
            st.volume = EditorGUILayout.Slider("볼륨", st.volume, 0f, 1f);
            st.pitch = EditorGUILayout.Slider("피치", st.pitch, 0.5f, 2f);
            st.loop = EditorGUILayout.Toggle("루프", st.loop);
            if (EditorGUI.EndChangeCheck())
            {
                st.dirty = true;
                if (playingId == target.Id && previewSource != null) // 듣는 중인 소리에 바로 반영
                {
                    previewSource.volume = st.volume;
                    previewSource.pitch = st.pitch;
                    previewSource.loop = st.loop;
                }
            }
            GUI.enabled = d != null && st.dirty;
            if (GUILayout.Button(st.dirty ? "볼륨·피치·루프 저장 *" : "볼륨·피치·루프 저장"))
            {
                Apply(target, null, st.volume, st.pitch, st.loop);
                if (!target.IsMinion && Current.shareMinionKeys != null)
                    ShareToMinions(Current.shareMinionKeys, st.volume, st.pitch);
                st.dirty = false;
            }
            GUI.enabled = true;
        }
    }

    // ---- 미리 듣기 (숨긴 AudioSource, 그 대상의 볼륨·피치·루프, 게임과 같은 효과음 믹서 그룹)
    void Play(AudioClip clip, string path, Target target)
    {
        if (clip == null)
            return;
        if (previewSource == null)
        {
            var go = EditorUtility.CreateGameObjectWithHideFlags("SoundPickerPreview", HideFlags.HideAndDontSave, typeof(AudioSource));
            previewSource = go.GetComponent<AudioSource>();
            previewSource.playOnAwake = false;
            previewSource.spatialBlend = 0f;
        }
        previewSource.outputAudioMixerGroup = FindSfxGroup();
        Setting st = Get(target);
        previewSource.Stop();
        previewSource.clip = clip;
        previewSource.volume = st.volume;
        previewSource.pitch = st.pitch;
        previewSource.loop = st.loop;
        previewSource.Play();
        playingPath = path;
        playingId = target.Id;
    }

    void Stop()
    {
        if (previewSource != null)
            previewSource.Stop();
        playingPath = null;
        playingId = null;
    }

    static UnityEngine.Audio.AudioMixerGroup FindSfxGroup()
    {
        FindData(SFXType.Click, out SoundManager sm);
        return sm != null ? new SerializedObject(sm).FindProperty("sfxGroup").objectReferenceValue as UnityEngine.Audio.AudioMixerGroup : null;
    }

    // ---- 게임에 연결 (창 밖에서도 부를 수 있게 static: unity CLI script run 등)
    public static void Choose(SFXType type, string srcPath, float volume, float pitch, bool? loop = null)
        => Choose(Target.Of(type), srcPath, volume, pitch, loop);

    // (2026-12-11) 미니언 칸: Choose(Target.Minion("Flame", MinionSfxKind.Attack), 원본, 볼륨, 피치, 루프)
    public static void Choose(Target target, string srcPath, float volume, float pitch, bool? loop = null)
    {
        string ext = Path.GetExtension(srcPath);
        string dst = target.FileBase + ext;
        Directory.CreateDirectory(Path.GetDirectoryName(dst));
        // 다른 확장자로 있던 같은 이름 소리는 지움 (같은 확장자는 덮어써서 guid 유지)
        foreach (string e in new[] { ".wav", ".ogg", ".mp3" })
            if (e != ext && File.Exists(target.FileBase + e))
                AssetDatabase.DeleteAsset(target.FileBase + e);
        File.Copy(srcPath, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(dst);
        if (clip == null)
        {
            Debug.LogWarning($"[SoundPicker] 복사한 소리를 못 읽음: {dst}");
            return;
        }
        Apply(target, clip, volume, pitch, loop);
        SetSourceLabel(dst, srcPath);
        Debug.Log($"[SoundPicker] {target.Label} = {Path.GetFileName(srcPath)} → {dst} (볼륨 {volume:0.00}, 피치 {pitch:0.00})");
    }

    // (2026-12-11) 다른 용도의 소리(클립)를 그대로 같이 씀 (볼륨·피치만 다르게)
    public static void ShareClip(SFXType type, SFXType from, float volume, float pitch)
    {
        SFXData src = FindData(from, out _);
        if (src == null || src.audioClip == null)
        {
            Debug.LogWarning($"[SoundPicker] {from}에 소리가 없음");
            return;
        }
        Apply(type, src.audioClip, volume, pitch);
        Debug.Log($"[SoundPicker] {type} = {from} 소리 (볼륨 {volume:0.00}, 피치 {pitch:0.00})");
    }

    // (2026-12-12) 공용 MinionAttack 소리를 미니언 기본 공격 칸에도 (공용 소리를 쓰던 미니언·빈 칸만, 따로 고른 소리는 그대로)
    public static void ShareToMinions(string[] keys, float volume, float pitch)
    {
        SFXData shared = FindData(SFXType.MinionAttack, out _);
        if (shared == null || shared.audioClip == null)
            return;
        var sharedPaths = new HashSet<string>(SHARED_ATTACK_FILES);
        var done = new List<string>();
        foreach (string key in keys)
        {
            var target = Target.Minion(key, MinionSfxKind.Attack);
            SFXData d = FindData(target);
            if (d == null)
                continue;
            if (d.audioClip != null && !sharedPaths.Contains(AssetDatabase.GetAssetPath(d.audioClip)))
                continue; // 따로 고른 소리
            Apply(target, shared.audioClip, volume, pitch);
            done.Add(key);
        }
        Debug.Log($"[SoundPicker] 기본 원거리 공격 = {shared.audioClip.name} → {string.Join(", ", done)}");
    }

    // clip = null이면 볼륨·피치만 (loop = null이면 그대로)
    public static void Apply(Target target, AudioClip clip, float volume, float pitch, bool? loop = null)
    {
        if (!target.IsMinion)
        {
            Apply(target.type, clip, volume, pitch, loop);
            return;
        }
        MinionData data = FindMinion(target.minionKey);
        if (data == null)
        {
            Debug.LogWarning($"[SoundPicker] 미니언 데이터 없음: {target.minionKey}");
            return;
        }
        var so = new SerializedObject(data);
        SerializedProperty item = so.FindProperty(target.Field);
        if (item == null)
        {
            Debug.LogWarning($"[SoundPicker] {target.minionKey}에 {target.Field} 칸 없음");
            return;
        }
        if (clip != null)
            item.FindPropertyRelative("audioClip").objectReferenceValue = clip;
        item.FindPropertyRelative("volume").floatValue = volume;
        item.FindPropertyRelative("pitch").floatValue = pitch;
        if (loop.HasValue)
            item.FindPropertyRelative("loop").boolValue = loop.Value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }

    public static void Apply(SFXType type, AudioClip clip, float volume, float pitch, bool? loop = null)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(SOUND_MANAGER_PREFAB);
        try
        {
            var sm = root.GetComponent<SoundManager>();
            var so = new SerializedObject(sm);
            SerializedProperty arr = so.FindProperty("sfxDatas");
            SerializedProperty item = null;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("sfxType").intValue == (int)type)
                {
                    item = e;
                    break;
                }
            }
            if (item == null)
            {
                arr.InsertArrayElementAtIndex(arr.arraySize);
                item = arr.GetArrayElementAtIndex(arr.arraySize - 1);
                item.FindPropertyRelative("name").stringValue = type.ToString();
                item.FindPropertyRelative("sfxType").intValue = (int)type;
                item.FindPropertyRelative("pitchRandom").floatValue = 0f;
                item.FindPropertyRelative("minInterval").floatValue = 0f;
                item.FindPropertyRelative("loop").boolValue = false;
            }
            if (clip != null)
                item.FindPropertyRelative("audioClip").objectReferenceValue = clip;
            item.FindPropertyRelative("volume").floatValue = volume;
            item.FindPropertyRelative("pitch").floatValue = pitch;
            if (loop.HasValue)
                item.FindPropertyRelative("loop").boolValue = loop.Value;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, SOUND_MANAGER_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    static SFXData FindData(Target target)
    {
        if (!target.IsMinion)
            return FindData(target.type, out _);
        MinionData data = FindMinion(target.minionKey);
        if (data == null)
            return null;
        switch (target.kind)
        {
            case MinionSfxKind.Attack: return data.attackSfx;
            case MinionSfxKind.EvolvedAttack: return data.evolvedAttackSfx;
            case MinionSfxKind.Skill: return data.skillSfx;
            default: return data.evolutionSkillSfx;
        }
    }

    const string MINION_DATA_DIR = "Assets/AddressableResources/MinionData/Data";
    static readonly Dictionary<string, MinionData> minionCache = new Dictionary<string, MinionData>();

    static MinionData FindMinion(string key)
    {
        if (minionCache.TryGetValue(key, out MinionData cached) && cached != null)
            return cached;
        foreach (string guid in AssetDatabase.FindAssets("t:MinionData", new[] { MINION_DATA_DIR }))
        {
            var d = AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(guid));
            if (d != null && d.key == key)
            {
                minionCache[key] = d;
                return d;
            }
        }
        return null;
    }

    static SFXData FindData(SFXType type, out SoundManager sm)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(SOUND_MANAGER_PREFAB);
        sm = go != null ? go.GetComponent<SoundManager>() : null;
        if (sm == null)
            return null;
        var so = new SerializedObject(sm);
        SerializedProperty arr = so.FindProperty("sfxDatas");
        for (int i = 0; i < arr.arraySize; i++)
        {
            var e = arr.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("sfxType").intValue != (int)type)
                continue;
            return new SFXData
            {
                sfxType = type,
                audioClip = e.FindPropertyRelative("audioClip").objectReferenceValue as AudioClip,
                volume = e.FindPropertyRelative("volume").floatValue,
                pitch = e.FindPropertyRelative("pitch").floatValue,
                loop = e.FindPropertyRelative("loop").boolValue,
            };
        }
        return null;
    }

    // 어떤 원본에서 복사했는지 (★ 표시용) = 복사본 에셋 userData에 원본 경로 저장
    static void SetSourceLabel(string dst, string srcPath)
    {
        var importer = AssetImporter.GetAtPath(dst);
        if (importer == null)
            return;
        importer.userData = srcPath;
        importer.SaveAndReimport();
    }

    static bool IsSameSource(AudioClip clip, string srcPath)
    {
        var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
        return importer != null && importer.userData == srcPath;
    }
}
