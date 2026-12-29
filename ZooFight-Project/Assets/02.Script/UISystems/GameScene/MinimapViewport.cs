using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 고정형 미니맵. 맵 전체를 위에서 내려다본 이미지 위에 내 캐릭터의 위치·방향과 시야 범위를 표시한다.
/// - 시야 범위: 지시자는 지시자 카메라가 보는 영역, 수행자는 내 캐릭터를 가운데에 둔 같은 크기의 네모
/// - 시야 안은 원래 밝기, 시야 밖은 어둡게 그린다
/// - 맵은 색을 정리해 그리고(MinimapTone 셰이더), 두 팀의 팀 블록과 탈출구를 팀 색 아이콘으로 표시한다
/// - minimapCamera는 맵 영역(mapMin~mapMax) 전체를 세로 조각으로 나눠 한 프레임에 한 조각씩 찍는다 (한 번에 다 찍으면 프레임 시간의 절반을 쓴다)
/// - 확대하면 찍은 그림에서 내 캐릭터(지시자는 지시자 카메라) 주변만 보여 주며 따라간다
/// - 렌더 텍스처는 미니맵 이미지의 실제 픽셀 크기에 맞춰 만들고, 크기가 바뀔 때만 다시 만든다
/// - 마커와 시야는 월드 좌표 → 지금 찍는 영역 기준 0~1 → 미니맵 이미지 로컬 좌표 한 경로로만 변환한다
/// </summary>
public class MinimapViewport : MonoBehaviour
{
    // 예전 구조(마우스로 움직이는 시점 카메라와 그 화면)의 참조. 새 시야 표시로 대체되어 시작할 때 끈다
    public Camera playerCamera;             // 뷰포트용 카메라 (확대된 카메라) - 사용하지 않음
    public Camera minimapCamera;        // 전체맵용 카메라 (축소된 카메라)
    public RectTransform viewportRect;  // 예전 뷰포트 이미지 RectTransform - 사용하지 않음
    public RectTransform minimapRect;  // 미니맵 표시 영역(Mask) RectTransform

    [Header("Map Area (World XZ)")]
    // 미니맵에 담을 영역. 기본값은 지시자 시점 카메라가 갈 수 있는 영역(MapArea: 플레이 영역과 둘레 테두리)과 같다
    [SerializeField] private Vector2 mapMin = MapArea.Min;
    [SerializeField] private Vector2 mapMax = MapArea.Max;

    [Header("Zoom")]
    // 확대 배율. 2.5면 가로 26, 세로 18만큼의 영역을 창 가득 보여 준다
    [SerializeField] private float zoomScale = 2.5f;

    // 지금 미니맵이 보여 주는 영역의 중심과 크기 (확대하지 않으면 맵 전체)
    bool isZoomed = false;
    Vector2 shownCenter;
    Vector2 shownSize;

    [Header("Display")]
    [SerializeField] private RawImage mapImage;     // 비어 있으면 minimapCamera의 텍스처를 표시하는 RawImage를 찾는다
    [SerializeField] private Color markerColor = new Color(1.0f, 0.85f, 0.2f, 1.0f);
    [SerializeField] private Color viewColor = new Color(1.0f, 1.0f, 1.0f, 0.25f);
    [SerializeField] private float markerSize = 22.0f;  // 미니맵 이미지 기준 크기
    [SerializeField] private Color markerOutlineColor = new Color(0.067f, 0.106f, 0.169f, 1.0f);
    // 시야 네모의 테두리 선
    [SerializeField] private Color viewLineColor = new Color(0.96f, 0.85f, 0.6f, 0.9f);
    [SerializeField] private float viewLineWidth = 2.0f;
    // 시야 밖 맵의 밝기. 너무 어두우면 블록이 까맣게 뭉개져 길이 보이지 않는다
    [SerializeField] private Color outsideViewTint = new Color(0.62f, 0.62f, 0.62f, 1.0f);

    [Header("Map Tone")]
    // 맵 이미지를 다시 칠하는 색. 블록은 배경처럼 차분하게 두어 팀 블록과 탈출구가 먼저 보이게 한다
    [SerializeField] private Color floorColor = new Color(0.918f, 0.839f, 0.675f, 1.0f);
    [SerializeField] private Color blockColor = new Color(0.388f, 0.451f, 0.541f, 1.0f);
    [SerializeField] private Color edgeColor = new Color(0.149f, 0.224f, 0.302f, 1.0f);

