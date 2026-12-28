using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;

public class GraphicManager : Singleton<GraphicManager>
{
    [Header("Graphic UI")]
    [SerializeField] TMP_Text graphicsCardName;
    [SerializeField] TMP_Dropdown displayModeDropdown;
    [SerializeField] TMP_Dropdown resolutionDropdown;
    [SerializeField] Slider brightnessSlider;

    private List<Resolution> resolutions = new List<Resolution>();
    private int resolutionIndex;
    private FullScreenMode screenMode;

    // 밝기: 슬라이더 가운데(0.5)가 원래 밝기, 양 끝이 노출값 -1 / +1 (빛의 양 절반 / 두 배)
    private const string brightnessKey = "BrightnessExposure";
    private const float defaultBrightness = 0.5f;
    private const float maxExposure = 1.0f;
    private Volume brightnessVolume;
    private ColorAdjustments colorAdjustments;
    private float sceneExposure;    // 씬의 Volume이 원래 쓰던 노출값. 여기에 밝기를 더한다

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        InitExposureVolume();
        InitGPUInfo();
        InitDisplayModeDropdown();
        InitResolutionDropdown();

        LoadSettings();

        displayModeDropdown.onValueChanged.AddListener(OnDisplayModeChanged);
        resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
        brightnessSlider.onValueChanged.AddListener(OnBrightnessChanged);

