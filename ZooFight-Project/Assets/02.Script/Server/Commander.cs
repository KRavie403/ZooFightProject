using System.Collections.Generic;
using BackEnd.Tcp;
using Protocol;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 지시자 역할.
/// - 지시자 시점: 캐릭터 카메라와 캐릭터 입력을 끄고, 씬의 Main Camera(위에서 내려다보는 시점, CameraMovement)를 쓴다.
///   미니맵 시야는 그 카메라가 보는 영역으로 바꾼다. 정식 매치의 지시자(캐릭터 없음)와 싱글 테스트 F1이 같이 쓴다
/// - 블록 지시: 지시자 시점에서 블록을 누르고 움직일 방향으로 끌었다 놓으면 BlockOrderMessage를 보낸다.
///   방향은 동서남북 중 가장 가까운 쪽으로 맞춘다
/// - 지시 표시: 같은 팀 클라이언트(WorldManager가 검증 후 ShowOrder 호출)와 지시자 본인에게 지시를 표시한다. 지시자 시점은 블록 윗면의 코너 브래킷과 화살표, 수행자 시점은 블록 아웃라인과 블록 위에 띄운 화살표.
/// - 팀 블록 안내: 게임을 시작할 때 수행자에게 자기 팀 블록의 위치를 같은 표시(노란색)로 잠깐 보여 준다(ShowTeamBlock). 블록이 화면 밖이면 화면 가장자리에서 방향을 가리킨다
///   지시자마다 하나만 보이고(새 지시가 이전 지시를 대신한다) orderShowTime이 지나면 사라진다
/// 씬에 배치하지 않고 처음 필요할 때 GetOrCreate로 만든다 (게임 씬과 함께 사라진다)
/// </summary>
public class Commander : MonoBehaviour
{
    public static Commander Inst;

    // 지시 표시가 남아 있는 시간(초)
    const float orderShowTime = 10.0f;
    // 이만큼(월드 거리) 끌어야 방향 지시로 본다
    const float minDragDistance = 0.5f;
    // 표시 이미지 (Resources/Commander/BlockOrderMarker.png를 Sprite Editor로 자른 스프라이트, 글로우 포함)
    const string markerSpritePath = "Commander/BlockOrderMarker";
    // 브래킷 스프라이트에서 글로우를 뺀 브래킷 한 변의 길이(픽셀)와, 화살표의 글로우를 뺀 크기(픽셀). 스프라이트는 100픽셀이 1유닛
    const float bracketSpriteArmPixels = 85.0f;
    const float arrowSpritePixels = 187.0f;
    const float spritePixelsPerUnit = 100.0f;
    // 블록 테두리 여백, 블록 윗면 위로 띄우는 높이
    const float markerMargin = 0.15f;
    const float markerHeight = 0.05f;
    // 코너 브래킷 한 변의 길이: 블록 짧은 변 길이의 비율 (너무 짧거나 길지 않게 자른다). 비율이 깨지지 않게 가로세로 같은 배율로 줄인다
    const float bracketRatio = 0.3f;
    const float bracketMinLength = 0.2f;
    const float bracketMaxLength = 0.5f;
    // 화살표: 브래킷 바깥으로 띄우는 거리, 크기(글로우 제외)
    const float arrowGap = 0.2f;
    const float arrowSize = 0.85f;
    // 화살표 바운스: 가리키는 방향으로 튀는 거리와 한 번 튀는 시간(초)
    const float arrowBounceDistance = 0.12f;
    const float arrowBouncePeriod = 0.7f;
    // 수행자 표시: 블록 아웃라인 두께, 블록 위에 띄우는 화살표의 크기와 블록 윗면에서의 간격
    const string outlineShaderPath = "Commander/BlockOutline";
    const string outlineMaskShaderPath = "Commander/BlockOutlineMask";
    const float outlineWidth = 0.04f;
    const float performerArrowSize = 0.7f;
    const float performerArrowGap = 0.25f;
    static readonly Color outlineColor = new Color(0.25f, 0.92f, 0.9f, 1.0f);

