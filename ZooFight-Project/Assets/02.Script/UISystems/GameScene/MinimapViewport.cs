using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 고정형 미니맵. 맵 전체를 위에서 내려다본 이미지 위에 내 캐릭터의 위치·방향과 게임 카메라의 시야 범위를 표시한다.
/// - minimapCamera는 맵 영역(mapMin~mapMax)에 맞춰 한 번 배치하고 이후 움직이지 않는다
/// - 렌더 텍스처는 미니맵 이미지의 실제 픽셀 크기에 맞춰 만들고, 크기가 바뀔 때만 다시 만든다
/// - 마커와 시야는 월드 좌표 → 맵 영역 기준 0~1 → 미니맵 이미지 로컬 좌표 한 경로로만 변환한다
/// </summary>
public class MinimapViewport : MonoBehaviour
{
    // 예전 구조(마우스로 움직이는 시점 카메라와 그 화면)의 참조. 새 시야 표시로 대체되어 시작할 때 끈다
    public Camera playerCamera;             // 뷰포트용 카메라 (확대된 카메라) - 사용하지 않음
    public Camera minimapCamera;        // 전체맵용 카메라 (축소된 카메라)
    public RectTransform viewportRect;  // 예전 뷰포트 이미지 RectTransform - 사용하지 않음
    public RectTransform minimapRect;  // 미니맵 표시 영역(Mask) RectTransform

    [Header("Map Area (World XZ)")]
    // 플레이 가능 영역. 기본값은 맵 데이터(Resources/MapData/Map1~5) 블록 범위 x 0.5~60, z 0.5~40에 블록 반 칸을 더한 값
    [SerializeField] private Vector2 mapMin = new Vector2(0.0f, 0.0f);
    [SerializeField] private Vector2 mapMax = new Vector2(60.5f, 40.5f);

    [Header("Display")]
    [SerializeField] private RawImage mapImage;     // 비어 있으면 minimapCamera의 텍스처를 표시하는 RawImage를 찾는다
    [SerializeField] private Color markerColor = new Color(1.0f, 0.85f, 0.2f, 1.0f);
    [SerializeField] private Color viewColor = new Color(1.0f, 1.0f, 1.0f, 0.25f);
    [SerializeField] private float markerSize = 14.0f;  // 미니맵 이미지 기준 크기

    RectTransform mapImageRect;
    RenderTexture minimapTexture;
    Vector2Int textureSize;
    Vector2 lastParentSize;
    float lastScaleFactor;
    Canvas rootCanvas;

    MinimapShape viewShape;
    MinimapShape markerShape;
    readonly Vector2[] viewPoints = new Vector2[4];
    readonly Vector2[] markerPoints = new Vector2[3];
    static readonly Vector2[] viewportCorners =
    {
        new Vector2(0.0f, 0.0f), new Vector2(1.0f, 0.0f), new Vector2(1.0f, 1.0f), new Vector2(0.0f, 1.0f)
    };

    // 내 캐릭터와 그 게임 카메라 (캐릭터가 바뀌면 다시 찾는다)
    PlayerController trackedPlayer;
    Camera trackedCamera;

    bool isReady = false;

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
        rootCanvas = mapImage.canvas != null ? mapImage.canvas.rootCanvas : null;

        DisableLegacyViewport();
        PlaceMinimapCamera();
        CreateShapes();
        RefreshLayout(true);

