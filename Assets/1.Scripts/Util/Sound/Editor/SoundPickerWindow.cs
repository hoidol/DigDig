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
        // (2026-12-11 사용자) 레인저 스킬 소리: 1~7 = 1단계 화살비(루프 켜면 화살비 동안 계속, 끄면 피해 들어갈 때마다 1초), 8~13 = 2단계 매의 눈(켤 때)
        new Slot
        {
            title = "레인저 스킬 (1~7 스킬1 화살비 · 8~13 스킬2 매의 눈)",
            type = SFXType.RangerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 화살비 (루프 = 내내 / 아니면 1초마다)", type = SFXType.RangerSkill1, from = 0, to = 6 },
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
            title = "네크로맨서 스킬 (1~7 스킬1 망령 · 8~14 스킬2 저주)",
            type = SFXType.NecromancerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 망령 소환 (루프 = 도는 동안 / 아니면 소환할 때)", type = SFXType.NecromancerSkill1, from = 0, to = 6 },
                new Group { title = "스킬 2 · 저주 (걸 때)", type = SFXType.NecromancerSkill2, from = 7, to = 13 },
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
        new Slot
        {
            title = "건슬링어 스킬 (1~5 스킬1 · 6~10 스킬2)",
            type = SFXType.GunslingerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 짜릿한 속사 (속사 중 사격마다)", type = SFXType.GunslingerSkill1, from = 0, to = 4 },
                new Group { title = "스킬 2 · 난사 (타격 0.3초마다)", type = SFXType.GunslingerSkill2, from = 5, to = 9 },
            },
            candidates = new[]
            {
                ("공이 당기기 빠르게 (0.4초)", U + "WEAPONS/Firearms/Handling/HANDLING_B_FS92_9mm_Manually_Cock_Hammer_Fast_mono.wav"),
                ("장전 철컥 (0.6초)", U + "WEAPONS/Firearms/Handling/HANDLING_B_FS92_9mm_Cocking_Motion_Chamber_Round_Safety_On_Full_Magazine_mono.wav"),
                ("샷건 장전 (0.5초)", U + "WEAPONS/Firearms/Reloading/RELOAD_Shotgun_01_mono.wav"),
                ("두 발 연사 (0.3초)", U + "WEAPONS/Firearms/Fire_Real_Time_Strategy_RTS/FIREARM_RTS_Machine_Gun_Model_01_Fire_Burst_800RPM_2x_mono.wav"),
                ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
                ("세 발 연사 A (0.5초)", U + "WEAPONS/Firearms/Fire_Real_Time_Strategy_RTS/FIREARM_RTS_Machine_Gun_Model_01_Fire_Burst_800RPM_3x_mono.wav"),
                ("세 발 연사 B (0.3초)", U + "WEAPONS/Firearms/Fire_Real_Time_Strategy_RTS/FIREARM_RTS_Machine_Gun_Model_04_Fire_Burst_920RPM_3x_mono.wav"),
                ("여섯 발 연사 (0.5초)", U + "WEAPONS/Firearms/Fire_Real_Time_Strategy_RTS/FIREARM_RTS_Machine_Gun_Model_06_Fire_Burst_1000RPM_6x_mono.wav"),
                ("한 발 탕 (0.5초)", U + "WEAPONS/Firearms/Fire_Real_Time_Strategy_RTS/FIREARM_RTS_Machine_Gun_Model_02_Fire_Single_RR1_mono.wav"),
                ("소총 한 발 울림 (2.0초)", U + "WEAPONS/Firearms/Shooting/FIREARM_Assault_Rifle_Shoot_01_RR1.wav"),
            },
        },
        // (2026-12-11 사용자) 드래곤 슬레이어 스킬 소리
        new Slot
        {
            title = "드래곤 슬레이어 스킬 (1~6 스킬1 · 7~11 스킬2)",
            type = SFXType.DragonSlayerSkill1,
            groups = new[]
            {
                new Group { title = "스킬 1 · 비검 (루프 = 도는 동안 / 아니면 쓸 때)", type = SFXType.DragonSlayerSkill1, from = 0, to = 5 },
                new Group { title = "스킬 2 · 드래곤 슬래시 (휘두를 때)", type = SFXType.DragonSlayerSkill2, from = 6, to = 10 },
            },
            candidates = new[]
            {
                ("금속 겹겹이 휘감기 (2.3초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Metallic_Layers_Whoosh_mono.wav"),
                ("칼날 베는 소리 - 루프용 (3.1초)", U + "HAZARDS_TRAPS/HAZARD_Blade_Cut_01_loop_mono.wav"),
                ("칼날 미끄러지는 쇳소리 (1.4초)", U + "WEAPONS/Melee/Swords/SWORD_Blade_Slide_02_mono.wav"),
                ("날카로운 칼바람 (0.4초)", U + "WHOOSHES/Air/WHOOSH_Air_Blade_RR2_mono.wav"),
                ("유령 쇳소리 휘잉 (1.0초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Ghost_Metallic_Whoosh_Subtle_mono.wav"),
                ("넓고 빠른 휙 - 루프용 (0.2초)", U + "WHOOSHES/Classic/WHOOSH_Wide_Fast_mono.wav"),
                ("묵직한 대검 내려침 (1.0초)", U + "WEAPONS/Melee/Swords/SWORD_Swing_Hit_Solid_Metal_Deep_mono.wav"),
                ("휘둘러 칼 강타 (1.5초)", U + "WEAPONS/Melee/Swords/SWORD_Whoosh_Hit_Sword_Hard_RR1_mono.wav"),
                ("불꽃 휘두름 (0.8초)", U + "MAGIC_SPELLS/MAGIC_SPELL_Flame_02_mono.wav"),
                ("RPG 베기 (1.3초)", RPG + "10_Battle_SFX/22_Slash_04.wav"),
                ("RPG 불 폭발 (2.0초)", RPG + "8_Atk_Magic_SFX/04_Fire_explosion_04_medium.wav"),
            },
        },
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
    static readonly (string, string)[] P_ORBIT_EVO =
    {
        ("밝은 작은 폭발", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Bright_mono.wav"),
        ("밝은 보호막 웅웅 - 루프용", U + "FORCE_FIELDS/FORCE_FIELD_Bright_01_loop_mono.wav"),
        ("퐁 폭발", U + "EXPLOSIONS/Subtle/EXPLOSION_Subtle_Poof_01_mono.wav"),
        ("타악 메아리", U + "MAGIC_SPELLS/MAGIC_SPELL_Percussive_Echo_Fade_Out_mono.wav"),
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
        ("지금 소리 (BerserkerHit)", S + "BerserkerHit.wav"),
        ("RPG 할퀴기", RPG + "10_Battle_SFX/03_Claw_03.wav"),
        ("주먹 퍽", U + "ACTIONS/ACTION_Punch_01_RR1_mono.wav"),
        ("칼로 베기", U + "GORE_SPLATS/GORE_Blade_Chop_mono.wav"),
        ("RPG 살 타격", RPG + "10_Battle_SFX/15_Impact_flesh_02.wav"),
    };
    static readonly (string, string)[] P_CLAW_SKILL =
    {
        ("지금 소리 (BerserkerHit)", S + "BerserkerHit.wav"),
        ("RPG 할퀴기", RPG + "10_Battle_SFX/03_Claw_03.wav"),
        ("RPG 물기", RPG + "10_Battle_SFX/08_Bite_04.wav"),
        ("RPG 살 베임", RPG + "10_Battle_SFX/77_flesh_02.wav"),
        ("RPG 공격 버프", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
    };
    static readonly (string, string)[] P_CLAW_EVO =
    {
        ("칼날 베는 소리 - 루프용", U + "HAZARDS_TRAPS/HAZARD_Blade_Cut_01_loop_mono.wav"),
        ("RPG 할퀴기", RPG + "10_Battle_SFX/03_Claw_03.wav"),
        ("지금 소리 (BerserkerHit)", S + "BerserkerHit.wav"),
        ("RPG 살 베임", RPG + "10_Battle_SFX/77_flesh_02.wav"),
    };
    static readonly (string, string)[] P_MORTAR_SHOT =
    {
        ("지금 소리 (MortarFire)", S + "MortarFire.wav"),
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
    static readonly (string, string)[] P_SPEED_SKILL =
    {
        ("RPG 속도 업", RPG + "8_Buffs_Heals_SFX/48_Speed_up_02.wav"),
        ("짧은 힘 모으기", U + "MAGIC_SPELLS/MAGIC_SPELL_Power_mono.wav"),
        ("RPG 공격 버프", RPG + "8_Buffs_Heals_SFX/16_Atk_buff_04.wav"),
        ("만화 달리기", U + "CARTOON/CARTOON_Run_01_mono.wav"),
        ("오버드라이브 터짐", U + "MAGIC_SPELLS/MAGIC_SPELL_Overdrive_mono.wav"),
    };
    static readonly (string, string)[] P_JACKPOT_EVO =
    {
        ("칩 쏟아짐", U + "CARDS/POKER_CHIP_Chips_02_mono.wav"),
        ("카드 계속 돌리기 - 루프용", U + "CARDS/CARDS_Deal_02_loop_mono.wav"),
        ("올라가는 종소리", U + "MAGIC_SPELLS/MAGIC_SPELL_Attacking_Climbing_Bells_mono.wav"),
        ("밝은 승리 멜로디", U + "MUSIC_EFFECTS/MUSIC_EFFECT_Platform_Positive_01_stereo.wav"),
        ("RPG 사고팔기 (동전)", RPG + "10_UI_Menu_SFX/079_Buy_sell_01.wav"),
    };

    // 미니언 칸 하나 = 묶음 기본 공격 · 진화 공격(같은 후보) · 기본 스킬 · 진화 스킬 (후보가 null이면 그 묶음 없음)
    static Slot MinionSlot(string key, string name, string evoName, (string, string)[] attack,
        string skillDesc, (string, string)[] skill, string evoSkillDesc, (string, string)[] evoSkill)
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
        Add($"진화 공격 · {evoName} (비면 기본 공격)", MinionSfxKind.EvolvedAttack, attack);
        Add($"기본 스킬 · {skillDesc}", MinionSfxKind.Skill, skill);
        Add($"진화 스킬 · {evoSkillDesc} (루프 = 스킬 도는 동안 / 아니면 발동할 때)", MinionSfxKind.EvolutionSkill, evoSkill);
        return new Slot { title = $"미니언 · {name} → {evoName} ({key})", type = SFXType.MinionAttack, minionKey = key, candidates = cands.ToArray(), groups = groups.ToArray() };
    }

    static readonly Slot[] MINION_SLOTS =
    {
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
        MinionSlot("Random", "뭉치", "잭팟", P_RANDOM_SHOT, "공격 속도 증가", P_SPEED_SKILL, "부채꼴 탄", P_JACKPOT_EVO),
        MinionSlot("Ice", "예티", "빅예티", P_ICE_SHOT, "빙결", P_ICE_SKILL, "큰 눈덩이 굴러감", P_ICE_EVO),
        MinionSlot("Lightning", "플래시", "노바", P_ELEC_SHOT, null, null, null, null),
        MinionSlot("Orbit", "오빗", "이클립스", P_ORBIT_SHOT, null, null, "닿은 곳 범위 피해", P_ORBIT_EVO),
        MinionSlot("Iron", "레이", "글린트", P_BEAM_SHOT, null, null, null, null),
        MinionSlot("Bounce", "플릭", "페블", P_BOUNCE_SHOT, null, null, "스플래시 + 공속", P_BOUNCE_EVO),
        MinionSlot("Pierce", "피어", "랜스", P_PIERCE_SHOT, null, null, "관통 출혈탄", P_PIERCE_EVO),
        MinionSlot("Thunder", "크랙", "아크", P_ELEC_SHOT, "번개 스턴", P_THUNDER_SKILL, "번개 구름", P_THUNDER_EVO),
        MinionSlot("Mine", "트립", "폴아웃", P_MINE_SHOT, null, null, "폭탄 굴러감", P_MINE_EVO),
        MinionSlot("Berserker", "테어", "피스트", P_CLAW_SHOT, "출혈 광분", P_CLAW_SKILL, "초당 할퀴기", P_CLAW_EVO),
        MinionSlot("Mortar", "로브", "시즈", P_MORTAR_SHOT, null, null, "폭격", P_MORTAR_EVO),
        MinionSlot("Tory", "스냅", "플링", P_VINE_SHOT, null, null, "덩굴 속박", P_VINE_EVO),
    };

    // ===== (2026-12-11 사용자) 게임 진행·알림 소리 (고르기 전엔 무음, 면역 쉴드는 PowerUp · 경험치는 Click)
    const string RC = "Assets/SoundPackage/Cartoon Game Sound 2.0/";
    const string CGS = "Assets/SoundPackage/Casual Game Sounds U6/CasualGameSounds/";
    static Slot Single(string title, SFXType type, params (string, string)[] cands)
        => new Slot { title = title, type = type, candidates = cands };

    static readonly Slot[] GAME_SLOTS =
    {
        Single("진행 · 슬라임 피해 (적이 끝에 닿음 등)", SFXType.SlimeHurt,
            ("레트로 맞음 (0.3초)", U + "RETRO_LOFI/RETRO_Impact_01_mono.wav"),
            ("레트로 퍽 짧게 (0.1초)", U + "RETRO_LOFI/RETRO_Bump_02_mono.wav"),
            ("RPG 맞음 (0.7초)", RPG + "12_Player_Movement_SFX/61_Hit_03.wav"),
            ("RPG 살 타격 (0.7초)", RPG + "10_Battle_SFX/15_Impact_flesh_02.wav"),
            ("만화 꽥 (0.5초)", U + "CARTOON/CARTOON_Squeek_01_mono.wav"),
            ("슬라임 꿀렁 A (1.9초)", U + "ALIENS/ALIEN_Slime_Communication_04_mono.wav"),
            ("슬라임 꿀렁 B (2.0초)", U + "ALIENS/ALIEN_Slime_Communication_08_mono.wav"),
            ("에너지 충돌 (2.0초)", U + "IMPACTS/Energy/IMPACT_Energy_Solid_03_mono.wav")),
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
        Single("진행 · wave 시작 호른 (둥둥둥 다음)", SFXType.WaveStartHorn,
            ("금관 밝은 연주 01 (2.1초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_01_stereo.wav"),
            ("금관 밝은 연주 03 (1.7초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_03_stereo.wav"),
            ("금관 밝은 연주 04 (1.7초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_04_stereo.wav"),
            ("금관 밝은 연주 06 (1.8초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_06_stereo.wav"),
            ("금관 밝은 연주 08 (1.9초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_08_stereo.wav"),
            ("금관 밝은 연주 10 (2.5초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_10_stereo.wav"),
            ("금관 밝은 연주 15 (3.5초)", U + "MUSIC_EFFECTS/Solo_Orchestral_Brass/MUSIC_EFFECT_Orchestral_Brass_Positive_15_stereo.wav"),
            ("금관 한 번 빵 (1.0초)", U + "PUZZLES/PUZZLE_Success_Brass_Stab_Wet_stereo.wav"),
            ("금관 팡파레 (1.2초)", U + "PUZZLES/PUZZLE_Success_Brass_Fanfare_Wet_stereo.wav"),
            ("뱃고동 끝부분 (4.2초)", U + "ALARMS/Foghorn/ALARM_Foghorn_end_stereo.wav"),
            ("코끼리 나팔 (1.3초)", U + "ANIMALS/ANIMAL_Elephant_Trunk_Trumpet_10_mono.wav"),
            ("코끼리 나팔 길게 (2.3초)", U + "ANIMALS/ANIMAL_Elephant_Trunk_Trumpet_11_mono.wav"),
            ("장난감 나팔 한 번 (0.3초)", U + "TOYS/TOY_Hand_Horn_Single_01_mono.wav")),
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
        Single("로비 · 빗소리 (루프 켜고 저장)", SFXType.RainLoop,
            ("비 약하게 (4.7초)", U + "ELEMENTS/Water/Rain/RAIN_Suburban_Light_loop_stereo.wav"),
            ("비 보통 A (5.8초)", U + "ELEMENTS/Water/Rain/RAIN_Moderate_5sec_loop_stereo.wav"),
            ("비 보통 B (5.6초)", U + "ELEMENTS/Water/Rain/RAIN_Suburban_Medium_loop_stereo.wav"),
            ("비 (10.6초)", U + "ELEMENTS/Water/Rain/RAIN_Loop_01_loop_stereo.wav"),
            ("쇠 지붕 위 빗소리 (8.8초)", U + "ELEMENTS/Water/Rain/RAIN_Summer_Under_Metal_Roof_8sec_loop_stereo.wav"),
            ("여름 폭우 (7.8초)", U + "ELEMENTS/Water/Rain/RAIN_Summer_Heavy_loop_stereo.wav"),
            ("폭우 (11.5초)", U + "ELEMENTS/Water/Rain/RAIN_Heavy_loop_stereo.wav")),
        Single("UI · 튜토리얼 다음 단계", SFXType.TutorialNext,
            ("삑 부드럽게 (0.1초)", U + "USER_INTERFACES/Beeps/UI_Beep_Single_Clean_Smoth_stereo.wav"),
            ("알림 딸깍 (0.4초)", U + "NOTIFICATIONS/NOTIFICATION_Click_03_mono.wav"),
            ("디지털 알림 (0.4초)", U + "NOTIFICATIONS/NOTIFICATION_Digital_02_mono.wav"),
            ("유리 알림 (0.5초)", U + "NOTIFICATIONS/NOTIFICATION_Glass_01_mono.wav"),
            ("깔끔한 삑삑 등장 (1.1초)", U + "USER_INTERFACES/Appear_Disappear/UI_Animate_Clean_Beeps_Appear_stereo.wav"),
            ("RPG 확인 (1.3초)", RPG + "10_UI_Menu_SFX/013_Confirm_03.wav"),
            ("RPG 메뉴 넘김 (1.3초)", RPG + "10_UI_Menu_SFX/001_Hover_01.wav")),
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