    // 시작할 때 팀 블록 안내: 보여 주는 시간(초), 색, 화살표 이미지(시작 카운트 숫자처럼 노란색 바탕에 남색 외곽선)
    const float teamBlockShowTime = 3.0f;
    const string teamBlockArrowPath = "Commander/TeamBlockArrow";
    static readonly Color teamBlockColor = new Color(1.0f, 0.784f, 0.157f, 1.0f);
    // 블록이 화면 밖일 때 화살표를 두는 화면 가장자리 여백(0~1)과 카메라 앞 거리. 캐릭터보다 가까이 두어 캐릭터, 벽, 블록에 가리지 않게 한다
    const float edgeMargin = 0.12f;
    const float edgeArrowDistance = 0.4f;
    const float edgeArrowScale = 0.08f;

    bool isCommanderView = false;
    public bool IsCommanderView => isCommanderView;

    // 누른 블록 (놓을 때 방향을 정해 지시한다)
    BlockObject pressedBlock = null;
    Vector3 pressPoint;

    class OrderMarker
    {
        public GameObject root;
        public GameObject block;
        public Vector3 dir;
        public float endTime;
        // 바운스할 화살표와 그 기본 위치(표시 오브젝트 기준), 표시 시작 시간
        public Transform arrow;
        public Vector3 arrowBase;
        public float startTime;
        // 수행자 표시인지 (화살표가 카메라를 바라보고, 카메라 기준 방향으로 돌아간다)
        public bool isPerformerMarker;
        // 시작할 때 보여 주는 팀 블록 안내인지 (노란색, 화살표가 블록을 가리킨다)
        public bool isTeamBlock;
        public Vector3 arrowScale;
        // 수행자 아웃라인 메시와 그 메시를 가져온 블록 렌더러 (아웃라인을 매 프레임 렌더러 위치에 맞춘다)
        public readonly List<Transform> outlines = new List<Transform>();
        public readonly List<Transform> outlineSources = new List<Transform>();
    }
    readonly Dictionary<SessionId, OrderMarker> markers = new Dictionary<SessionId, OrderMarker>();
    // 이름별 표시 스프라이트 (Arrow_Up/Down/Left/Right, Bracket_TL/TR/BL/BR). 처음 쓸 때 불러온다
    static Dictionary<string, Sprite> markerSprites = null;
    // 수행자 표시의 아웃라인 재질 (처음 쓸 때 만든다)
    Material outlineMaterial = null;
    Material outlineMaskMaterial = null;
    MaterialPropertyBlock outlineProperties = null;

    public static Commander GetOrCreate()
    {
        if (Inst == null)
        {
            Inst = new GameObject("Commander").AddComponent<Commander>();
        }
        return Inst;
    }

    private void Awake()
    {
        if (Inst != null && Inst != this)
        {
            Destroy(this);
            return;
        }
        Inst = this;
    }

    private void OnDestroy()
    {
        if (Inst == this) Inst = null;
        if (outlineMaterial != null) Destroy(outlineMaterial);
        if (outlineMaskMaterial != null) Destroy(outlineMaskMaterial);
    }

