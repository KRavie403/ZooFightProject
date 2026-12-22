using UnityEngine;

/// <summary>
/// 3인칭 카메라가 벽과 블록을 뚫고 들어가지 않게 위치만 보정하는 컴포넌트. CharacterCamera와 같은 오브젝트(CameraPoint)에 붙인다.
/// - 역할 분리: 회전, 마우스 입력, 줌 거리는 CharacterCamera가 Update에서 정한다. 이 컴포넌트는 LateUpdate에서
///   CharacterCamera가 놓은 카메라 위치를 "원하는 위치"로 읽고, 장애물에 막히면 그 앞으로 당긴다. 카메라 회전은 바꾸지 않는다
/// - 검사 시작점: 피벗(CameraPoint)은 캐릭터보다 뒤에 있어 캐릭터가 벽에 붙어 돌면 피벗이 먼저 벽 안에 들어간다.
///   그래서 캐릭터 몸 중심의 피벗 높이 지점에서 카메라 위치까지 SphereCast한다(피벗과 카메라 사이를 포함한다)
/// - 장애물에 가까워지면 그 프레임에 바로 당기고(관통 방지), 멀어지면 원래 거리로 부드럽게 돌아간다
/// - 등 뒤가 막혀 카메라가 캐릭터 머리 근처까지 당겨지면, 내 화면에서만 내 캐릭터 메시를 숨긴다(그림자는 남긴다)
/// </summary>
public class CameraCollision : MonoBehaviour
{
    [Tooltip("카메라가 막히는 레이어. 기본값은 TransparentFX, Ignore Raycast, 캐릭터(3), Water, UI, Effect를 뺀 전부 (블록은 실행 중 레이어 8, 벽은 Default, 바닥은 ground)")]
    public LayerMask obstacleMask = ~((1 << 1) | (1 << 2) | (1 << 3) | (1 << 4) | (1 << 5) | (1 << 7));

    [Tooltip("검사 구 반지름에 더하는 여유. 카메라 근평면 모서리가 장애물에 닿지 않게 한다")]
    public float skinWidth = 0.03f;

    [Tooltip("카메라 근평면 거리. 0 이하면 카메라 설정을 그대로 쓴다. 작을수록 벽에 붙어도 화면이 덜 잘린다")]
    public float nearClipPlane = 0.05f;

    [Tooltip("캐릭터 몸 중심에서 카메라까지 남기는 최소 거리")]
    public float minDistance = 0.1f;

    [Tooltip("장애물에서 벗어났을 때 원래 거리로 돌아가는 시간(초)")]
    public float returnSmoothTime = 0.2f;

    [Tooltip("캐릭터 몸 중심에서 카메라까지 이 거리보다 가까우면 내 캐릭터 메시를 숨긴다. 0이면 숨기지 않는다")]
    public float hideOwnerDistance = 0.35f;

    Camera cam;
    Transform owner;
    // 검사 시작점에서 카메라까지의 현재 거리 (보정이 적용된 값)
    float currentDistance = -1.0f;
    float returnVelocity = 0.0f;
    // CharacterCamera가 놓은 원하는 위치와, 이 컴포넌트가 마지막으로 놓은 위치 (피벗 기준).
    // CharacterCamera가 꺼져 위치를 다시 놓지 않은 프레임에도 보정 전 위치를 기준으로 삼는다
    Vector3 desiredLocal;
    Vector3 writtenLocal;
    bool hasWritten = false;
    readonly RaycastHit[] hits = new RaycastHit[16];
    // 숨긴 내 캐릭터 메시와 원래 그림자 설정
    readonly System.Collections.Generic.List<Renderer> hiddenRenderers = new System.Collections.Generic.List<Renderer>();
    readonly System.Collections.Generic.List<UnityEngine.Rendering.ShadowCastingMode> hiddenModes = new System.Collections.Generic.List<UnityEngine.Rendering.ShadowCastingMode>();

    private void Start()
    {
        cam = GetComponentInChildren<Camera>(true);
        PlayerController player = GetComponentInParent<PlayerController>();
        owner = player != null ? player.transform : transform.root;
        if (cam != null && nearClipPlane > 0.0f)
        {
            cam.nearClipPlane = nearClipPlane;
        }
    }