        isReady = true;
    }

    private void Update()
    {
        if (!isReady) return;

        RefreshLayout(false);
        UpdatePlayerOverlay();
    }

    private void OnDestroy()
    {
        ReleaseTexture();
    }

    #region 맵 이미지와 카메라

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

    // 맵 영역 중심 위에서 바로 아래를 내려다보도록 한 번 배치한다 (월드 +z가 미니맵 위쪽)
    void PlaceMinimapCamera()
    {
        Vector2 size = MapSize;
        Vector2 center = (mapMin + mapMax) * 0.5f;

        Transform camTr = minimapCamera.transform;
        camTr.position = new Vector3(center.x, camTr.position.y, center.y);
        camTr.rotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);

        minimapCamera.orthographic = true;
        minimapCamera.orthographicSize = size.y * 0.5f;
    }

    // 미니맵 이미지를 맵 비율로 부모 영역 안에 맞추고, 렌더 텍스처를 그 픽셀 크기로 맞춘다
    void RefreshLayout(bool force)
    {
        RectTransform parent = mapImageRect.parent as RectTransform;
        if (parent == null) return;

        Vector2 parentSize = parent.rect.size;
        float scaleFactor = rootCanvas != null ? rootCanvas.scaleFactor : 1.0f;
        if (!force && parentSize == lastParentSize && Mathf.Approximately(scaleFactor, lastScaleFactor)) return;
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
        mapImage.uvRect = new Rect(0.0f, 0.0f, 1.0f, 1.0f);

        Vector2Int pixelSize = new Vector2Int(
            Mathf.Max(16, Mathf.RoundToInt(width * scaleFactor)),
            Mathf.Max(16, Mathf.RoundToInt(height * scaleFactor)));
        if (minimapTexture == null || pixelSize != textureSize)
        {
            CreateTexture(pixelSize);
        }

        // 텍스처 크기를 반올림했으므로 카메라 비율은 맵 비율로 직접 맞춘다
        minimapCamera.aspect = mapAspect;
    }

    void CreateTexture(Vector2Int pixelSize)
    {
        ReleaseTexture();

        minimapTexture = new RenderTexture(pixelSize.x, pixelSize.y, 16);
        minimapTexture.name = "MinimapRuntimeTexture";
        minimapTexture.Create();
        textureSize = pixelSize;

        minimapCamera.targetTexture = minimapTexture;
        mapImage.texture = minimapTexture;
    }

    void ReleaseTexture()
    {
        if (minimapTexture == null) return;

        if (minimapCamera != null && minimapCamera.targetTexture == minimapTexture)
        {
            minimapCamera.targetTexture = null;
        }
        minimapTexture.Release();
        Destroy(minimapTexture);
        minimapTexture = null;
    }

    Vector2 MapSize => new Vector2(Mathf.Max(0.01f, mapMax.x - mapMin.x), Mathf.Max(0.01f, mapMax.y - mapMin.y));

    #endregion

    #region 플레이어 마커와 시야

    void CreateShapes()
    {
        // 시야를 먼저 만들어 마커가 위에 그려지게 한다
        viewShape = CreateShape("MinimapView", viewColor);
        markerShape = CreateShape("MinimapPlayerMarker", markerColor);

        // 마커는 위쪽(+y)을 향한 삼각형. 회전은 RectTransform으로 준다
        float h = markerSize * 0.5f;
        markerPoints[0] = new Vector2(0.0f, h);
        markerPoints[1] = new Vector2(h * 0.7f, -h * 0.7f);
        markerPoints[2] = new Vector2(-h * 0.7f, -h * 0.7f);
        markerShape.SetPoints(markerPoints, 3);
    }

    MinimapShape CreateShape(string objName, Color shapeColor)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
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
            SetOverlayActive(false);
            return;
        }
        SetOverlayActive(true);

        // 마커: 캐릭터 위치와 Y축 회전 (CharacterCamera가 캐릭터 루트의 Y축을 돌린다)
        Transform playerTr = trackedPlayer.transform;
        Vector2 markerPos = WorldToMinimap(playerTr.position);
        Vector2 half = mapImageRect.rect.size * 0.5f;
        markerPos.x = Mathf.Clamp(markerPos.x, -half.x, half.x);
        markerPos.y = Mathf.Clamp(markerPos.y, -half.y, half.y);
        RectTransform markerRt = markerShape.rectTransform;
        markerRt.anchoredPosition = markerPos;
        markerRt.localRotation = Quaternion.Euler(0.0f, 0.0f, -playerTr.eulerAngles.y);

        UpdateViewShape(playerTr.position.y);
    }

    // 게임 카메라 화면 네 모서리의 광선을 캐릭터 발 높이 평면과 교차시켜, 실제 화면에 담기는 바닥 영역을 그린다
    void UpdateViewShape(float groundY)
    {
        if (trackedCamera == null || !trackedCamera.isActiveAndEnabled)
        {
            viewShape.gameObject.SetActive(false);
            return;
        }
        viewShape.gameObject.SetActive(true);

        Vector2 size = MapSize;
        // 지평선 위를 보는 모서리는 바닥과 만나지 않으므로 맵 대각선 거리에서 자른다 (밖으로 나간 부분은 Mask가 자른다)
        float maxDist = size.magnitude;

        for (int i = 0; i < 4; i++)
        {
            Ray ray = trackedCamera.ViewportPointToRay(new Vector3(viewportCorners[i].x, viewportCorners[i].y, 0.0f));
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
                    flat = new Vector3(trackedCamera.transform.forward.x, 0.0f, trackedCamera.transform.forward.z);
                }
                hitPoint = ray.origin + flat.normalized * maxDist;
            }
            viewPoints[i] = WorldToMinimap(hitPoint);
        }

        viewShape.SetPoints(viewPoints, 4);
    }

    void SetOverlayActive(bool active)
    {
        if (markerShape.gameObject.activeSelf != active) markerShape.gameObject.SetActive(active);
        if (!active && viewShape.gameObject.activeSelf) viewShape.gameObject.SetActive(false);
    }

    /// <summary>
    /// 월드 좌표 → 미니맵 이미지 로컬 좌표 (이미지 중심이 원점)
    /// </summary>
    Vector2 WorldToMinimap(Vector3 world)
    {
        Vector2 size = MapSize;
        float u = (world.x - mapMin.x) / size.x;
        float v = (world.z - mapMin.y) / size.y;
        Vector2 rectSize = mapImageRect.rect.size;
        return new Vector2((u - 0.5f) * rectSize.x, (v - 0.5f) * rectSize.y);
    }

    #endregion
}