    #region 지시자 시점
    /// <summary>
    /// 지시자 시점과 수행자 시점을 바꾸는 함수. 지시자 시점에서는 블록 지시 입력도 켠다
    /// </summary>
    public void SetCommanderView(bool isCommander)
    {
        isCommanderView = isCommander;
        pressedBlock = null;

        // 내 캐릭터 카메라 (depth 0). 끄면 depth -1인 씬의 Main Camera가 보인다. 지시자(캐릭터 없음)는 없다
        PlayerController player = Gamemanager.Inst != null ? Gamemanager.Inst.currentPlayer : null;
        Camera playerCamera = player != null ? player.GetComponentInChildren<Camera>(true) : null;
        if (playerCamera != null)
        {
            playerCamera.enabled = !isCommander;
        }

        // 지시자 카메라 이동(CameraMovement: 방향키, W/A/S/D, 화면 끝 마우스)은 지시자일 때만 켠다
        // 수행자일 때 켜 두면 캐릭터를 W/A/S/D로 움직이는 동안 보이지 않는 Main Camera도 같이 움직인다
        Camera commanderCamera = FindCommanderCamera();
        if (commanderCamera != null)
        {
            CameraMovement movement = commanderCamera.GetComponent<CameraMovement>();
            if (movement != null) movement.enabled = isCommander;
        }
        SetScreenCameraDrawing(isCommander || playerCamera == null);
        if (commanderCamera == null && isCommander)
        {
            Debug.LogWarning("지시자 시점 카메라(CameraMovement가 있는 화면 카메라)를 찾지 못했습니다.");
        }

        // 미니맵 시야 표시: 지시자는 Main Camera가 보는 영역, 수행자는 내 캐릭터 주변 네모
        MinimapViewport minimap = FindObjectOfType<MinimapViewport>(true);
        if (minimap != null)
        {
            minimap.SetViewCamera(isCommander ? commanderCamera : null);
        }

        // 캐릭터 입력: 클라이언트 입력(ClientInputManager)과 이동 키 메시지(InputManager)
        ClientInputManager clientInput = FindObjectOfType<ClientInputManager>();
        if (clientInput != null)
        {
            clientInput.enabled = !isCommander;
        }
        InputManager keyInput = FindObjectOfType<InputManager>();
        if (keyInput != null)
        {
            keyInput.enabled = !isCommander;
        }

        // 보이는 지시 표시를 새 시점에 맞는 모양으로 다시 만든다
        foreach (OrderMarker marker in markers.Values)
        {
            if (marker.block == null) continue;
            if (marker.root != null) Destroy(marker.root);
            BuildMarker(marker);
            UpdateMarkerPosition(marker);
        }

        Debug.Log($"역할 시점: {(isCommander ? "지시자" : "수행자")}");
    }

    // 그리기를 멈춘 카메라와 원래 그리던 레이어
    static Camera pausedCamera = null;
    static int pausedMask = 0;

    /// <summary>
    /// 지시자 카메라(Main Camera)가 맵을 그릴지 정한다. 수행자 화면에서는 내 캐릭터 카메라가 위에 덮어 그려 보이지 않는데도 맵 전체를 한 번 더 그린다.
    /// 카메라를 끄면 Camera.main과 FindCommanderCamera가 찾지 못하므로, 켜 둔 채 그릴 레이어만 비운다
    /// </summary>
    public static void SetScreenCameraDrawing(bool isDrawing)
    {
        if (isDrawing)
        {
            if (pausedCamera != null) pausedCamera.cullingMask = pausedMask;
            pausedCamera = null;
            return;
        }
        Camera screenCamera = FindCommanderCamera();
        if (pausedCamera != null || screenCamera == null) return;
        pausedCamera = screenCamera;
        pausedMask = screenCamera.cullingMask;
        screenCamera.cullingMask = 0;
    }

    /// <summary>
    /// 화면에 그리는(렌더 텍스처가 없는) CameraMovement 카메라. 미니맵용 Minimap Main Camera는 제외한다
    /// </summary>
    public static Camera FindCommanderCamera()
    {
        foreach (CameraMovement movement in FindObjectsOfType<CameraMovement>())
        {
            Camera cam = movement.GetComponent<Camera>();
            if (cam != null && cam.enabled && cam.targetTexture == null)
            {
                return cam;
            }
        }
        return null;
    }
    #endregion

    #region 블록 지시 입력
    private void Update()
    {
        UpdateOrderInput();
    }

