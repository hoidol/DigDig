using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using System.Linq;

// 사운드 파일은 프리팹(Resources/Init/SoundManager)의 sfxDatas / bgmDatas 칸에 드래그해서 넣는다.
// 칸은 enum 순서대로 자동으로 하나씩 만들어진다(OnValidate). 클립이 비어 있는 종류는 재생해도 소리 없음.
public class SoundManager : MonoSingleton<SoundManager>
{
    const int SFX_SOURCE_COUNT = 30;

    [SerializeField] SFXData[] sfxDatas;
    [SerializeField] BGMData[] bgmDatas;

    [SerializeField] AudioMixer audioMixer;
    [SerializeField] AudioMixerGroup sfxGroup;
    [SerializeField] AudioMixerGroup bgmGroup;

    AudioSource[] audioSources;
    AudioSource bgmSource;
    BGMType? currentBGM;
    BGMType? pendingBGM; // Start 전에 PlayBGM이 불린 것

    readonly Dictionary<SFXType, SFXData> sfxDic = new Dictionary<SFXType, SFXData>();
    readonly Dictionary<AudioClip, float> lastPlayTimes = new Dictionary<AudioClip, float>();

    // (2026-12-11 사용자) 즉시 나와야 하는 소리가 살짝 늦게 들리던 것: 파일 앞 무음(최대 0.27초)을 재생할 때 건너뜀 (파일은 그대로)
    //   클립마다 처음 한 번 GetData로 소리가 시작되는 샘플을 찾아 둠(LEAD_THRESHOLD 넘는 첫 샘플 - LEAD_BACKOFF), SFXData.keepLeadSilence면 안 건너뜀
    //   + ProjectSettings 오디오 DSP 버퍼 1024 → 256 (Best latency) · 효과음 Preload Audio Data 켬
    const float LEAD_THRESHOLD = 0.02f;
    const float LEAD_BACKOFF = 0.003f;
    const float LEAD_MAX = 0.5f;
    readonly Dictionary<AudioClip, int> leadSamples = new Dictionary<AudioClip, int>();

    void Start()
    {
        bool mute = PlayerPrefs.GetInt("Mute", 0) == 1; // 1이면 음소거 0이면 아
        SetMute(mute);

        AudioVolumeUtil.ApplyAllFromPlayerPrefs(audioMixer);

        if (sfxDatas != null)
            foreach (var data in sfxDatas)
                if (data != null && !sfxDic.ContainsKey(data.sfxType))
                    sfxDic.Add(data.sfxType, data);

        audioSources = new AudioSource[SFX_SOURCE_COUNT];
        for (int i = 0; i < SFX_SOURCE_COUNT; i++)
        {
            audioSources[i] = gameObject.AddComponent<AudioSource>();
            audioSources[i].playOnAwake = false;
            audioSources[i].outputAudioMixerGroup = sfxGroup;
        }

        if (sfxDatas != null) // 앞 무음 위치를 미리 계산 (첫 재생 때 끊김 방지)
            foreach (var data in sfxDatas)
                if (data != null && data.audioClip != null && !data.loop && !data.keepLeadSilence)
                    GetLeadSamples(data.audioClip);

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
        bgmSource.outputAudioMixerGroup = bgmGroup;

        // (2026-12-13) 첫 씬(Title)에서 Start 전에 PlayBGM이 불렸으면 지금 재생
        if (pendingBGM.HasValue)
        {
            BGMType pending = pendingBGM.Value;
            pendingBGM = null;
            PlayBGM(pending);
        }
        // PlayBGM(BGMType.Lobby);
    }

    // 저장된 볼륨·음소거 설정을 믹서에 다시 적용 (설정 창에서 바꿨을 때)
    public void ApplyVolumes()
    {
        AudioVolumeUtil.ApplyAllFromPlayerPrefs(audioMixer);
    }

    // 게임 코드에서 부르는 곳: SoundManager.Play(SFXType.X) (SoundManager가 없으면 무시)
    public static void Play(SFXType type)
    {
        SoundManager manager = Instance;
        if (manager != null)
            manager.PlaySound(type);
    }

    // (2026-12-12) 볼륨을 이번 재생만 직접 정하고(Sound Picker 볼륨 대신) 높낮이를 ±pitchRandom 더 흔듦 (화살비처럼 자주 반복되는 소리)
    public static void Play(SFXType type, float volume, float pitchRandom)
    {
        SoundManager manager = Instance;
        if (manager != null && manager.sfxDic.TryGetValue(type, out SFXData data))
            manager.Play(data, volume, pitchRandom);
    }

