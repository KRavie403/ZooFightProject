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
/// - 지시 표시: 같은 팀 클라이언트(WorldManager가 검증 후 ShowOrder 호출)와 지시자 본인에게 블록 테두리와 방향 화살표를 그린다.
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
    // 표시 선 두께, 블록 테두리 여백, 블록 윗면 위로 띄우는 높이
    const float markerLineWidth = 0.2f;
    const float markerMargin = 0.15f;
    const float markerHeight = 0.05f;
    // 화살표가 블록 가장자리 밖으로 나가는 길이와 화살촉 크기
    const float arrowLength = 1.2f;
    const float arrowHeadSize = 0.4f;
    // 주황색 바닥과 짙은 갈색 블록 위에서 잘 보이는 흰색
    static readonly Color orderColor = Color.white;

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
    }
    readonly Dictionary<SessionId, OrderMarker> markers = new Dictionary<SessionId, OrderMarker>();
    Material lineMaterial = null;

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
        if (lineMaterial != null) Destroy(lineMaterial);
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
        else if (isCommander)
        {
            Debug.LogWarning("지시자 시점 카메라(CameraMovement가 있는 화면 카메라)를 찾지 못했습니다.");
        }

        // 미니맵 시야 표시: 지시자는 Main Camera가 보는 영역, 수행자는 내 캐릭터 카메라 영역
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

        Debug.Log($"역할 시점: {(isCommander ? "지시자" : "수행자")}");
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
        if (Gamemanager.Inst.GetGameState() != Gamemanager.GameState.InGame || Gamemanager.Inst.IsGameEnd)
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
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 500.0f))
            {
                BlockObject block = hit.collider.GetComponentInParent<BlockObject>();
                if (block != null && block.BlockId >= 0)
                {
                    pressedBlock = block;
                    pressPoint = hit.point;
                }
            }
        }
        else if (Input.GetMouseButtonUp(0) && pressedBlock != null)
        {
            BlockObject block = pressedBlock;
            pressedBlock = null;

            // 누른 높이의 수평면에서 끈 거리와 방향을 잰다
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, pressPoint);
            if (plane.Raycast(ray, out float enter) == false)
            {
                return;
            }
            Vector3 drag = ray.GetPoint(enter) - pressPoint;
            drag.y = 0.0f;
            if (drag.magnitude < minDragDistance)
            {
                return;
            }

            // 동서남북 중 가장 가까운 방향
            int dirX = 0;
            int dirZ = 0;
            if (Mathf.Abs(drag.x) >= Mathf.Abs(drag.z)) dirX = drag.x > 0.0f ? 1 : -1;
            else dirZ = drag.z > 0.0f ? 1 : -1;

            SendOrder(block, dirX, dirZ);
        }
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
        marker.root = BuildMarker(block, marker.dir);
        markers[commander] = marker;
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
    }

    /// <summary>
    /// 블록 윗면에 테두리와 방향 화살표를 그리는 표시 오브젝트를 만든다. 위치는 LateUpdate에서 블록을 따라간다
    /// (새 에셋 없이 LineRenderer로 그린다)
    /// </summary>
    GameObject BuildMarker(GameObject block, Vector3 dir)
    {
        Bounds bounds = GetBlockBounds(block);
        float halfX = bounds.extents.x + markerMargin;
        float halfZ = bounds.extents.z + markerMargin;

        GameObject root = new GameObject("BlockOrderMarker");

        // 블록 테두리
        LineRenderer outline = CreateLine(root.transform, "Outline");
        outline.loop = true;
        outline.positionCount = 4;
        outline.SetPosition(0, new Vector3(-halfX, 0.0f, -halfZ));
        outline.SetPosition(1, new Vector3(-halfX, 0.0f, halfZ));
        outline.SetPosition(2, new Vector3(halfX, 0.0f, halfZ));
        outline.SetPosition(3, new Vector3(halfX, 0.0f, -halfZ));

        // 방향 화살표: 블록 가운데에서 가장자리 밖으로
        float edge = Mathf.Abs(dir.x) > 0.0f ? halfX : halfZ;
        Vector3 tip = dir * (edge + arrowLength);
        Vector3 side = new Vector3(-dir.z, 0.0f, dir.x);
        Vector3 headBase = tip - dir * arrowHeadSize;
        LineRenderer arrow = CreateLine(root.transform, "Arrow");
        arrow.positionCount = 5;
        arrow.SetPosition(0, Vector3.zero);
        arrow.SetPosition(1, tip);
        arrow.SetPosition(2, headBase + side * arrowHeadSize);
        arrow.SetPosition(3, tip);
        arrow.SetPosition(4, headBase - side * arrowHeadSize);

        return root;
    }

    LineRenderer CreateLine(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.widthMultiplier = markerLineWidth;
        line.numCornerVertices = 2;
        line.numCapVertices = 2;
        // 선은 보는 카메라를 향해 그려지므로(기본 정렬) 위에서 보는 지시자와 3인칭 수행자 모두에게 보인다
        line.material = GetLineMaterial();
        line.startColor = orderColor;
        line.endColor = orderColor;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    Material GetLineMaterial()
    {
        if (lineMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            lineMaterial = new Material(shader);
            lineMaterial.color = orderColor;
            if (lineMaterial.HasProperty("_BaseColor")) lineMaterial.SetColor("_BaseColor", orderColor);
        }
        return lineMaterial;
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