    [Header("Team Icons")]
    [SerializeField] private Color redTeamColor = new Color(0.941f, 0.255f, 0.306f, 1.0f);
    [SerializeField] private Color blueTeamColor = new Color(0.184f, 0.482f, 1.0f, 1.0f);
    [SerializeField] private Color iconLineColor = new Color(1.0f, 0.965f, 0.878f, 1.0f);
    [SerializeField] private float teamBlockIconSize = 22.0f;
    [SerializeField] private float goalIconSize = 28.0f;
    // 확대해서 화면 밖으로 나간 아이콘은 이 크기로 줄여 가장자리에 붙인다
    [SerializeField] private float outsideIconScale = 0.7f;

    const string toneShaderPath = "Minimap/MinimapTone";

    // 팀 블록과 탈출구 아이콘. 확대해도 크기는 그대로다
    class TeamIcon
    {
        public Team team;
        public RectTransform block;
        public RectTransform goal;
    }
    readonly TeamIcon[] teamIcons = new TeamIcon[2];
    Sprite blockIconSprite;
    Sprite goalIconSprite;
    Material toneMaterial;

    RectTransform mapImageRect;
    RenderTexture minimapTexture;
    Vector2Int textureSize;
    // 맵을 나눠 찍는 조각 수와 다음에 찍을 조각
    const int stripCount = 8;
    int nextStrip = 0;
    // 새 텍스처를 다 찍을 때까지 화면에 두는 이전 텍스처
    RenderTexture oldTexture;
    int filledStrips = 0;
    Vector2 lastParentSize;
    float lastScaleFactor;
    bool lastZoomed;
    Canvas rootCanvas;

    MinimapShape viewShape;
    MinimapShape viewLineShape;
    MinimapShape markerShape;
    RawImage viewBrightImage;   // 시야 모양(Mask) 안에만 원래 밝기로 그리는 맵 이미지
    Color mapImageColor;        // 맵 이미지의 원래 색 (시야가 없을 때 되돌린다)
    readonly Vector2[] viewPoints = new Vector2[4];
    readonly Vector2[] markerPoints = new Vector2[3];
    static readonly Vector2[] viewportCorners =
    {
        new Vector2(0.0f, 0.0f), new Vector2(1.0f, 0.0f), new Vector2(1.0f, 1.0f), new Vector2(0.0f, 1.0f)
    };

    // 내 캐릭터와 그 게임 카메라 (캐릭터가 바뀌면 다시 찾는다)
    PlayerController trackedPlayer;
    Camera trackedCamera;

    // 수행자 시야 네모의 세로 길이(월드). 지시자 카메라가 보는 높이(직교 크기 10의 두 배)와 같다. 가로는 화면 비율로 정한다
    const float performerViewHeight = 20.0f;

    // 시야를 대신 그릴 카메라 (null이면 내 캐릭터 주변 네모). 개발용 싱글 테스트의 지시자 시점에서 Main Camera를 넣는다
    Camera viewCameraOverride;

    public void SetViewCamera(Camera viewCamera)
    {
        viewCameraOverride = viewCamera;
    }

    bool isReady = false;

    // 시야를 그릴 바닥 높이. 캐릭터가 있으면 캐릭터 발 높이, 없으면(지시자) 마지막 값 (시작 위치 높이 0)
    float viewGroundY = 0.0f;

    // 창 너비를 맵 비율에 맞춘다
    private void Awake()
    {
        FitPanelToMap();
    }

    private void Start()
    {
        if (minimapCamera == null)
        {
            Debug.LogWarning("MinimapViewport: minimapCamera가 연결되지 않았습니다");
            return;
        }

        if (mapImage == null) mapImage = FindMapImage();
        if (mapImage == null)
        {
            Debug.LogWarning("MinimapViewport: 맵을 표시할 RawImage를 찾지 못했습니다");
            return;
        }
        mapImageRect = mapImage.rectTransform;
        mapImageColor = mapImage.color;
        rootCanvas = mapImage.canvas != null ? mapImage.canvas.rootCanvas : null;

        DisableLegacyViewport();
        PlaceMinimapCamera();
        CreateToneMaterial();
        CreateShapes();
        RefreshLayout(true);

        isReady = true;
    }