    private void LateUpdate()
    {
        // 내 화면을 그리는 카메라만 보정한다 (다른 캐릭터의 꺼진 카메라, 지시자 시점은 건너뛴다)
        if (cam == null || cam.enabled == false || cam.gameObject.activeInHierarchy == false)
        {
            currentDistance = -1.0f;
            hasWritten = false;
            SetOwnerHidden(false);
            return;
        }

        Transform camTransform = cam.transform;
        // CharacterCamera가 이번 프레임에 놓은 위치 (피벗 기준 localPosition)
        if (hasWritten == false || (camTransform.localPosition - writtenLocal).sqrMagnitude > 1e-8f)
        {
            desiredLocal = camTransform.localPosition;
        }
        Vector3 desired = transform.TransformPoint(desiredLocal);
        Vector3 origin = GetCastOrigin();
        Vector3 toDesired = desired - origin;
        float desiredDistance = toDesired.magnitude;
        if (desiredDistance < 0.0001f)
        {
            return;
        }
        Vector3 dir = toDesired / desiredDistance;

        float allowed = Mathf.Min(GetClearDistance(origin, dir, desiredDistance), desiredDistance);

        if (currentDistance < 0.0f || allowed <= currentDistance)
        {
            // 막히면 바로 당긴다. 처음 프레임도 바로 맞춘다
            currentDistance = allowed;
            returnVelocity = 0.0f;
        }
        else
        {
            // 막힌 곳에서 벗어나면 원래 거리로 부드럽게 돌아간다 (매 프레임 allowed를 넘지 않는다)
            currentDistance = Mathf.SmoothDamp(currentDistance, allowed, ref returnVelocity, returnSmoothTime);
            currentDistance = Mathf.Min(currentDistance, allowed);
        }

        camTransform.position = origin + dir * currentDistance;
        writtenLocal = camTransform.localPosition;
        hasWritten = true;

        SetOwnerHidden(hideOwnerDistance > 0.0f && currentDistance < hideOwnerDistance);
    }

    private void OnDisable()
    {
        SetOwnerHidden(false);
    }

    /// <summary>
    /// 내 캐릭터 메시(MeshRenderer, SkinnedMeshRenderer)를 그림자만 남기고 숨기거나 되돌린다.
    /// enabled 대신 그림자 설정을 바꿔 다른 코드의 표시 켜기/끄기와 섞이지 않게 한다
    /// </summary>
    void SetOwnerHidden(bool hide)
    {
        if (hide == (hiddenRenderers.Count > 0))
        {
            return;
        }
        if (hide)
        {
            foreach (Renderer r in owner.GetComponentsInChildren<Renderer>())
            {
                if ((r is MeshRenderer || r is SkinnedMeshRenderer) == false || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                {
                    continue;
                }
                hiddenRenderers.Add(r);
                hiddenModes.Add(r.shadowCastingMode);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
            return;
        }
        for (int i = 0; i < hiddenRenderers.Count; i++)
        {
            if (hiddenRenderers[i] != null)
            {
                hiddenRenderers[i].shadowCastingMode = hiddenModes[i];
            }
        }
        hiddenRenderers.Clear();
        hiddenModes.Clear();
    }

    /// <summary>
    /// 검사 시작점: 캐릭터 몸 중심축 위, 피벗과 같은 높이. 캐릭터 몸 안이라 벽 안에서 시작하지 않는다
    /// </summary>
    Vector3 GetCastOrigin()
    {
        Vector3 local = owner.InverseTransformPoint(transform.position);
        return owner.TransformPoint(new Vector3(0.0f, local.y, 0.0f));
    }

    /// <summary>
    /// origin에서 dir로 maxDistance까지 카메라(근평면 크기의 구)가 장애물에 닿지 않고 갈 수 있는 거리
    /// </summary>
    float GetClearDistance(Vector3 origin, Vector3 dir, float maxDistance)
    {
        float radius = GetCameraRadius();
        float clear = maxDistance;
        bool startOverlap = false;

        int count = Physics.SphereCastNonAlloc(origin, radius, dir, hits, maxDistance, obstacleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (IsOwnCollider(hits[i].collider))
            {
                continue;
            }
            // 시작점에서 이미 겹친 장애물은 거리가 0으로 온다. 아래에서 선으로 다시 잰다
            if (hits[i].distance <= 0.0f)
            {
                startOverlap = true;
                continue;
            }
            clear = Mathf.Min(clear, hits[i].distance);
        }

        if (startOverlap)
        {
            // 좁은 틈이나 벽에 바짝 붙었을 때: 구 대신 선으로 재고 구 반지름만큼 앞에 둔다
            count = Physics.RaycastNonAlloc(origin, dir, hits, maxDistance, obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (IsOwnCollider(hits[i].collider))
                {
                    continue;
                }
                clear = Mathf.Min(clear, hits[i].distance - radius);
            }
        }

        return Mathf.Max(clear, Mathf.Min(minDistance, maxDistance));
    }

    /// <summary>
    /// 카메라 근평면 네 모서리를 덮는 구 반지름 (+ 여유)
    /// </summary>
    float GetCameraRadius()
    {
        float near = cam.nearClipPlane;
        float halfHeight = near * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = halfHeight * cam.aspect;
        return Mathf.Sqrt(near * near + halfHeight * halfHeight + halfWidth * halfWidth) + skinWidth;
    }

    bool IsOwnCollider(Collider col)
    {
        return col != null && col.transform.IsChildOf(owner);
    }
}