    // (2026-12-12) 그 종류 칸의 볼륨 (없으면 0) → 쓰는 쪽이 볼륨만 조금 바꿔 재생할 때 Play(type, GetVolume(type) + n, 0)
    public static float GetVolume(SFXType type)
    {
        SoundManager manager = Instance;
        return manager != null && manager.sfxDic.TryGetValue(type, out SFXData d) && d != null ? d.volume : 0f;
    }

    // (2026-12-11) 그 종류에 클립이 연결돼 있는지 (비어 있으면 대신 다른 소리를 낼 때)
    public static bool HasClip(SFXType type)
    {
        SoundManager manager = Instance;
        return manager != null && manager.sfxDic.TryGetValue(type, out SFXData d) && d != null && d.audioClip != null;
    }

    // (2026-12-11) 그 종류가 루프 소리인지 (Sound Picker 루프 칸) → 쓰는 쪽이 SetLoop로 켜고 끌지, 한 번씩 Play할지 고를 때
    public static bool IsLoop(SFXType type)
    {
        SoundManager manager = Instance;
        return manager != null && manager.sfxDic.TryGetValue(type, out SFXData d) && d != null && d.loop;
    }

    // 루프 소리(지옥불·레이저)를 켜는 쪽(owner)이 여럿일 때: 첫 owner가 켜면 재생, 마지막 owner가 끄면 정지
    // owner는 꺼질 때(OnDisable 등) 반드시 on = false로 다시 부른다
    readonly Dictionary<SFXType, HashSet<Object>> loopOwners = new Dictionary<SFXType, HashSet<Object>>();
    public static void SetLoop(SFXType type, Object owner, bool on)
    {
        SoundManager manager = Instance;
        if (manager != null && owner != null)
            manager.SetLoopSound(type, owner, on);
    }

    void SetLoopSound(SFXType type, Object owner, bool on)
    {
        if (!loopOwners.TryGetValue(type, out HashSet<Object> owners))
            loopOwners[type] = owners = new HashSet<Object>();
        owners.RemoveWhere(e => e == null); // 꺼지지 않고 삭제된 owner 정리
        int prevCount = owners.Count;
        if (on) owners.Add(owner);
        else owners.Remove(owner);

        if (prevCount == 0 && owners.Count > 0)
            PlaySound(type);
        else if (prevCount > 0 && owners.Count == 0)
            StopSound(type);
    }

    // (2026-12-11) 개별 데이터(미니언 소리 등) 재생. 클립이 없으면 false
    public static bool PlayData(SFXData data)
    {
        SoundManager manager = Instance;
        if (manager == null || data == null || data.audioClip == null)
            return false;
        manager.Play(data);
        return true;
    }

    // (2026-12-11) 개별 데이터 루프 (같은 클립을 켠 owner가 여럿이면 첫 owner가 켜면 재생, 마지막 owner가 끄면 정지)
    readonly Dictionary<AudioClip, HashSet<Object>> clipLoopOwners = new Dictionary<AudioClip, HashSet<Object>>();
    public static void SetLoopData(SFXData data, Object owner, bool on)
    {
        SoundManager manager = Instance;
        if (manager == null || owner == null || data == null || data.audioClip == null)
            return;
        if (!manager.clipLoopOwners.TryGetValue(data.audioClip, out HashSet<Object> owners))
            manager.clipLoopOwners[data.audioClip] = owners = new HashSet<Object>();
        owners.RemoveWhere(e => e == null);
        int prevCount = owners.Count;
        if (on) owners.Add(owner);
        else owners.Remove(owner);
        if (prevCount == 0 && owners.Count > 0)
            manager.Play(data);
        else if (prevCount > 0 && owners.Count == 0 && manager.audioSources != null)
            foreach (var source in manager.audioSources)
                if (source.isPlaying && source.clip == data.audioClip)
                    source.Stop();
    }

    //사운드 실행하기
    public void PlaySound(SFXType _sType)
    {
        if (sfxDic.TryGetValue(_sType, out SFXData sFXData))
            Play(sFXData);
    }