    private void Update()
    {
        if (!isReady) return;

        RefreshLayout(false);
        UpdateShownArea();
        MoveToNextStrip();
        UpdateTeamIcons();
        UpdatePlayerOverlay();
    }

    private void OnDestroy()
    {
        ReleaseTexture();

        // 실행 중에 만든 그림과 재질은 씬이 끝나도 남으므로 직접 지운다
        if (toneMaterial != null) Destroy(toneMaterial);
        foreach (Sprite sprite in new[] { blockIconSprite, goalIconSprite })
        {
            if (sprite == null) continue;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
    }

    #region 맵 이미지와 카메라

    // 셰이더가 없으면 맵을 찍은 색 그대로 보여 준다
    void CreateToneMaterial()
    {
        Shader shader = Resources.Load<Shader>(toneShaderPath);
        if (shader == null)
        {
            Debug.LogWarning("MinimapViewport: 미니맵 색 셰이더를 찾지 못했습니다");
            return;
        }
        toneMaterial = new Material(shader);
        toneMaterial.SetColor("_Floor", floorColor);
        toneMaterial.SetColor("_Block", blockColor);
        toneMaterial.SetColor("_Edge", edgeColor);
        mapImage.material = toneMaterial;
    }

    RawImage FindMapImage()
    {
        Transform root = minimapRect != null ? minimapRect : transform;
        Texture target = minimapCamera.targetTexture;
        foreach (RawImage img in root.GetComponentsInChildren<RawImage>(true))
        {
            if (target != null && img.texture == target) return img;
        }
        return null;
    }

    // 예전 시점 상자(MainRawImage)와 그 화면을 찍던 카메라를 끈다. 오브젝트는 지우지 않는다
    void DisableLegacyViewport()
    {
        if (viewportRect != null && viewportRect != mapImageRect)
        {
            // 시점 상자를 담고 맵 이미지 위를 어둡게 덮던 오버레이(같은 부모의 Background)도 함께 끈다. 끄지 않으면 맵이 어둡게 가려진다
            Transform overlay = viewportRect.parent;
            if (overlay != null && overlay != mapImageRect && overlay.parent == mapImageRect.parent)
            {
                overlay.gameObject.SetActive(false);
            }
            viewportRect.gameObject.SetActive(false);
        }
        if (playerCamera != null && playerCamera != minimapCamera)
        {
            playerCamera.enabled = false;
        }
    }

    // 맵 영역 중심 위에서 바로 아래를 내려다보도록 배치한다 (월드 +z가 미니맵 위쪽)
    void PlaceMinimapCamera()
    {
        minimapCamera.transform.rotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);
        minimapCamera.orthographic = true;
        // 미니맵은 색을 다시 칠하므로 그림자가 보이지 않는다
        minimapCamera.GetUniversalAdditionalCameraData().renderShadows = false;
        SetShownArea((mapMin + mapMax) * 0.5f, MapSize);
    }

    /// <summary>
    /// 확대 여부. 창 크기는 그대로 두고 보여 주는 영역만 바꾼다
    /// </summary>
    public void SetZoomed(bool zoomed)
    {
        isZoomed = zoomed;
    }

    // 확대하면 내 캐릭터(지시자는 지시자 카메라가 보는 곳)를 가운데에 두고, 맵 밖은 보이지 않게 안쪽으로 민다
    void UpdateShownArea()
    {
        Vector2 center = (mapMin + mapMax) * 0.5f;
        Vector2 size = MapSize;
        if (isZoomed)
        {
            Transform focus = null;
            if (viewCameraOverride != null) focus = viewCameraOverride.transform;
            else if (Gamemanager.Inst.currentPlayer != null) focus = Gamemanager.Inst.currentPlayer.transform;

            size /= Mathf.Max(1.0f, zoomScale);
            if (focus != null)
            {
                Vector2 half = size * 0.5f;
                center.x = Mathf.Clamp(focus.position.x, mapMin.x + half.x, mapMax.x - half.x);
                center.y = Mathf.Clamp(focus.position.z, mapMin.y + half.y, mapMax.y - half.y);
            }
        }
        if (center != shownCenter || size != shownSize) SetShownArea(center, size);
    }