    void UpdateOrderInput()
    {
        if (isCommanderView == false || Gamemanager.Inst == null)
        {
            return;
        }
        if (Gamemanager.Inst.GetGameState() != Gamemanager.GameState.InGame || Gamemanager.Inst.IsGameEnd || MenuUI.IsOpen)
        {
            pressedBlock = null;
            return;
        }

        Camera cam = FindCommanderCamera();
        if (cam == null)
        {
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            pressedBlock = null;
            // UI(미니맵, 버튼 등) 위를 누른 것은 지시가 아니다
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }
            pressedBlock = PickBlock(cam.ScreenPointToRay(Input.mousePosition), out pressPoint);
        }
        else if (Input.GetMouseButtonUp(0) && pressedBlock != null)
        {
            BlockObject block = pressedBlock;
            pressedBlock = null;

            if (GetDragDirection(cam.ScreenPointToRay(Input.mousePosition), pressPoint, out int dirX, out int dirZ))
            {
                SendOrder(block, dirX, dirZ);
            }
        }
    }

    /// <summary>
    /// 광선이 맞은 블록과 맞은 위치. 블록이 아니면 null
    /// </summary>
    public static BlockObject PickBlock(Ray ray, out Vector3 point)
    {
        point = Vector3.zero;
        if (Physics.Raycast(ray, out RaycastHit hit, 500.0f))
        {
            BlockObject block = hit.collider.GetComponentInParent<BlockObject>();
            if (block != null && block.BlockId >= 0)
            {
                point = hit.point;
                return block;
            }
        }
        return null;
    }

    /// <summary>
    /// 누른 위치(pressPoint) 높이의 수평면에서 놓은 위치까지 끈 방향을 동서남북 중 가장 가까운 쪽으로 맞추는 함수.
    /// 끈 거리가 minDragDistance보다 짧으면 false
    /// </summary>
    public static bool GetDragDirection(Ray releaseRay, Vector3 pressPoint, out int dirX, out int dirZ)
    {
        dirX = 0;
        dirZ = 0;
        Plane plane = new Plane(Vector3.up, pressPoint);
        if (plane.Raycast(releaseRay, out float enter) == false)
        {
            return false;
        }
        Vector3 drag = releaseRay.GetPoint(enter) - pressPoint;
        drag.y = 0.0f;
        if (drag.magnitude < minDragDistance)
        {
            return false;
        }
        if (Mathf.Abs(drag.x) >= Mathf.Abs(drag.z)) dirX = drag.x > 0.0f ? 1 : -1;
        else dirZ = drag.z > 0.0f ? 1 : -1;
        return true;
    }

    void SendOrder(BlockObject block, int dirX, int dirZ)
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        if (match == null)
        {
            return;
        }
        SessionId mySession = match.GetMySessionId();

        // 다른 클라이언트는 WorldManager에서 같은 팀일 때 표시한다. 내 지시는 바로 표시한다 (서버가 돌려보낸 내 메시지는 무시한다)
        match.SendDataToInGame<BlockOrderMessage>(new BlockOrderMessage(mySession, block.BlockId, dirX, dirZ));
        ShowOrder(mySession, block.gameObject, new Vector3(dirX, 0.0f, dirZ));
        Debug.Log($"블록 지시: 블록 {block.BlockId}, 방향 ({dirX}, {dirZ})");
    }
    #endregion

    #region 지시 표시
    /// <summary>
    /// 지시자 commander의 블록 지시를 표시하는 함수. 같은 지시자의 이전 지시는 지운다
    /// </summary>
    public void ShowOrder(SessionId commander, GameObject block, Vector3 dir)
    {
        RemoveOrder(commander);
        if (block == null)
        {
            return;
        }

        OrderMarker marker = new OrderMarker();
        marker.block = block;
        marker.dir = dir.normalized;
        marker.endTime = Time.time + orderShowTime;
        marker.startTime = Time.time;
        BuildMarker(marker);
        markers[commander] = marker;
        UpdateMarkerPosition(marker);
    }

    /// <summary>
    /// 수행자에게 자기 팀 블록의 위치를 teamBlockShowTime 동안 보여 주는 함수. 게임을 시작할 때 각 클라이언트가 부른다 (메시지는 보내지 않는다)
    /// </summary>
    public void ShowTeamBlock()
    {
        PlayerController player = Gamemanager.Inst.currentPlayer;
        if (isCommanderView || player == null) return;
        BlockObject block = Gamemanager.Inst.GetTeamBlock(player.myTeam);
        if (block == null) return;

        // 수행자의 세션은 지시를 보내지 않으므로 지시자의 표시와 겹치지 않는다
        SessionId mySession = BackEndMatchManager.GetInstance().GetMySessionId();
        RemoveOrder(mySession);
        OrderMarker marker = new OrderMarker();
        marker.block = block.gameObject;
        marker.isTeamBlock = true;
        marker.startTime = Time.time;
        marker.endTime = Time.time + teamBlockShowTime;
        BuildMarker(marker);
        markers[mySession] = marker;
        UpdateMarkerPosition(marker);
    }

    void RemoveOrder(SessionId commander)
    {
        if (markers.TryGetValue(commander, out OrderMarker marker))
        {
            if (marker.root != null) Destroy(marker.root);
            markers.Remove(commander);
        }
    }

    private void LateUpdate()
    {
        if (markers.Count == 0)
        {
            return;
        }

        List<SessionId> expired = null;
        foreach (var pair in markers)
        {
            OrderMarker marker = pair.Value;
            // 시간이 지났거나 블록이 사라지면 지운다
            if (Time.time >= marker.endTime || marker.block == null || marker.root == null)
            {
                if (expired == null) expired = new List<SessionId>();
                expired.Add(pair.Key);
                continue;
            }
            // 블록이 밀려 움직이면 표시도 따라간다
            UpdateMarkerPosition(marker);
        }

        if (expired != null)
        {
            foreach (SessionId session in expired)
            {
                RemoveOrder(session);
            }
        }
    }

    void UpdateMarkerPosition(OrderMarker marker)
    {
        Bounds bounds = GetBlockBounds(marker.block);
        marker.root.transform.position = new Vector3(bounds.center.x, bounds.max.y + markerHeight, bounds.center.z);
        for (int i = 0; i < marker.outlines.Count; i++)
        {
            Transform source = marker.outlineSources[i];
            if (source == null || marker.outlines[i] == null) continue;
            marker.outlines[i].SetPositionAndRotation(source.position, source.rotation);
            marker.outlines[i].localScale = source.lossyScale;
            // 블록 바닥 높이 (마스크가 바닥 띠를 비워 둘 때 쓴다)
            MeshRenderer outline = marker.outlines[i].GetComponent<MeshRenderer>();
            outline.GetPropertyBlock(outlineProperties);
            outlineProperties.SetFloat("_BottomY", bounds.min.y);
            outline.SetPropertyBlock(outlineProperties);
        }

        if (marker.arrow == null)
        {
            return;
        }

        // 화살표 바운스: 기본 위치에서 가리키는 방향으로 튀었다가 돌아온다 (|sin|이라 돌아오는 순간 튕기듯 꺾인다)
        float bounce = arrowBounceDistance * Mathf.Abs(Mathf.Sin((Time.time - marker.startTime) / arrowBouncePeriod * Mathf.PI));
        if (!marker.isPerformerMarker)
        {
            marker.arrow.localPosition = marker.arrowBase + marker.dir * bounce;
            return;
        }

        // 수행자 화살표: 카메라를 바라보게 세우고, 카메라 기준 방향으로 돌린다 (카메라 앞쪽 = 화면 위, 오른쪽 = 화면 오른쪽)
        Camera cam = GetViewCamera();
        if (cam == null)
        {
            return;
        }
        if (marker.isTeamBlock)
        {
            UpdateTeamBlockArrow(marker, cam, bounce);
            return;
        }
        Vector3 camForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 camRight = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
        float angle = Mathf.Atan2(Vector3.Dot(marker.dir, camRight), Vector3.Dot(marker.dir, camForward)) * Mathf.Rad2Deg;
        marker.arrow.rotation = cam.transform.rotation * Quaternion.Euler(0.0f, 0.0f, -angle);
        marker.arrow.localPosition = marker.arrowBase + marker.arrow.up * bounce;
    }

    /// <summary>
    /// 팀 블록 안내 화살표. 블록이 화면에 있으면 블록 위에서 아래를 가리키고, 화면 밖이면 화면 가장자리에서 블록 쪽을 가리킨다
    /// </summary>
    void UpdateTeamBlockArrow(OrderMarker marker, Camera cam, float bounce)
    {
        Vector3 target = marker.root.transform.position + marker.arrowBase;
        Vector3 view = cam.WorldToViewportPoint(target);
        bool isOnScreen = view.z > 0.0f && view.x > edgeMargin && view.x < 1.0f - edgeMargin
            && view.y > edgeMargin && view.y < 1.0f - edgeMargin;
        if (isOnScreen)
        {
            marker.arrow.localScale = marker.arrowScale;
            marker.arrow.rotation = cam.transform.rotation * Quaternion.Euler(0.0f, 0.0f, 180.0f);
            marker.arrow.localPosition = marker.arrowBase - marker.arrow.up * bounce;
            return;
        }

        // 카메라 기준 방향. 카메라 뒤에 있으면 옆이나 아래를 가리키게 된다
        Vector3 local = cam.transform.InverseTransformPoint(target);
        Vector2 dir = new Vector2(local.x, local.z < 0.0f ? Mathf.Min(local.y, local.z) : local.y);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.down;
        dir.Normalize();

        // 화면 가운데에서 그 방향으로 나가다 여백 테두리와 만나는 곳
        Vector2 edge = new Vector2(dir.x / cam.aspect, dir.y);
        edge *= (0.5f - edgeMargin) / Mathf.Max(Mathf.Abs(edge.x), Mathf.Abs(edge.y));
        marker.arrow.localScale = marker.arrowScale * edgeArrowScale;
        marker.arrow.rotation = cam.transform.rotation * Quaternion.Euler(0.0f, 0.0f, Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg);
        marker.arrow.position = cam.ViewportToWorldPoint(new Vector3(0.5f + edge.x, 0.5f + edge.y, edgeArrowDistance))
            - marker.arrow.up * (bounce * edgeArrowScale);
    }

    /// <summary>
    /// 지금 화면을 그리는 수행자 카메라 (내 캐릭터 카메라, 없으면 Main Camera)
    /// </summary>
    static Camera GetViewCamera()
    {
        PlayerController player = Gamemanager.Inst != null ? Gamemanager.Inst.currentPlayer : null;
        Camera playerCamera = player != null ? player.GetComponentInChildren<Camera>() : null;
        if (playerCamera != null && playerCamera.enabled)
        {
            return playerCamera;
        }
        return Camera.main;
    }

    /// <summary>
    /// 시점에 맞는 표시 오브젝트를 만든다. 위치는 LateUpdate에서 블록을 따라간다
    /// - 지시자 시점(위에서 내려다봄): 블록 윗면의 코너 브래킷과 그 바깥의 방향 화살표
    /// - 수행자 시점(3인칭): 블록 아웃라인과 블록 위에 띄운 방향 화살표
    /// </summary>
    void BuildMarker(OrderMarker marker)
    {
        marker.isPerformerMarker = !isCommanderView;
        marker.outlines.Clear();
        marker.outlineSources.Clear();
        marker.root = marker.isPerformerMarker
            ? BuildPerformerMarker(marker)
            : BuildMarker(marker.block, marker.dir, out marker.arrow);
        if (marker.arrow != null)
        {
            marker.arrowBase = marker.arrow.localPosition;
            marker.arrowScale = marker.arrow.localScale;
        }
    }

    /// <summary>
    /// 수행자 표시: 블록 모양을 따라 감싸는 청록색 아웃라인과 블록 위에 띄운 화살표.
    /// 아웃라인은 블록의 메시마다 BlockOutline 셰이더로 한 번 더 그려 바깥 테두리만 남긴다(둥근 모서리에도 틈이 없다).
    /// 바닥에 묻히는 아래쪽 테두리는 블록 바닥에서 아웃라인 두께만큼 블록 위에 겹쳐 그린다.
    /// 먼저 BlockOutlineMask로 블록이 보이는 픽셀을 스텐실에 표시해, 리본 같은 부속 메시가 있어도 블록 전체의 바깥 윤곽에만 그린다.
    /// 표시 오브젝트의 원점은 블록 윗면 중앙(markerHeight만큼 위)이다
    /// </summary>
    GameObject BuildPerformerMarker(OrderMarker marker)
    {
        GameObject root = new GameObject("BlockOrderMarker");
        if (GetOutlineMaterials())
        {
            if (outlineProperties == null) outlineProperties = new MaterialPropertyBlock();
            foreach (MeshRenderer source in marker.block.GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter filter = source.GetComponent<MeshFilter>();
                if (source.enabled == false || filter == null || filter.sharedMesh == null)
                {
                    continue;
                }
                // 블록이 보이는 픽셀을 표시하는 마스크와, 그 바깥에만 그리는 아웃라인
                CreateOutlineMesh(marker, root.transform, source, filter.sharedMesh, outlineMaskMaterial, "OutlineMask_");
                CreateOutlineMesh(marker, root.transform, source, filter.sharedMesh, outlineMaterial, "Outline_");
            }
        }

        // 화살표: 위쪽 화살표 스프라이트를 블록 위에 띄우고, 방향은 LateUpdate에서 카메라에 맞춰 돌린다
        float arrowScale = performerArrowSize / (arrowSpritePixels / spritePixelsPerUnit);
        marker.arrow = CreateSprite(root.transform, "Arrow_Up", new Vector3(0.0f, performerArrowGap + performerArrowSize * 0.5f, 0.0f), arrowScale);
        if (marker.isTeamBlock && marker.arrow != null)
        {
            Sprite yellowArrow = Resources.Load<Sprite>(teamBlockArrowPath);
            if (yellowArrow != null) marker.arrow.GetComponent<SpriteRenderer>().sprite = yellowArrow;
        }
        return root;
    }

    void CreateOutlineMesh(OrderMarker marker, Transform parent, MeshRenderer source, Mesh mesh, Material material, string prefix)
    {
        GameObject go = new GameObject(prefix + source.name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        Material[] materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
        for (int i = 0; i < materials.Length; i++) materials[i] = material;
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        // 정점을 미는 기준점: 메시 중심
        outlineProperties.Clear();
        outlineProperties.SetVector("_CenterOS", mesh.bounds.center);
        outlineProperties.SetColor("_Color", marker.isTeamBlock ? teamBlockColor : outlineColor);
        renderer.SetPropertyBlock(outlineProperties);
        marker.outlines.Add(go.transform);
        marker.outlineSources.Add(source.transform);
    }

    /// <summary>
    /// 아웃라인과 마스크 재질을 처음 쓸 때 만든다. 셰이더는 Resources 아래에 두어 빌드에도 포함된다
    /// </summary>
    bool GetOutlineMaterials()
    {
        if (outlineMaterial == null)
        {
            outlineMaterial = CreateOutlineMaterial(outlineShaderPath);
        }
        if (outlineMaskMaterial == null)
        {
            outlineMaskMaterial = CreateOutlineMaterial(outlineMaskShaderPath);
        }
        return outlineMaterial != null && outlineMaskMaterial != null;
    }

    static Material CreateOutlineMaterial(string shaderPath)
    {
        Shader shader = Resources.Load<Shader>(shaderPath);
        if (shader == null || shader.isSupported == false)
        {
            Debug.LogError($"블록 지시 아웃라인 셰이더를 쓸 수 없습니다: Resources/{shaderPath}");
            return null;
        }
        Material material = new Material(shader);
        material.SetColor("_Color", outlineColor);
        material.SetFloat("_Width", outlineWidth);
        return material;
    }

    /// <summary>
    /// 지시자 표시: 블록 윗면에 코너 브래킷과 방향 화살표를 놓는다
    /// </summary>
    GameObject BuildMarker(GameObject block, Vector3 dir, out Transform arrow)
    {
        Bounds bounds = GetBlockBounds(block);
        float halfX = bounds.extents.x + markerMargin;
        float halfZ = bounds.extents.z + markerMargin;

        GameObject root = new GameObject("BlockOrderMarker");

        // 코너 브래킷: 네 모서리에 브래킷 바깥 모서리(스프라이트 pivot)를 맞춘다
        float arm = Mathf.Clamp(Mathf.Min(halfX, halfZ) * 2.0f * bracketRatio, bracketMinLength, bracketMaxLength);
        float bracketScale = arm / (bracketSpriteArmPixels / spritePixelsPerUnit);
        CreateSprite(root.transform, "Bracket_TL", new Vector3(-halfX, 0.0f, halfZ), bracketScale);
        CreateSprite(root.transform, "Bracket_TR", new Vector3(halfX, 0.0f, halfZ), bracketScale);
        CreateSprite(root.transform, "Bracket_BL", new Vector3(-halfX, 0.0f, -halfZ), bracketScale);
        CreateSprite(root.transform, "Bracket_BR", new Vector3(halfX, 0.0f, -halfZ), bracketScale);

        // 방향 화살표: 브래킷 바깥에 방향에 맞는 화살표를 놓는다 (위쪽이 +z)
        string arrowName = dir.z > 0.5f ? "Arrow_Up" : dir.z < -0.5f ? "Arrow_Down" : dir.x < 0.0f ? "Arrow_Left" : "Arrow_Right";
        float edge = Mathf.Abs(dir.x) > 0.0f ? halfX : halfZ;
        float arrowScale = arrowSize / (arrowSpritePixels / spritePixelsPerUnit);
        arrow = CreateSprite(root.transform, arrowName, dir * (edge + arrowGap + arrowSize * 0.5f), arrowScale);

        return root;
    }

    /// <summary>
    /// 표시 스프라이트 하나를 블록 윗면과 나란히 눕혀 놓는다 (스프라이트 위쪽이 +z)
    /// </summary>
    Transform CreateSprite(Transform parent, string spriteName, Vector3 localPosition, float scale)
    {
        Sprite sprite = GetMarkerSprite(spriteName);
        if (sprite == null)
        {
            return null;
        }
        GameObject go = new GameObject(spriteName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);
        go.transform.localScale = new Vector3(scale, scale, scale);
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = 1;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    static Sprite GetMarkerSprite(string spriteName)
    {
        if (markerSprites == null)
        {
            markerSprites = new Dictionary<string, Sprite>();
            foreach (Sprite sprite in Resources.LoadAll<Sprite>(markerSpritePath))
            {
                markerSprites[sprite.name] = sprite;
            }
            if (markerSprites.Count == 0)
            {
                Debug.LogError($"블록 지시 표시 이미지를 찾지 못했습니다: Resources/{markerSpritePath}");
                // 다음 지시 때 다시 불러온다
                markerSprites = null;
                return null;
            }
        }
        markerSprites.TryGetValue(spriteName, out Sprite result);
        return result;
    }

    static Bounds GetBlockBounds(GameObject block)
    {
        Renderer[] renderers = block.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(block.transform.position, Vector3.one);
        }
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds;
    }
    #endregion
}
