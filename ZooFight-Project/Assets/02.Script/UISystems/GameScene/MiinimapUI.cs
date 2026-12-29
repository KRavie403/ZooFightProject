using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 미니맵 창. 미니맵 키(KeyAction.Map, 기본 M)를 누를 때마다 켜기 → 확대 → 끄기 순서로 바뀐다.
/// 확대는 창 크기를 그대로 두고 맵만 내 캐릭터 주변으로 당겨 보여 준다(MinimapViewport.SetZoomed).
/// 둥근 테두리와 키 표시는 그림 파일 없이 시작할 때 만든다. 맵 이미지와 마커는 MinimapViewport가 그린다
/// </summary>
public class MiinimapUI : MonoBehaviour
{
    public GameObject background;
    public GameObject minimap;

    [Header("Frame")]
    [SerializeField] private Color panelColor = new Color(0.067f, 0.106f, 0.169f, 1.0f);
    [SerializeField] private Color frameColor = new Color(0.149f, 0.224f, 0.302f, 1.0f);
    [SerializeField] private float frameRadius = 12.0f;
    [SerializeField] private float frameThickness = 6.0f;   // 맵 이미지 위쪽과 오른쪽에 보이는 두께 (씬의 MinimapUI와 Minimap 크기 차이)

    [Header("Key Hint")]
    [SerializeField] private TMP_FontAsset keyFont;
    [SerializeField] private Color keyTextColor = new Color(0.96f, 0.93f, 0.85f, 1.0f);

    // 테두리 그림을 화면보다 촘촘하게 만들어 고해상도에서도 모서리가 매끄럽게 한다
    const int spriteScale = 3;

    // 시작 안내를 보여 주는 시간과, 그 끝에서 서서히 사라지는 시간
    const float startHintDuration = 5.0f;
    const float startHintFade = 1.0f;

    enum ViewMode { Closed, Normal, Zoomed }

    private ViewMode _mode = ViewMode.Normal;
    private ViewMode _hintMode = ViewMode.Closed;   // 키 표시에 적힌 내용이 어느 상태의 것인지
    private bool _hasZoomed = false;
    private GameObject _frame;
    // 키 표시: 꺼져 있을 때 구석에 "M 미니맵", 게임이 시작되면 창 위에 잠깐 "M 확대", 처음 확대하면 잠깐 "M 끄기"
    private RectTransform _keyHint;
    private Image _keyCap;
    private CanvasGroup _keyHintGroup;
    private TextMeshProUGUI _keyText;
    private TextMeshProUGUI _keyLabel;
    private KeyCode _shownKey = KeyCode.None;
    private float _startHintTime = -1.0f;       // 안내를 보여 준 시간. 음수면 아직 게임이 시작되지 않았다
    private MinimapViewport _viewport;

    private void Awake()
    {
        _viewport = GetComponent<MinimapViewport>();

        Image panel = background.GetComponent<Image>();
        SetRounded(panel, CreateRoundedSprite(frameRadius, 0.0f), panelColor);
        AttachToCorner(panel.rectTransform);

        // 테두리는 맵 이미지 위에 그려, 맵의 네모난 모서리를 덮는다
        Image frame = CreateImage("MinimapFrame", transform);
        AttachToCorner(frame.rectTransform);
        SetRounded(frame, CreateRoundedSprite(frameRadius, frameThickness), frameColor);
        _frame = frame.gameObject;

        CreateKeyHint();
    }

    private void Update()
    {
        RefreshKeyHint();

        if (!Input.GetKeyDown(KeySetting.keys[KeyAction.Map])) return;
        // 메뉴(키 설정 포함)가 열려 있거나 결과 화면이면 받지 않는다
        if (MenuUI.IsOpen || IsResultShown) return;
        NextMode();
    }

    bool IsResultShown
    {
        get
        {
            Gamemanager.GameState state = Gamemanager.Inst.GetGameState();
            return state == Gamemanager.GameState.Over || state == Gamemanager.GameState.Result;
        }
    }

    // 켜기 → 확대 → 끄기 → 켜기
    void NextMode()
    {
        if (_mode == ViewMode.Closed) SetMode(ViewMode.Normal);
        else if (_mode == ViewMode.Normal) SetMode(ViewMode.Zoomed);
        else SetMode(ViewMode.Closed);
    }

    void SetMode(ViewMode mode)
    {
        _mode = mode;
        bool isOpen = mode != ViewMode.Closed;

        // 처음 확대했을 때만 끄는 키를 잠깐 알려 주고, 그 뒤로는 창 위에 안내를 띄우지 않는다
        bool isFirstZoom = mode == ViewMode.Zoomed && !_hasZoomed;
        if (isFirstZoom) _hasZoomed = true;
        _startHintTime = isFirstZoom ? 0.0f : startHintDuration;

        background.SetActive(isOpen);
        minimap.SetActive(isOpen);
        _frame.SetActive(isOpen);
        if (_viewport == null) return;
        _viewport.SetZoomed(mode == ViewMode.Zoomed);
        // 보이지 않는 동안에는 맵을 렌더링하지 않는다
        if (_viewport.minimapCamera != null) _viewport.minimapCamera.enabled = isOpen;
    }

    #region 테두리와 키 표시 만들기