    void SetShownArea(Vector2 center, Vector2 size)
    {
        shownCenter = center;
        shownSize = size;
        // 맵 전체를 찍은 그림에서 보여 줄 부분
        Vector2 map = MapSize;
        Vector2 min = center - size * 0.5f - mapMin;
        Rect uv = new Rect(min.x / map.x, min.y / map.y, size.x / map.x, size.y / map.y);
        mapImage.uvRect = uv;
        if (viewBrightImage != null) viewBrightImage.uvRect = uv;
    }

    // 카메라를 다음 조각으로 옮긴다. 켜져 있으면 이번 프레임에 그 조각만 다시 찍힌다
    void MoveToNextStrip()
    {
        if (!minimapCamera.isActiveAndEnabled) return;

        // 모든 조각이 찍힌 새 텍스처로 바꿔 보여 준다
        if (oldTexture != null && filledStrips >= stripCount)
        {
            mapImage.texture = minimapTexture;
            if (viewBrightImage != null) viewBrightImage.texture = minimapTexture;
            DestroyTexture(oldTexture);
            oldTexture = null;
        }

        Vector2 map = MapSize;
        float width = map.x / stripCount;
        Transform camTr = minimapCamera.transform;
        camTr.position = new Vector3(mapMin.x + width * (nextStrip + 0.5f), camTr.position.y, mapMin.y + map.y * 0.5f);
        minimapCamera.orthographicSize = map.y * 0.5f;
        minimapCamera.rect = new Rect((float)nextStrip / stripCount, 0.0f, 1.0f / stripCount, 1.0f);
        minimapCamera.aspect = width / map.y;
        nextStrip = (nextStrip + 1) % stripCount;
        filledStrips++;
    }

    // 미니맵 이미지를 맵 비율로 부모 영역 안에 맞추고, 렌더 텍스처를 그 픽셀 크기로 맞춘다
    void RefreshLayout(bool force)
    {
        RectTransform parent = mapImageRect.parent as RectTransform;
        if (parent == null) return;

        Vector2 parentSize = parent.rect.size;
        float scaleFactor = rootCanvas != null ? rootCanvas.scaleFactor : 1.0f;
        if (!force && isZoomed == lastZoomed && parentSize == lastParentSize && Mathf.Approximately(scaleFactor, lastScaleFactor)) return;
        lastZoomed = isZoomed;
        lastParentSize = parentSize;
        lastScaleFactor = scaleFactor;

        Vector2 size = MapSize;
        float mapAspect = size.x / size.y;
        float width = parentSize.x;
        float height = width / mapAspect;
        if (height > parentSize.y)
        {
            height = parentSize.y;
            width = height * mapAspect;
        }

        mapImageRect.anchorMin = mapImageRect.anchorMax = new Vector2(0.5f, 0.5f);
        mapImageRect.pivot = new Vector2(0.5f, 0.5f);
        mapImageRect.anchoredPosition = Vector2.zero;
        mapImageRect.sizeDelta = new Vector2(width, height);

        // 확대해도 흐려지지 않게 배율만큼 크게 찍는다. 너비는 조각이 픽셀에 맞게 나뉘는 값으로 올린다
        float pixelScale = scaleFactor * (isZoomed ? Mathf.Max(1.0f, zoomScale) : 1.0f);
        Vector2Int pixelSize = new Vector2Int(
            Mathf.Max(2, Mathf.CeilToInt(width * pixelScale / stripCount)) * stripCount,
            Mathf.Max(16, Mathf.RoundToInt(height * pixelScale)));
        if (minimapTexture == null || pixelSize != textureSize)
        {
            CreateTexture(pixelSize);
        }
    }

