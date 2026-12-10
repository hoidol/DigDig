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
        public (string label, string path)[] candidates;
    }

    static readonly Slot[] SLOTS =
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
    };

    int slotIndex;
    float volume = 1f;
    float pitch = 1f;
    Vector2 scroll;
    AudioSource previewSource;
    string playingPath;

    [MenuItem("Tools/Sound/Sound Picker")]
    public static void Open() => GetWindow<SoundPickerWindow>("Sound Picker");

    void OnEnable() => LoadCurrentValues();

    void OnDisable()
    {
        if (previewSource != null)
            DestroyImmediate(previewSource.gameObject);
    }

    Slot Current => SLOTS[Mathf.Clamp(slotIndex, 0, SLOTS.Length - 1)];

    void OnGUI()
    {
        var titles = new string[SLOTS.Length];
        for (int i = 0; i < SLOTS.Length; i++)
            titles[i] = $"{SLOTS[i].title} ({SLOTS[i].type})";
        EditorGUI.BeginChangeCheck();
        slotIndex = EditorGUILayout.Popup("용도", slotIndex, titles);
        if (EditorGUI.EndChangeCheck())
            LoadCurrentValues();

        Slot slot = Current;
        SFXData data = FindData(slot.type, out _);
        AudioClip currentClip = data != null ? data.audioClip : null;

        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("지금 게임 소리", currentClip != null ? currentClip.name : "(없음)");
            GUI.enabled = currentClip != null;
            if (GUILayout.Button("▶", GUILayout.Width(32)))
                Play(currentClip, AssetDatabase.GetAssetPath(currentClip));
            GUI.enabled = true;
        }
        volume = EditorGUILayout.Slider("볼륨", volume, 0f, 1f);
        pitch = EditorGUILayout.Slider("피치", pitch, 0.5f, 2f);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUI.enabled = data != null;
            if (GUILayout.Button("볼륨·피치만 저장"))
                Apply(slot.type, null);
            GUI.enabled = true;
            if (GUILayout.Button("■ 멈춤"))
                Stop();
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("후보 (▶ 듣기 → 선택 = 게임에 연결)", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < slot.candidates.Length; i++)
        {
            var (label, path) = slot.candidates[i];
            bool exists = File.Exists(path);
            bool chosen = currentClip != null && exists && IsSameSource(currentClip, path);
            using (new EditorGUILayout.HorizontalScope(chosen ? "box" : GUIStyle.none))
            {
                GUI.enabled = exists;
                string mark = chosen ? "★ " : playingPath == path ? "♪ " : "";
                EditorGUILayout.LabelField($"{mark}{i + 1}. {label}", GUILayout.MinWidth(180));
                if (GUILayout.Button("▶", GUILayout.Width(32)))
                    Play(AssetDatabase.LoadAssetAtPath<AudioClip>(path), path);
                if (GUILayout.Button("선택", GUILayout.Width(48)))
                    Choose(slot.type, path);
                GUI.enabled = true;
            }
            if (!exists)
                EditorGUILayout.LabelField("   팩 없음: " + path, EditorStyles.miniLabel);
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.HelpBox("선택하면 원본을 7.Sounds/SFX로 복사해서 연결합니다 (팩은 git 제외). 볼륨·피치도 함께 저장됩니다.", MessageType.None);
    }

    // ---- 미리 듣기 (숨긴 AudioSource, 볼륨·피치 반영)
    void Play(AudioClip clip, string path)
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
        previewSource.Stop();
        previewSource.clip = clip;
        previewSource.volume = volume;
        previewSource.pitch = pitch;
        previewSource.Play();
        playingPath = path;
    }

    void Stop()
    {
        if (previewSource != null)
            previewSource.Stop();
        playingPath = null;
    }

    // ---- 게임에 연결
    void Choose(SFXType type, string srcPath)
    {
        string ext = Path.GetExtension(srcPath);
        string dst = $"{SFX_DIR}/{type}{ext}";
        Directory.CreateDirectory(SFX_DIR);
        // 다른 확장자로 있던 같은 이름 소리는 지움 (같은 확장자는 덮어써서 guid 유지)
        foreach (string e in new[] { ".wav", ".ogg", ".mp3" })
            if (e != ext && File.Exists($"{SFX_DIR}/{type}{e}"))
                AssetDatabase.DeleteAsset($"{SFX_DIR}/{type}{e}");
        File.Copy(srcPath, dst, true);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(dst);
        if (clip == null)
        {
            Debug.LogWarning($"[SoundPicker] 복사한 소리를 못 읽음: {dst}");
            return;
        }
        Apply(type, clip);
        SetSourceLabel(type, srcPath);
        Debug.Log($"[SoundPicker] {type} = {Path.GetFileName(srcPath)} → {dst} (볼륨 {volume:0.00}, 피치 {pitch:0.00})");
    }

    // clip = null이면 볼륨·피치만
    void Apply(SFXType type, AudioClip clip)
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
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, SOUND_MANAGER_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    void LoadCurrentValues()
    {
        SFXData data = FindData(Current.type, out _);
        volume = data != null ? data.volume : 1f;
        pitch = data != null && data.pitch > 0f ? data.pitch : 1f;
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
            };
        }
        return null;
    }

    // 어떤 원본에서 복사했는지 (★ 표시용) = 복사본 에셋 userData에 원본 경로 저장
    static void SetSourceLabel(SFXType type, string srcPath)
    {
        string dst = $"{SFX_DIR}/{type}{Path.GetExtension(srcPath)}";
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