    // 개별 데이터(미니언 공격 소리 등)를 재생. 클립이 없으면 공통 소리(fallback)
    public void PlaySound(SFXData sFXData, SFXType fallback)
    {
        if (sFXData != null && sFXData.audioClip != null)
            Play(sFXData);
        else
            PlaySound(fallback);
    }

    void Play(SFXData sFXData) => Play(sFXData, -1f, 0f);

    // volume < 0 = 데이터 볼륨, extraPitchRandom = 데이터 높낮이 흔들림에 더함
    void Play(SFXData sFXData, float volume, float extraPitchRandom)
    {
        if (audioSources == null || sFXData == null || sFXData.audioClip == null)
            return;

        // 자주 나오는 소리(적중·코인 등)가 한꺼번에 겹치지 않게 최소 간격 (같은 클립 기준)
        if (sFXData.minInterval > 0)
        {
            if (lastPlayTimes.TryGetValue(sFXData.audioClip, out float last) && Time.unscaledTime - last < sFXData.minInterval)
                return;
            lastPlayTimes[sFXData.audioClip] = Time.unscaledTime;
        }

        AudioSource _aSource = GetAudioSource();

        _aSource.clip = sFXData.audioClip;
        _aSource.volume = Mathf.Clamp01((volume >= 0f ? volume : sFXData.volume) + (sFXData.volumeRandom > 0f ? Random.Range(-sFXData.volumeRandom, sFXData.volumeRandom) : 0f)); // (2026-12-12) volumeRandom
        float pitchRandom = sFXData.pitchRandom + Mathf.Max(0f, extraPitchRandom);
        _aSource.pitch = sFXData.pitch + Random.Range(-pitchRandom, pitchRandom);
        _aSource.loop = sFXData.loop;
        _aSource.timeSamples = sFXData.loop || sFXData.keepLeadSilence ? 0 : GetLeadSamples(sFXData.audioClip);

        _aSource.Play();
    }

    // 소리가 처음 시작되는 샘플 위치 (못 읽으면 0)
    int GetLeadSamples(AudioClip clip)
    {
        if (leadSamples.TryGetValue(clip, out int lead))
            return lead;
        lead = 0;
        if (clip.loadType != AudioClipLoadType.Streaming && clip.LoadAudioData() && clip.channels > 0)
        {
            int ch = clip.channels;
            int frames = Mathf.Min(clip.samples, Mathf.CeilToInt(clip.frequency * LEAD_MAX));
            var buf = new float[frames * ch];
            if (frames > 0 && clip.GetData(buf, 0))
            {
                for (int i = 0; i < buf.Length; i++)
                    if (Mathf.Abs(buf[i]) > LEAD_THRESHOLD)
                    {
                        lead = Mathf.Max(0, i / ch - Mathf.RoundToInt(clip.frequency * LEAD_BACKOFF));
                        break;
                    }
                if (lead >= frames - 1)
                    lead = 0;
            }
        }
        leadSamples[clip] = lead;
        return lead;
    }

    // loop 소리(지옥불·레이저 등)를 끌 때
    public void StopSound(SFXType _sType)
    {
        if (audioSources == null || !sfxDic.TryGetValue(_sType, out SFXData sFXData) || sFXData.audioClip == null)
            return;
        foreach (var source in audioSources)
            if (source.isPlaying && source.clip == sFXData.audioClip)
                source.Stop();
    }

    public void PlayBGM(BGMType bGMType)
    {
        if (bgmSource == null)
        {
            pendingBGM = bGMType; // 아직 Start 전 → Start에서 재생
            return;
        }
        if (currentBGM == bGMType && bgmSource.isPlaying)
            return;

        BGMData data = bgmDatas?.FirstOrDefault(e => e != null && e.bgmType == bGMType);
        currentBGM = bGMType;
        bgmSource.Stop();
        if (data == null || data.audioClip == null)
            return;

        bgmSource.clip = data.audioClip;
        bgmSource.volume = data.volume;
        bgmSource.loop = data.loop;
        bgmSource.Play();
    }

    public void StopBGM()
    {
        currentBGM = null;
        pendingBGM = null;
        if (bgmSource != null)
            bgmSource.Stop();
    }

    public void SetMute(bool b)
    {
        if (b)
        {
            PlayerPrefs.SetInt("Mute", 1); // 1이면 음소거 0이면 아
            AudioListener.volume = 0;
        }
        else
        {
            PlayerPrefs.SetInt("Mute", 0); // 소리켜기
            AudioListener.volume = 1;
        }
    }