    void CreateTexture(Vector2Int pixelSize)
    {
        // 새 텍스처가 다 찍힐 때까지 지금 보이는 텍스처를 그대로 둔다
        if (minimapTexture != null)
        {
            if (oldTexture == null) oldTexture = minimapTexture;
            else DestroyTexture(minimapTexture);
        }
        filledStrips = 0;
        nextStrip = 0;

        minimapTexture = new RenderTexture(pixelSize.x, pixelSize.y, 16);
        minimapTexture.name = "MinimapRuntimeTexture";
        minimapTexture.Create();
        textureSize = pixelSize;

        minimapCamera.targetTexture = minimapTexture;
        if (oldTexture != null) return;
        mapImage.texture = minimapTexture;
        if (viewBrightImage != null) viewBrightImage.texture = minimapTexture;
    }

    void ReleaseTexture()
    {
        if (minimapTexture == null) return;

        if (minimapCamera != null && minimapCamera.targetTexture == minimapTexture)
        {
            minimapCamera.targetTexture = null;
        }
        DestroyTexture(minimapTexture);
        minimapTexture = null;
        if (oldTexture != null) DestroyTexture(oldTexture);
        oldTexture = null;
    }

    static void DestroyTexture(RenderTexture texture)
    {
        texture.Release();
        Destroy(texture);
    }

    // 미니맵 창(Mask와 그 부모 패널)의 너비를 맵 비율에 맞춰, 맵 이미지 양옆에 빈 공간이 생기지 않게 한다
    // 높이와 왼쪽 끝은 그대로 두고, 패널과 너비가 고정된 자식(Mask)을 같은 양만큼 줄이거나 늘린다
    void FitPanelToMap()
    {
        if (minimapRect == null) return;
        RectTransform panel = minimapRect.parent as RectTransform;
        if (panel == null) return;

        Vector2 size = MapSize;
        float targetWidth = minimapRect.rect.height * (size.x / size.y);
        float delta = targetWidth - minimapRect.rect.width;
        if (Mathf.Abs(delta) < 0.5f) return;

        // 패널의 부모 크기는 그대로이므로 피벗 기준으로만 옮긴다
        ResizeWidthKeepLeft(panel, delta, 0.0f);
        foreach (Transform child in panel)
        {
            RectTransform childRt = child as RectTransform;
            // 가로로 늘어나는(stretch) 자식은 패널을 따라가므로 건드리지 않는다
            if (childRt == null || !Mathf.Approximately(childRt.anchorMin.x, childRt.anchorMax.x)) continue;
            // 자식은 부모(패널)도 같이 줄었으므로 앵커 위치 이동분을 빼 준다
            ResizeWidthKeepLeft(childRt, delta, childRt.anchorMin.x);
        }
    }

