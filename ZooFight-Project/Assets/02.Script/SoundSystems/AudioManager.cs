using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[System.Serializable]
public class AudioSettings
{
    public float masterVol = 0.8f;
    public float sfxVol = 0.8f;
    public float musicVol = 0.8f;
}

public class AudioManager : Singleton<AudioManager>
{
    public Slider masterVolumeSlider;
    public Slider soundEffectVolumeSlider;
    public Slider musicVolumeSlider;

    [Header("---------- Audio Source ----------")]
    [SerializeField] AudioSource BGMSource;
    [SerializeField] AudioSource SFXSource;

    [Header("---------- Audio Clip ----------")]
    public AudioClip[] bgm;
    public AudioClip[] sfxCharacter;
    public AudioClip[] sfxItemUse;
    public AudioClip[] sfxUI;
    public AudioClip[] sfxBasic;

    private AudioSettings audioSettings;
    private string settingsPath;


    private void Start()
    {
        settingsPath = Path.Combine(Application.persistentDataPath, "audioSettings.json");
        LoadSettings();

        PlayBackgroundMusic(SceneManager.GetActiveScene().name);

        // 슬라이더 초기값 설정과 리스너 연결 (LoginScene을 거치지 않고 시작하면 슬라이더가 없다)
        LinkSlider(masterVolumeSlider, audioSettings.masterVol, SetMasterVolume);
        LinkSlider(soundEffectVolumeSlider, audioSettings.sfxVol, SetSoundEffectVolume);
        LinkSlider(musicVolumeSlider, audioSettings.musicVol, SetMusicVolume);

        UpdateAllVolumes();
    }

    private void LinkSlider(Slider slider, float value, UnityEngine.Events.UnityAction<float> onChanged)
    {
        if (slider == null) return;
        slider.value = value;
        slider.onValueChanged.AddListener(onChanged);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayBackgroundMusic(scene.name);
    }

    public void PlayBackgroundMusic(string sceneName)
    {
        AudioClip clip = GetClipForScene(sceneName, bgm);
        if (clip != null && BGMSource != null)
        {
            BGMSource.clip = clip;
            BGMSource.Play();
        }
        else
        {
            Debug.LogWarning("해당 BGM 클립을 찾을 수 없음: " + sceneName);
        }
    }

    public void PlayUIEffect(int index)
    {
        if (index >= 0 && index < sfxUI.Length)
        {
            SFXSource.PlayOneShot(sfxUI[index]);
        }
        else
        {
            Debug.LogWarning("UI 사운드 이펙트가 범위를 벗어남: " + index);
        }
    }

    public void PlayBasicEffect(int index)
    {
        if (SFXSource != null && sfxBasic != null && index >= 0 && index < sfxBasic.Length)
        {
            SFXSource.PlayOneShot(sfxBasic[index]);
        }
        else
        {
            Debug.LogWarning("Basic 사운드 이펙트가 범위를 벗어남: " + index);
        }
    }

    public void PlayCharacterEffect(int index)
    {
        if (SFXSource != null && sfxCharacter != null && index >= 0 && index < sfxCharacter.Length)
        {
            SFXSource.PlayOneShot(sfxCharacter[index]);
        }
        else
        {
            Debug.LogWarning("Character 사운드 이펙트가 범위를 벗어남: " + index);
        }
    }

    public void PlayItemUseEffect(int index)
    {
        if (SFXSource != null && sfxItemUse != null && index >= 0 && index < sfxItemUse.Length)
        {
            SFXSource.PlayOneShot(sfxItemUse[index]);
        }
        else
        {
            Debug.LogWarning("ItemUse 사운드 이펙트가 범위를 벗어남: " + index);
        }
    }


    // 내 캐릭터에서 이 거리만큼 떨어지면 다른 캐릭터의 소리가 들리지 않는다
    const float sfxHearDistance = 20.0f;

    /// <summary>
    /// 캐릭터 효과음(sfxCharacter)을 클립 이름으로 재생한다. position이 내 캐릭터에서 멀수록 작게 들린다
    /// </summary>
    public void PlayCharacterSound(string clipName, Vector3 position)
    {
        PlaySoundAt(sfxCharacter, clipName, position);
    }

    /// <summary>
    /// 아이템 효과음(sfxItemUse)을 클립 이름으로 재생한다. position이 내 캐릭터에서 멀수록 작게 들린다
    /// </summary>
    public void PlayItemSound(string clipName, Vector3 position)
    {
        PlaySoundAt(sfxItemUse, clipName, position);
    }

    private void PlaySoundAt(AudioClip[] clips, string clipName, Vector3 position)
    {
        if (SFXSource == null) return;
        AudioClip clip = GetClipForScene(clipName, clips);
        if (clip == null) return;

        // 지시자는 캐릭터가 없어 거리를 따지지 않는다
        float volume = 1.0f;
        PlayerController listener = Gamemanager.Inst.currentPlayer;
        if (listener != null)
            volume = 1.0f - Vector3.Distance(listener.transform.position, position) / sfxHearDistance;
        if (volume > 0.0f) SFXSource.PlayOneShot(clip, volume);
    }

    private AudioClip GetClipForScene(string sceneName, AudioClip[] clips)
    {
        if (clips == null) return null;
        foreach (var clip in clips)
        {
            if (clip != null && clip.name == sceneName)
            {
                return clip;
            }
        }
        return null;
    }

    private void SetMasterVolume(float volume)
    {
        audioSettings.masterVol = volume;
        SaveSettings();
        UpdateAllVolumes();
    }

    private void SetSoundEffectVolume(float volume)
    {
        audioSettings.sfxVol = volume;
        SaveSettings();
        UpdateAllVolumes();
    }

    private void SetMusicVolume(float volume)
    {
        audioSettings.musicVol = volume;
        SaveSettings();
        UpdateAllVolumes();
    }

    private void UpdateAllVolumes()
    {
        float scaledMaster = audioSettings.masterVol * 0.3f;

        AudioListener.volume = scaledMaster;

        if (SFXSource != null)
            SFXSource.volume = scaledMaster * audioSettings.sfxVol;

        if (BGMSource != null)
            BGMSource.volume = scaledMaster * audioSettings.musicVol;
    }

    private void LoadSettings()
    {
        if (File.Exists(settingsPath))
        {
            string json = File.ReadAllText(settingsPath);
            audioSettings = JsonUtility.FromJson<AudioSettings>(json);
        }
        else
        {
            audioSettings = new AudioSettings(); // 기본값으로 초기화
            SaveSettings();
        }
    }

    private void SaveSettings()
    {
        string json = JsonUtility.ToJson(audioSettings, true);
        File.WriteAllText(settingsPath, json);
    }
}