    //사용하지 않은 AudioSource 컴포넌트 가져오기 (모두 사용 중이면 가장 많이 진행된 것)
    AudioSource GetAudioSource()
    {
        for (int i = 0; i < audioSources.Length; i++)
        {
            if (audioSources[i].isPlaying)
                continue;
            return audioSources[i];
        }

        AudioSource oldest = audioSources.Where(e => !e.loop).OrderByDescending(e => e.clip == null ? 1f : e.time / e.clip.length).FirstOrDefault();
        return oldest != null ? oldest : audioSources[0];
    }

#if UNITY_EDITOR
    // enum 종류마다 칸 하나씩, enum 순서대로 맞춘다 (이미 넣은 클립·값은 유지)
    void OnValidate()
    {
        sfxDatas = SyncSlots(sfxDatas, e => e.sfxType, t => new SFXData { sfxType = t }, (d, n) => d.name = n);
        bgmDatas = SyncSlots(bgmDatas, e => e.bgmType, t => new BGMData { bgmType = t }, (d, n) => d.name = n);
    }

    static TData[] SyncSlots<TEnum, TData>(TData[] datas, System.Func<TData, TEnum> getType, System.Func<TEnum, TData> create, System.Action<TData, string> setName)
        where TEnum : System.Enum where TData : class
    {
        var exist = new Dictionary<TEnum, TData>();
        if (datas != null)
            foreach (var d in datas)
                if (d != null && !exist.ContainsKey(getType(d)))
                    exist.Add(getType(d), d);

        var result = new List<TData>();
        foreach (TEnum type in System.Enum.GetValues(typeof(TEnum)))
        {
            if (!exist.TryGetValue(type, out TData data))
                data = create(type);
            setName(data, type.ToString());
            result.Add(data);
        }
        return result.ToArray();
    }
#endif
}

// 저장(직렬화)은 번호로 되므로 새 종류는 맨 뒤에만 추가한다.
// 클립이 있는 종류만 둔다 (2026-11-17 클립 없는 종류 정리)
public enum SFXType
{
    Click,

    // UI 공통
    TabChange, PopupOpen, Fail_NotEnough,

    // 인게임 핵심 루프
    MinionSpawnButton, MinionAppear, DragDrop, MinionSwap, MinionMerge,
    CoinGet, DiceCoinGet,

    // 확률·강화
    DrawItemRoll, DrawItemSuccess, ItemInstall, ItemSell,
    TileItemUpgradeSuccess, TileItemUpgradeFail, Reinforce, Evolve,

    // 전투 공통
    MinionAttack, // 미니언 공통 공격 소리 (MinionData.attackSfx에 클립이 없을 때)
    EnemyDead, BossDead,

    // 미니언 스킬
    Thunder, LightningChain, FlameSkill, OrbitHit,
    MineInstall, MineExplosion, MortarFire, MortarExplosion, InfernoLoop, BeamLoop,
    BerserkerHit, HunterSnipe, StigmaSkill, PowerUp,
    JokerCardDraw, DarknessTransform, GrowUp, SacrificeMerge,

    // wave / 진행
    BossAppear, NextWaveButton, AuthorityTrigger, TimeStop,
    Dead, Resurrection, RewardGet, RewardDouble,

    // 로비
    ChestOpen, CardFlip,
    MinionLevelUp, SlimeUpgrade, UserLevelUp, AuthoritySelect, AchievementReward, PurchaseComplete,