    static void ResizeWidthKeepLeft(RectTransform rt, float delta, float parentAnchorShift)
    {
        rt.sizeDelta = new Vector2(rt.sizeDelta.x + delta, rt.sizeDelta.y);
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x + delta * (rt.pivot.x - parentAnchorShift), rt.anchoredPosition.y);
    }

    Vector2 MapSize => new Vector2(Mathf.Max(0.01f, mapMax.x - mapMin.x), Mathf.Max(0.01f, mapMax.y - mapMin.y));

    #endregion

    #region 플레이어 마커와 시야

    void CreateShapes()
    {
        // 시야를 먼저 만들어 마커가 위에 그려지게 한다
        viewShape = CreateShape("MinimapView", viewColor);
        viewLineShape = CreateShape("MinimapViewLine", viewLineColor);
        viewLineShape.lineWidth = viewLineWidth;
        CreateTeamIcons();
        markerShape = CreateShape("MinimapPlayerMarker", markerColor);
        Outline markerOutline = markerShape.gameObject.AddComponent<Outline>();
        markerOutline.effectColor = markerOutlineColor;
        markerOutline.effectDistance = new Vector2(2.0f, 2.0f);

        // 시야 모양을 Mask로 써서, 그 안에만 같은 맵 텍스처를 원래 밝기로 한 번 더 그린다 (시야 밖은 mapImage를 어둡게 한다)
        Mask viewMask = viewShape.gameObject.AddComponent<Mask>();
        viewMask.showMaskGraphic = false;
        GameObject brightGo = new GameObject("MinimapViewBright", typeof(RectTransform), typeof(CanvasRenderer));
        brightGo.layer = mapImage.gameObject.layer;
        RectTransform brightRt = (RectTransform)brightGo.transform;
        brightRt.SetParent(viewShape.rectTransform, false);
        brightRt.anchorMin = new Vector2(0.0f, 0.0f);
        brightRt.anchorMax = new Vector2(1.0f, 1.0f);
        brightRt.pivot = new Vector2(0.5f, 0.5f);
        brightRt.anchoredPosition = Vector2.zero;
        brightRt.sizeDelta = Vector2.zero;
        viewBrightImage = brightGo.AddComponent<RawImage>();
        viewBrightImage.texture = mapImage.texture;
        viewBrightImage.uvRect = mapImage.uvRect;
        viewBrightImage.color = mapImageColor;
        if (toneMaterial != null) viewBrightImage.material = toneMaterial;
        viewBrightImage.raycastTarget = false;

        // 마커는 위쪽(+y)을 향한 삼각형. 회전은 RectTransform으로 준다
        float h = markerSize * 0.5f;
        markerPoints[0] = new Vector2(0.0f, h);
        markerPoints[1] = new Vector2(h * 0.7f, -h * 0.7f);
        markerPoints[2] = new Vector2(-h * 0.7f, -h * 0.7f);
        markerShape.SetPoints(markerPoints, 3);
    }

    MinimapShape CreateShape(string objName, Color shapeColor)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = mapImage.gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(mapImageRect, false);
        // 맵 이미지 전체를 덮는 영역으로 두고, 꼭짓점은 중심 기준 로컬 좌표로 넘긴다 (크기 0인 그래픽이 잘리지 않게)
        rt.anchorMin = new Vector2(0.0f, 0.0f);
        rt.anchorMax = new Vector2(1.0f, 1.0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;

        MinimapShape shape = go.AddComponent<MinimapShape>();
        shape.color = shapeColor;
        shape.raycastTarget = false;
        go.SetActive(false);
        return shape;
    }

    void CreateTeamIcons()
    {
        blockIconSprite = MiinimapUI.CreateRoundedSprite(4.0f, 0.0f);
        goalIconSprite = MiinimapUI.CreateRoundedSprite(goalIconSize * 0.5f, 0.0f);

        // 탈출구를 먼저 만들어, 팀 블록이 탈출구에 다가가면 위에 그려지게 한다
        teamIcons[0] = new TeamIcon { team = Team.RedTeam };
        teamIcons[1] = new TeamIcon { team = Team.BlueTeam };
        foreach (TeamIcon icon in teamIcons) icon.goal = CreateGoalIcon(icon.team);
        foreach (TeamIcon icon in teamIcons) icon.block = CreateBlockIcon(icon.team);
    }

    Color TeamColor(Team team) => team == Team.RedTeam ? redTeamColor : blueTeamColor;

    // 팀 색 동그라미 안의 깃발
    RectTransform CreateGoalIcon(Team team)
    {
        float size = goalIconSize;
        RectTransform icon = CreateIconPart("MinimapGoal_" + team, mapImageRect, goalIconSprite, markerOutlineColor, Vector2.one * size);
        CreateIconPart("Line", icon, goalIconSprite, iconLineColor, Vector2.one * (size * 0.89f));
        CreateIconPart("Fill", icon, goalIconSprite, TeamColor(team), Vector2.one * (size * 0.75f));

        float unit = size / 28.0f;
        CreateIconPart("Pole", icon, null, iconLineColor, new Vector2(1.8f, 13.0f) * unit).anchoredPosition = new Vector2(-3.1f, 0.5f) * unit;
        MinimapShape flag = CreateShape("Flag", iconLineColor);
        flag.rectTransform.SetParent(icon, false);
        flag.SetPoints(new[] { new Vector2(-2.2f, 7.0f) * unit, new Vector2(6.0f, 3.5f) * unit, new Vector2(-2.2f, 0.0f) * unit }, 3);
        flag.gameObject.SetActive(true);

        icon.gameObject.SetActive(false);
        return icon;
    }

    // 팀 색 네모 안의 십자
    RectTransform CreateBlockIcon(Team team)
    {
        float size = teamBlockIconSize;
        RectTransform icon = CreateIconPart("MinimapBlock_" + team, mapImageRect, blockIconSprite, markerOutlineColor, Vector2.one * size);
        CreateIconPart("Line", icon, blockIconSprite, iconLineColor, Vector2.one * (size * 0.86f));
        float inner = size * 0.64f;
        CreateIconPart("Fill", icon, blockIconSprite, TeamColor(team), Vector2.one * inner);
        CreateIconPart("CrossV", icon, null, iconLineColor, new Vector2(size * 0.13f, inner));
        CreateIconPart("CrossH", icon, null, iconLineColor, new Vector2(inner, size * 0.13f));

        icon.gameObject.SetActive(false);
        return icon;
    }

    RectTransform CreateIconPart(string objName, RectTransform parent, Sprite sprite, Color partColor, Vector2 size)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.layer = mapImage.gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        // 동그라미는 통째로 줄이고, 네모는 모서리 크기를 지킨다
        image.type = sprite == blockIconSprite && sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        image.color = partColor;
        image.raycastTarget = false;
        return rt;
    }

    // 팀 블록은 맵이 만들어진 뒤에 생기므로 있을 때만 표시한다
    void UpdateTeamIcons()
    {
        foreach (TeamIcon icon in teamIcons)
        {
            BlockObject block = Gamemanager.Inst.GetTeamBlock(icon.team);
            PlaceIcon(icon.block, block != null, block != null ? block.transform.position : Vector3.zero);
            bool hasGoal = VictoryDecision.TryGetGoalBounds(icon.team, out Bounds goal);
            PlaceIcon(icon.goal, hasGoal, goal.center);
        }
    }

    // 가장자리에서 아이콘이 잘리지 않게 안쪽으로 민다. 확대해서 보이지 않는 곳에 있으면 그 방향 가장자리에 작게 붙는다
    void PlaceIcon(RectTransform icon, bool visible, Vector3 world)
    {
        if (icon.gameObject.activeSelf != visible) icon.gameObject.SetActive(visible);
        if (!visible) return;
        Vector2 half = mapImageRect.rect.size * 0.5f;
        Vector2 pos = WorldToMinimap(world);
        bool isOutside = Mathf.Abs(pos.x) > half.x || Mathf.Abs(pos.y) > half.y;
        float scale = isOutside ? outsideIconScale : 1.0f;
        icon.localScale = Vector3.one * scale;
        Vector2 limit = half - icon.sizeDelta * (scale * 0.5f);
        icon.anchoredPosition = new Vector2(Mathf.Clamp(pos.x, -limit.x, limit.x), Mathf.Clamp(pos.y, -limit.y, limit.y));
    }

    void UpdatePlayerOverlay()
    {
        PlayerController player = Gamemanager.Inst.currentPlayer;
        if (player != trackedPlayer)
        {
            trackedPlayer = player;
            trackedCamera = player != null ? player.GetComponentInChildren<Camera>() : null;
        }

        if (trackedPlayer == null)
        {
            // 캐릭터가 없는 지시자: 마커 없이 지정한 시야 카메라(지시자 카메라)의 영역만 그린다
            if (viewCameraOverride != null)
            {
                if (markerShape.gameObject.activeSelf) markerShape.gameObject.SetActive(false);
                UpdateViewShape(viewGroundY);
                return;
            }
            SetOverlayActive(false);
            return;
        }
        SetOverlayActive(true);
        viewGroundY = trackedPlayer.transform.position.y;

        // 마커: 캐릭터 위치와 Y축 회전 (CharacterCamera가 캐릭터 루트의 Y축을 돌린다)
        Transform playerTr = trackedPlayer.transform;
        Vector2 markerPos = WorldToMinimap(playerTr.position);
        Vector2 half = mapImageRect.rect.size * 0.5f;
        markerPos.x = Mathf.Clamp(markerPos.x, -half.x, half.x);
        markerPos.y = Mathf.Clamp(markerPos.y, -half.y, half.y);
        RectTransform markerRt = markerShape.rectTransform;
        markerRt.anchoredPosition = markerPos;
        markerRt.localRotation = Quaternion.Euler(0.0f, 0.0f, -playerTr.eulerAngles.y);

        if (viewCameraOverride != null) UpdateViewShape(playerTr.position.y);
        else UpdatePerformerView(playerTr.position);
    }

    // 수행자: 내 캐릭터를 가운데에 둔 네모. 지시자 시야처럼 맵 영역 밖으로 나가지 않게 안쪽으로 민다
    void UpdatePerformerView(Vector3 playerPos)
    {
        if (isZoomed || trackedCamera == null || !trackedCamera.isActiveAndEnabled)
        {
            SetViewActive(false);
            return;
        }
        SetViewActive(true);

        Vector2 half = new Vector2(performerViewHeight * trackedCamera.aspect, performerViewHeight) * 0.5f;
        half = Vector2.Min(half, MapSize * 0.5f);
        float x = Mathf.Clamp(playerPos.x, mapMin.x + half.x, mapMax.x - half.x);
        float z = Mathf.Clamp(playerPos.z, mapMin.y + half.y, mapMax.y - half.y);

        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = viewportCorners[i] * 2.0f - Vector2.one;
            viewPoints[i] = WorldToMinimap(new Vector3(x + half.x * corner.x, 0.0f, z + half.y * corner.y));
        }
        viewShape.SetPoints(viewPoints, 4);
        viewLineShape.SetPoints(viewPoints, 4);
    }

    // 지시자 카메라 화면 네 모서리의 광선을 캐릭터 발 높이 평면과 교차시켜, 실제 화면에 담기는 바닥 영역을 그린다
    void UpdateViewShape(float groundY)
    {
        Camera viewCamera = viewCameraOverride;
        if (isZoomed || viewCamera == null || !viewCamera.isActiveAndEnabled)
        {
            SetViewActive(false);
            return;
        }
        SetViewActive(true);

        Vector2 size = MapSize;
        // 지평선 위를 보는 모서리는 바닥과 만나지 않으므로 맵 대각선 거리에서 자른다 (밖으로 나간 부분은 Mask가 자른다)
        float maxDist = size.magnitude;

        for (int i = 0; i < 4; i++)
        {
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(viewportCorners[i].x, viewportCorners[i].y, 0.0f));
            Vector3 hitPoint;
            float t = ray.direction.y < -0.0001f ? (groundY - ray.origin.y) / ray.direction.y : -1.0f;
            if (t > 0.0f && t < maxDist)
            {
                hitPoint = ray.origin + ray.direction * t;
            }
            else
            {
                Vector3 flat = new Vector3(ray.direction.x, 0.0f, ray.direction.z);
                if (flat.sqrMagnitude < 0.0001f)
                {
                    flat = new Vector3(viewCamera.transform.forward.x, 0.0f, viewCamera.transform.forward.z);
                }
                hitPoint = ray.origin + flat.normalized * maxDist;
            }
            viewPoints[i] = WorldToMinimap(hitPoint);
        }

        viewShape.SetPoints(viewPoints, 4);
        viewLineShape.SetPoints(viewPoints, 4);
    }

    void SetOverlayActive(bool active)
    {
        if (markerShape.gameObject.activeSelf != active) markerShape.gameObject.SetActive(active);
        if (!active) SetViewActive(false);
    }

    // 확대하면 보이는 곳이 모두 시야 안이므로 시야 네모를 그리지 않는다
    // 시야가 보일 때만 맵을 어둡게 한다. 시야가 없으면(캐릭터 생성 전 등) 맵 전체를 원래 밝기로 둔다
    void SetViewActive(bool active)
    {
        if (viewShape.gameObject.activeSelf != active) viewShape.gameObject.SetActive(active);
        if (viewLineShape.gameObject.activeSelf != active) viewLineShape.gameObject.SetActive(active);
        Color tint = active ? mapImageColor * outsideViewTint : mapImageColor;
        if (mapImage.color != tint) mapImage.color = tint;
    }

    /// <summary>
    /// 월드 좌표 → 미니맵 이미지 로컬 좌표 (이미지 중심이 원점)
    /// </summary>
    Vector2 WorldToMinimap(Vector3 world)
    {
        Vector2 rectSize = mapImageRect.rect.size;
        return new Vector2((world.x - shownCenter.x) / shownSize.x * rectSize.x, (world.z - shownCenter.y) / shownSize.y * rectSize.y);
    }

    #endregion
}