    // 키 모양과 짧은 설명을 담은 작은 표시
    void CreateKeyHint()
    {
        Image back = CreateImage("MinimapKeyHint", transform);
        SetRounded(back, CreateRoundedSprite(8.0f, 0.0f), panelColor);
        _keyHint = back.rectTransform;
        _keyHintGroup = back.gameObject.AddComponent<CanvasGroup>();
        _keyHintGroup.alpha = 0.0f;
        _keyHintGroup.blocksRaycasts = false;

        _keyCap = CreateImage("KeyCap", _keyHint);
        SetRounded(_keyCap, CreateRoundedSprite(5.0f, 0.0f), keyTextColor);
        _keyText = CreateText("Key", _keyCap.transform, panelColor);
        _keyLabel = CreateText("Label", _keyHint, keyTextColor);
    }

    TextMeshProUGUI CreateText(string objName, Transform parent, Color color)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        if (keyFont != null) text.font = keyFont;
        text.fontSize = 23.0f;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        Stretch(text.rectTransform);
        return text;
    }

    // 미니맵이 켜져 있으면 맵을 가리지 않게 숨기고(잠깐 나오는 안내 제외), 꺼져 있으면 다시 켜는 키를 보여 준다
    void RefreshKeyHint()
    {
        if (_startHintTime < 0.0f)
        {
            if (Gamemanager.Inst.GetGameState() == Gamemanager.GameState.InGame) _startHintTime = 0.0f;
        }
        else if (_startHintTime < startHintDuration) _startHintTime += Time.deltaTime;

        KeyCode key = KeySetting.keys[KeyAction.Map];
        // 설정에서 키를 바꾸면 표시도 바꾼다
        if (key != _shownKey || _hintMode != _mode)
        {
            _shownKey = key;
            _hintMode = _mode;
            LayoutKeyHint();
        }

        float alpha = 1.0f;
        if (_mode != ViewMode.Closed) alpha = _startHintTime < 0.0f ? 0.0f : Mathf.Clamp01((startHintDuration - _startHintTime) / startHintFade);
        if (key == KeyCode.None) alpha = 0.0f;
        _keyHintGroup.alpha = alpha;
    }

    void LayoutKeyHint()
    {
        const float height = 42.0f, capHeight = 30.0f, padding = 6.0f, gap = 9.0f;

        _keyText.text = _shownKey.ToString();
        bool isClosed = _hintMode == ViewMode.Closed;
        _keyLabel.text = isClosed ? "미니맵" : _hintMode == ViewMode.Zoomed ? "끄기" : "확대";
        float capWidth = Mathf.Max(capHeight, _keyText.GetPreferredValues().x + 14.0f);
        float labelWidth = _keyLabel.GetPreferredValues().x;

        // 꺼져 있으면 화면 구석, 켜져 있으면 창 오른쪽 위 테두리 바깥
        Vector2 corner = isClosed ? Vector2.zero : Vector2.one;
        _keyHint.anchorMin = _keyHint.anchorMax = corner;
        _keyHint.pivot = isClosed ? Vector2.zero : Vector2.right;
        _keyHint.anchoredPosition = isClosed ? Vector2.one * 12.0f : Vector2.up * 8.0f;
        _keyHint.sizeDelta = new Vector2(padding + capWidth + gap + labelWidth + gap + padding, height);

        SetLeft(_keyCap.rectTransform, padding, capWidth, capHeight);
        SetLeft(_keyLabel.rectTransform, padding + capWidth + gap, labelWidth, height);
    }

    static void SetLeft(RectTransform rt, float x, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0.0f);
        rt.sizeDelta = new Vector2(width, height);
    }

    Image CreateImage(string objName, Transform parent)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    // 창은 화면 왼쪽 아래 구석에 붙어 있다. 왼쪽과 아래 테두리를 화면 밖으로 내보내, 위쪽과 오른쪽 테두리와 오른쪽 위 둥근 모서리만 보이게 한다
    void AttachToCorner(RectTransform rt)
    {
        Stretch(rt);
        rt.offsetMin = -Vector2.one * Mathf.Max(frameRadius, frameThickness);
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void SetRounded(Image image, Sprite sprite, Color color)
    {
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = color;
    }

    // 모서리가 둥근 네모(9등분). thickness가 0이면 속을 채우고, 아니면 그 두께의 테두리만 그린다
    public static Sprite CreateRoundedSprite(float radius, float thickness)
    {
        int corner = Mathf.CeilToInt(Mathf.Max(radius, thickness) * spriteScale);
        int size = corner * 2 + 2;
        float r = radius * spriteScale;
        float half = size * 0.5f;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 가장자리까지의 거리 (안쪽이 양수)
                Vector2 q = new Vector2(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half)) - Vector2.one * (half - r);
                float inside = r - new Vector2(Mathf.Max(q.x, 0.0f), Mathf.Max(q.y, 0.0f)).magnitude - Mathf.Min(Mathf.Max(q.x, q.y), 0.0f);
                float alpha = Mathf.Clamp01(inside + 0.5f);
                if (thickness > 0.0f) alpha *= Mathf.Clamp01(thickness * spriteScale - inside + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255.0f));
            }
        }

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "MinimapRounded";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        // 캔버스의 Reference Pixels Per Unit(100)과 맞춘다
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100.0f * spriteScale, 0,
            SpriteMeshType.FullRect, Vector4.one * corner);
    }

    private void OnDestroy()
    {
        // 실행 중에 만든 그림은 씬이 끝나도 남으므로 직접 지운다
        foreach (Image image in new[] { background != null ? background.GetComponent<Image>() : null,
            _frame != null ? _frame.GetComponent<Image>() : null, _keyHint != null ? _keyHint.GetComponent<Image>() : null, _keyCap })
        {
            if (image == null || image.sprite == null) continue;
            Destroy(image.sprite.texture);
            Destroy(image.sprite);
        }
    }

    #endregion
}