        Logger.Log("그래픽 매니저 초기화 완료");
    }

    // ===================== 초기화 =====================

    void InitGPUInfo()
    {
        if (graphicsCardName != null)
        {
            graphicsCardName.text = SystemInfo.graphicsDeviceName;
            Logger.Log($"그래픽 카드 감지: {SystemInfo.graphicsDeviceName}");
        }
    }

    void InitDisplayModeDropdown()
    {
        displayModeDropdown.options.Clear();
        displayModeDropdown.options.Add(new TMP_Dropdown.OptionData("창 모드"));
        displayModeDropdown.options.Add(new TMP_Dropdown.OptionData("전체 화면"));
        displayModeDropdown.options.Add(new TMP_Dropdown.OptionData("테두리 없는 창 모드"));
        displayModeDropdown.RefreshShownValue();
    }

    void InitResolutionDropdown()
    {
        resolutions.Clear();
        HashSet<string> added = new HashSet<string>();

        foreach (Resolution r in Screen.resolutions)
        {
            string key = $"{r.width}x{r.height}@{Mathf.RoundToInt((float)r.refreshRateRatio.value)}";

            if (!added.Contains(key))
            {
                added.Add(key);
                resolutions.Add(r);
            }
        }

        resolutions.Sort((a, b) =>
        {
            int cmp = (a.width * a.height).CompareTo(b.width * b.height);
            return cmp != 0 ? cmp : a.refreshRateRatio.value.CompareTo(b.refreshRateRatio.value);
        });

        resolutionDropdown.options.Clear();

        for (int i = 0; i < resolutions.Count; i++)
        {
            var r = resolutions[i];
            string text = $"{r.width} x {r.height} ({Mathf.RoundToInt((float)r.refreshRateRatio.value)}Hz)";
            resolutionDropdown.options.Add(new TMP_Dropdown.OptionData(text));
        }

        resolutionIndex = resolutions.Count - 1;
        resolutionDropdown.value = resolutionIndex;
        resolutionDropdown.RefreshShownValue();
    }

    // ===================== 모드 변경 =====================

    void OnDisplayModeChanged(int index)
    {
        switch (index)
        {
            case 0:
                screenMode = FullScreenMode.Windowed;
                Logger.Log("디스플레이 모드: 창 모드");
                break;

            case 1:
                screenMode = FullScreenMode.FullScreenWindow;
                Logger.Log("디스플레이 모드: 전체 화면");
                break;

            case 2:
                screenMode = FullScreenMode.Windowed;
                Logger.Log("디스플레이 모드: 테두리 없는 창 모드");
                break;
        }

        UpdateResolutionLock();
        ApplyResolution().Forget();
        ApplyFrameRate();
        SaveSettings();
    }

    // 전체 화면은 항상 모니터 해상도를 쓰므로 해상도를 고를 수 없게 한다
    void UpdateResolutionLock()
    {
        bool canSelect = displayModeDropdown.value != 1;
        resolutionDropdown.interactable = canSelect;
        resolutionDropdown.captionText.alpha = canSelect ? 1.0f : 0.35f;
    }

    void OnResolutionChanged(int index)
    {
        resolutionIndex = index;

        var r = resolutions[index];

        Logger.Log($"해상도 선택: {r.width}x{r.height} ({r.refreshRateRatio.value}Hz)");

        ApplyResolution().Forget();
        ApplyFrameRate(); // FPS 동기화

        SaveSettings();
    }

    void OnBrightnessChanged(float value)
    {
        ApplyBrightness(value);
        PlayerPrefs.SetFloat(brightnessKey, value);
    }

    void ApplyBrightness(float value)
    {
        colorAdjustments.postExposure.value = sceneExposure + (value - defaultBrightness) / (1.0f - defaultBrightness) * maxExposure;
    }

    // 씬의 Volume보다 우선하는 전역 Volume을 만든다. 3D 화면에만 적용되고 Overlay 캔버스의 UI는 바뀌지 않는다
    void InitExposureVolume()
    {
        GameObject volumeObject = new GameObject("Brightness Volume");
        volumeObject.transform.SetParent(transform, false);

        brightnessVolume = volumeObject.AddComponent<Volume>();
        brightnessVolume.isGlobal = true;
        brightnessVolume.priority = 100.0f;
        colorAdjustments = brightnessVolume.profile.Add<ColorAdjustments>();
        colorAdjustments.postExposure.overrideState = true;
        ReadSceneExposure();
    }

    // 우선순위가 높은 밝기 Volume이 씬의 노출값을 덮어쓰므로 미리 읽어 둔다
    void ReadSceneExposure()
    {
        sceneExposure = 0.0f;
        float priority = float.MinValue;
        foreach (Volume volume in FindObjectsOfType<Volume>())
        {
            if (volume == brightnessVolume || !volume.enabled || !volume.isGlobal || volume.sharedProfile == null || volume.priority < priority) continue;
            if (!volume.sharedProfile.TryGet(out ColorAdjustments scene) || !scene.active || !scene.postExposure.overrideState) continue;

            sceneExposure = scene.postExposure.value * volume.weight;
            priority = volume.priority;
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (colorAdjustments == null) return;

        ReadSceneExposure();
        ApplyBrightness(brightnessSlider.value);
    }

    void OnEnable()
    {
        RenderPipelineManager.beginContextRendering += EnablePostProcessing;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= EnablePostProcessing;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // 게임 카메라는 후처리가 꺼져 있고 캐릭터와 함께 나중에 생기므로, 밝기를 바꾼 동안 화면을 그리는 카메라의 후처리를 켠다.
    // 렌더 텍스처에 그리는 카메라(미니맵)는 그대로 둔다
    void EnablePostProcessing(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (colorAdjustments == null || Mathf.Approximately(colorAdjustments.postExposure.value, 0.0f)) return;

        foreach (Camera cam in cameras)
        {
            if (cam.cameraType != CameraType.Game || cam.targetTexture != null) continue;
            if (cam.TryGetComponent(out UniversalAdditionalCameraData data) && data.renderType == CameraRenderType.Base)
                data.renderPostProcessing = true;
        }
    }

    // ===================== 핵심 로직 =====================

    async UniTaskVoid ApplyResolution()
    {
        Resolution r;

        // 전체화면만 모니터 해상도 강제
        if (displayModeDropdown.value == 1)
        {
            r = Screen.currentResolution;
        }
        else
        {
            // 해상도 목록을 얻지 못한 환경에서는 적용할 값이 없다
            if (resolutions.Count == 0) return;
            r = resolutions[resolutionIndex];
        }

        Screen.SetResolution(r.width, r.height, screenMode);

        Logger.Log($"해상도 적용: {r.width}x{r.height} / Mode:{screenMode}");

        // Unity 내부 처리 끝까지 대기
        await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);

        // Borderless 적용
        if (displayModeDropdown.value == 2)
        {
            SetBorderlessWindowedMode();
        }
    }

    void ApplyFrameRate()
    {
        if (resolutions.Count == 0) return;

        // 전체 화면이면 모니터 주사율, 창 모드면 고른 해상도의 주사율을 따른다
        Resolution r = displayModeDropdown.value == 1 ? Screen.currentResolution : resolutions[resolutionIndex];
        int hz = Mathf.RoundToInt((float)r.refreshRateRatio.value);

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = hz;

        Logger.Log($"FPS 제한 적용: {hz}");
    }

    // ===================== 저장 =====================

    void SaveSettings()
    {
        PlayerPrefs.SetInt("DisplayMode", displayModeDropdown.value);
        PlayerPrefs.SetInt("ResolutionIndex", resolutionIndex);
        PlayerPrefs.Save();
    }

    void LoadSettings()
    {
        if (!PlayerPrefs.HasKey("DisplayMode"))
        {
            // 기본값 설정 (전체화면)
            displayModeDropdown.SetValueWithoutNotify(1);
            resolutionIndex = resolutions.Count - 1;
            resolutionDropdown.SetValueWithoutNotify(resolutionIndex);
            screenMode = FullScreenMode.FullScreenWindow;
        }
        else
        {
            // 저장된 값 불러오기
            int savedMode = PlayerPrefs.GetInt("DisplayMode");
            resolutionIndex = PlayerPrefs.GetInt("ResolutionIndex");

            // 저장한 뒤 모니터가 바뀌면 번호가 목록을 벗어날 수 있다. 이때는 가장 높은 해상도를 쓴다
            if (resolutionIndex < 0 || resolutionIndex >= resolutions.Count)
                resolutionIndex = resolutions.Count - 1;

            displayModeDropdown.SetValueWithoutNotify(savedMode);
            resolutionDropdown.SetValueWithoutNotify(resolutionIndex);

            // 정수 값을 FullScreenMode 열거형으로 변환
            screenMode = (savedMode == 1) ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        // 예전 "Brightness"는 검은 막의 투명도라 뜻이 달라 쓰지 않는다
        float brightness = PlayerPrefs.GetFloat(brightnessKey, defaultBrightness);
        brightnessSlider.SetValueWithoutNotify(brightness);
        ApplyBrightness(brightness);

        // 설정값 적용 시점 명확화
        ApplyResolution().Forget();

        ApplyFrameRate();
        UpdateResolutionLock();
    }

    // ===================== WinAPI =====================

#if UNITY_STANDALONE_WIN
    const int GWL_STYLE = -16;
    const uint WS_POPUP = 0x80000000;
    const uint WS_CAPTION = 0x00C00000;
    const uint WS_THICKFRAME = 0x00040000;
    const uint WS_MINIMIZEBOX = 0x00020000;
    const uint WS_MAXIMIZEBOX = 0x00010000;
    const uint WS_SYSMENU = 0x00080000;

    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOZORDER = 0x0004;
    const uint SWP_FRAMECHANGED = 0x0020;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern int GetWindowLong(System.IntPtr hWnd, int nIndex);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern int SetWindowLong(System.IntPtr hWnd, int nIndex, uint dwNewLong);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(System.IntPtr hWnd, System.IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern System.IntPtr GetActiveWindow();

#endif

    // 테두리 제거는 Windows 빌드에서만 동작한다
    void SetBorderlessWindowedMode()
    {
#if UNITY_STANDALONE_WIN
        if (Application.isEditor) return;

        var hwnd = GetActiveWindow();
        uint style = (uint)GetWindowLong(hwnd, GWL_STYLE);

        style &= ~(WS_CAPTION | WS_SYSMENU | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX);
        style |= WS_POPUP;

        SetWindowLong(hwnd, GWL_STYLE, style);

        SetWindowPos(hwnd, System.IntPtr.Zero, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);

        Logger.Log("Borderless 적용 완료");
#endif
    }
}