    // (2026-12-04) 뒤에만 추가
    GameClear, // 스테이지 클리어(결과 화면 STAGE CLEAR!) · 멀티 도착
    GuardianSlam, // (2026-12-07) 가디언 쉴드 방패 벽 내려찍기 "쿵" (7.Sounds/SFX/GuardianSlam.wav = Universal Sound FX THUD_Deep_Noisy_01 복사)
    SwordSlash, // (2026-12-08) 제일검 검기 질주가 적에 닿을 때마다 칼 휘두르는 소리 (7.Sounds/SFX/SwordSlash.wav = Universal Sound FX WHOOSH_Air_Blade_RR1 복사)
    ShieldBump, // (2026-12-08) 가디언 쉴드 방패 돌진이 적에 부딪힐 때마다 (7.Sounds/SFX/ShieldBump.wav = Universal Sound FX IMPACT_Medieval_Armor_Hit_03 복사)
    HeroSkillCast, // (2026-12-10 사용자) 용사 스킬 발동 (반짝임 이펙트와 함께, HeroSlimeAbility.PlayCastFx). 소리 고르기 = 창 Tools/Sound/Sound Picker → 7.Sounds/SFX/HeroSkillCast.*
                   // (2026-12-11) = 용사 전용 발동 소리(KnightSkill1 등)가 비어 있을 때 쓰는 공용 소리
    KnightSkill1, // (2026-12-11 사용자) 기사 1단계 "심판의 대검" 칼이 땅에 꽂힐 때 (KnightHero.GreatswordImpact)
    KnightSkill2, // (2026-12-11 사용자) 기사 2단계 "칼날 회오리" 도는 동안 루프 (HeroSpinBlade, SoundManager.SetLoop)
    HeroSkill3, // (2026-12-11 사용자) 3단계 "용사가 될거야!" 발동 소리 (모든 용사 공통, 비면 HeroSkillCast). 지금 = HeroSkillCast와 같은 소리, 볼륨 0.5 · 피치 1.5
    FireMageTrail, // (2026-12-11 사용자) 화염 마법사 1단계 "불길"을 쓸 때 (7.Sounds/SFX/FireMageTrail.wav = Universal Sound FX MAGIC_SPELL_Swooping_Bright 복사)
    RangerSkill1, // (2026-12-11 사용자) 레인저 1단계 "화살비": 루프면 화살비 동안 계속, 아니면 화살비 동안 랜덤하게 초당 5~6번·볼륨 0.6~0.7·높낮이 ±5% (2026-12-12, HeroArrowRain)
    RangerSkill2, // (2026-12-11 사용자) 레인저 2단계 "매의 눈" 켤 때 (RangerHero.CastSkill)
    NecromancerSkill1, // (2026-12-11 사용자) 네크로맨서 1단계 "망령 소환": 루프면 망령이 도는 동안 계속, 아니면 소환할 때 1번 (HeroGhost)
    NecromancerSkill2, // (2026-12-11 사용자) 네크로맨서 2단계 "저주" 걸 때 (NecromancerHero.CastSkill)
    // (2026-12-11 사용자) 나머지 용사 스킬 소리 (Sound Picker 용사별 칸). "루프면 도는 동안" = HeroSlimeAbility.PlaySkillStartSfx/UpdateSkillLoopSfx
    FireMageExplode, // 화염 마법사 2단계 "화염 폭발" 터질 때
    SwordmasterSkill1, // 검성 1단계 "검기 질주": 적에 닿을 때마다 (2026-12-11 사용자, 이전 SwordSlash 대신)
    SwordmasterSkill2, // 검성 2단계 "검성의 자세": 루프면 자세 동안, 아니면 켤 때
    GunslingerSkill1, // 건슬링어 1단계 "짜릿한 속사" (2026-12-12 사용 안 함: 속사 소리 = 기본 공격 소리 2번)
    GunslingerSkill2, // 건슬링어 2단계 "난사": 타격(0.3초)마다
    DragonSlayerSkill1, // 드래곤 슬레이어 1단계 "비검": 루프면 비검이 도는 동안, 아니면 쓸 때
    DragonSlayerSkill2, // 드래곤 슬레이어 2단계 "드래곤 슬래시" 휘두를 때
    SwordmasterDash, // (2026-12-11 사용자) 검성 1단계 "검기 질주" 출발할 때 (발동 소리와 같이, RPG 순간이동 · 볼륨 0.4 · 피치 1.8)
    MinionSkillBuff, // (2026-12-11 사용자) 미니언 스킬로 버프가 걸릴 때 (뭉치 공속·잭팟·페블·이클립스·피스트·아크 등 = Minion.PlaySkillBuffSound). 소리 = 용사 스킬 발동 후보 3번 "밝고 짧은 반짝"
    ImpactLow, // (2026-12-11 사용자) 용사 스킬 묵직한 타격에 겹치는 낮은 "쿵" (HeroImpact Heavy·Burst·Slam·SoftSlam). 높낮이 ±5% = pitchRandom 0.05
    // (2026-12-11 사용자) 게임 진행·알림 소리 (Sound Picker 칸, 고르기 전엔 무음 또는 괄호 안 예전 소리)
    SlimeHurt, // 슬라임이 피해를 받을 때 (SlimeHealth.TakeDamage, 0.3초 간격)
    SlimeLevelUp, // 슬라임 레벨업 (Slime.AddExp, 레벨이 오른 순간 1번)
    HeroTransform, // 용사로 변신할 때 = 용사를 고른 레벨업 창이 다 닫힐 때 (HeroSlimeAbility.RevealPendingTransform)
    EliteAppear, // 엘리트 적 등장 (EliteEnemy.Spawn, 보너스 엘리트 포함)
    WaveStart, // wave 시작 (GameManager.StartWave)
    ImmuneShield, // 강적 면역 쉴드 켜질 때 (StrongEnemyGuard, 비면 PowerUp)
    ExpGain, // 경험치 구매 (SlimeExpBuyPanel, 비면 Click. 레벨이 오르면 SlimeLevelUp만)
    RainLoop, // 로비 빗소리 루프 (LobbyRain, amount > 0일 때)
    TutorialNext, // 튜토리얼 다음 단계 (Tutorial.NextStep)
    Toast, // 토스트 알림 (ToastCanvas, 비면 TutorialNext 소리)
    WaveStartHorn, // (2026-12-11 사용자) wave 시작 "둥둥둥" 다음 마지막 호른 (GameManager.PlayWaveStartSound, 간격 = GameManager 인스펙터)
    DragonSlayerSwordHit, // (2026-12-12 사용자) 비검 칼이 적에 부딪힐 때마다 (DragonSlayerHero, 비면 OrbitHit)
    GuardianCharge, // (2026-12-12 사용자) 가디언 쉴드 2단계 "방패 돌진" 발동할 때 (OrcGuardianHero.StartCharge, 비면 GuardianSlam)
    MagmaSplash, // (2026-12-12 사용자) 슬래그(구 마그미, Flame 진화) 마그마탄이 맞아 터질 때 약한 폭발 (FlameEvolution.Splash, 비면 무음)
    LightningRodLoop, // (2026-12-12 사용자) 노바(Lightning 진화) 번개 선이 켜져 있는 동안 잔잔한 지지직 루프 (LightningEvolution, SetLoop. 7.Sounds/SFX/LightningRodLoop.wav = Universal Sound FX ELECTRICITY_Subtle_loop 복사)
    IronBigHit, // (2026-12-12 사용자) 레이·글린트(Iron) 탄이 강적(엘리트·보스)에 맞을 때 (IronMinion.BigHitSound. 7.Sounds/SFX/IronBigHit.wav = Universal Sound FX MAGIC_SPELL_Short_Fast_Burst_Quick_Fade 복사, 빛이 퍼지는 느낌. 이전 IMPACT_Bullet_Metal_03)
    ThunderCloudStrike, // (2026-12-12 사용자) 아크(Thunder 진화) 스킬 구름이 번개를 칠 때마다 (ThunderEvolution.Strike, 비면 무음. 소리는 Sound Picker에서 사용자가 고름)
    TitleSlimeAppear, // (2026-12-13 사용자) 타이틀 인트로 ① 슬라임 등장 (Timeline TitleIntro.playable의 SoundMarker, 비면 무음)
    TitleHeroAppear,  // 타이틀 인트로 ② 용사들 "짠" 등장
    TitleLogoAppear,  // 타이틀 인트로 ③ 타이틀 글씨 등장 (2026-12-13 사용자: 지금 안 씀, Timeline 소리 표시 뺌)
    MultiPlayerJoin,  // (2026-12-13 사용자) 멀티 대기 창 인원이 늘 때마다 ("2/8" → "3/8", MultiWaitingPanel.Set, 비면 무음. 소리는 Sound Picker에서 고름)
    LowHpHeartbeat,   // (2026-12-14 사용자) 위기 연출 심장 소리 루프 = 슬라임 체력 30% 이하인 동안 (LowHpWarning, SetLoop)
    NecromancerGhostClaw, // (2026-12-19 사용자) 네크로맨서 망령이 적에 닿아 할퀼 때 (HeroGhost.HitEnemies, 한 번에 여러 적이면 1번. (2026-12-20 사용자) 소리 = 테어 기본 공격과 같은 7.Sounds/SFX/Minion/Berserker_Attack.wav, 볼륨 1·피치 1)
}

public enum BGMType
{
    Lobby,
    InGame,
    Title, // (2026-12-13 사용자) Title 씬 (7.Sounds/Title.ogg = 예전 로비 BGM 파일)
}
