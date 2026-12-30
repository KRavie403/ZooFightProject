using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;


interface IItems
{
    public void ItemUse();
}


public class Items : ItemProperty , IItems , IEffect ,IObjectId
{
    public Items(PlayerController curPlayer)
    {
        this.myPlayer = curPlayer;
        Debug.Log($"{this} Load");
    }

    [SerializeField]
    protected PlayerController myPlayer = null;

    public IEnumerator ItemAction;

    public int InputCount = 0;
    protected bool isItemUse = false;
    protected bool isItemUseEnd = false;
    // 사용(발동)된 아이템인지 여부. 지속 효과가 끝나 반납될 때까지 true
    public bool IsItemUsed => isItemUse;
    public event Action ItemReady = delegate { };

    [SerializeField]
    protected Vector3 dir = Vector3.zero;

    // 손에 들고 있을 때의 위치와 회전 (ItemPoint 기준). 아이템 루트의 +Y(병 입구)가 손가락 방향이라, 팔을 내리면 거꾸로 들리는 아이템을 바로 세울 때 쓴다
    [SerializeField] Vector3 holdPosition = Vector3.zero;
    [SerializeField] Vector3 holdEuler = Vector3.zero;

    [SerializeField]
    EffectCode ItemEffect;
    EffectCode IEffect.EffectCode => ItemEffect;



    public int ObjectId => myObjectId;
    ObjectType IObjectId.ObjectType => myType;

    protected virtual void Awake()
    {
        //if(transform.parent == ObjectPoolingManager.instance.gameObject)
        //{

        //}
        
    }

    // Start is called before the first frame update
    protected virtual void Start()
    {
        //curPlayer = Gamemanager.Inst.currentPlayer;
    }

    // Update is called once per frame
    protected virtual void Update()
    {
        
    }

    protected virtual void OnEnable()
    {
        StopAllCoroutines();
        if (myPlayer != null)
        {
            ItemAction = ItemActions();
            if(ItemAction != null)
            {
                StartCoroutine(ItemActions());
            }

        }
    }

    protected virtual void OnDisable()
    {
        if(ItemAction != null)
        {
            StopAllCoroutines();
        }
    }

    

    /// <summary>
    /// 플레이어에게 아이템 지급 상태로 만들기
    /// </summary>
    /// <param name="Values"></param>
    /// <param name="player"></param>
    public virtual void Initate(List<float> Values,PlayerController player)
    {
        if (Values == null) return;
        if (Values.Count > 5) return;

        Value1 = Values[0];
        Value2 = Values[1];
        Value3 = Values[2];
        Value4 = Values[3];
        Value5 = Values[4];
        
        myPlayer = player;
        SetModelVisible(true);
        foreach(var value in Values)
        {
            Debug.Log(value);
        }
        transform.localPosition = Vector3.zero;
        // 지급할 때 풀에서 월드 회전 identity로 꺼내므로, 손(ItemPoint)에 대한 방향이 지급 순간 캐릭터가 보던 방향에 따라 달라졌다.
        // 손에 붙어 있는 동안만 ItemPoint 기준 방향으로 맞춘다 (던져서 손을 떠난 뒤에는 건드리지 않는다)
        if (myPlayer.ItemPoint != null && transform.parent == myPlayer.ItemPoint)
        {
            transform.localPosition = holdPosition;
            transform.localRotation = Quaternion.Euler(holdEuler);
            FitScaleToPlayer();
        }
        Debug.Log($"{gameObject.name} Initate");
    }


    // 숨긴 렌더러만 기억해 두었다가 되돌린다 (프리팹에서 원래 꺼 둔 것은 건드리지 않는다)
    // 아이템에는 매개변수 없는 생성자가 없어 필드 초기값이 적용되지 않으므로, 숨길 때 만든다
    List<Renderer> hiddenRenderers;

    /// <summary>
    /// 오브젝트와 효과는 그대로 두고 모델만 숨기거나 다시 보이게 한다 (다 마신 음료). 다시 지급될 때 보이게 되돌린다
    /// </summary>
    public void SetModelVisible(bool isVisible)
    {
        if (isVisible)
        {
            if (hiddenRenderers == null) return;
            foreach (Renderer hidden in hiddenRenderers)
            {
                if (hidden != null) hidden.enabled = true;
            }
            hiddenRenderers.Clear();
            return;
        }

        if (hiddenRenderers == null) hiddenRenderers = new List<Renderer>();

        foreach (Renderer model in GetComponentsInChildren<Renderer>())
        {
            // 아이템에 붙어 있는 효과(저주 두루마리)는 남긴다
            if (!model.enabled || model is ParticleSystemRenderer) continue;
            model.enabled = false;
            hiddenRenderers.Add(model);
        }
    }

    // 다 써서 모델을 숨긴 아이템인지. 손이 빈 것처럼 보이므로 드는 자세를 하지 않는다
    public bool IsModelHidden => hiddenRenderers != null && hiddenRenderers.Count > 0;

    /// <summary>
    /// 사용 모션이 끝나면 손에서 모델을 숨긴다 (두루마리). 효과가 남아 있는 동안 매 프레임 부른다
    /// </summary>
    protected void HideModelAfterMotion()
    {
        if (IsModelHidden || myPlayer == null || myPlayer.IsUpperMotionPlaying) return;
        SetModelVisible(false);
    }

    // 프리팹의 원래 크기(월드). 소인화된 캐릭터의 손에서 반납되면 줄어든 크기가 풀에 남으므로, 손에 들 때마다 다시 맞춘다
    Vector3 normalScale = Vector3.zero;

    /// <summary>
    /// 풀에서 처음 나왔을 때의 크기를 기억한다 (ItemSystem.GiveItem)
    /// </summary>
    public void RememberScale()
    {
        if (normalScale == Vector3.zero) normalScale = transform.lossyScale;
    }

    // 원래 크기에 든 캐릭터의 크기 비율을 곱한 크기로 맞춘다
    void FitScaleToPlayer()
    {
        if (normalScale == Vector3.zero) return;
        Vector3 parentScale = transform.parent.lossyScale;
        Vector3 scale = normalScale * myPlayer.SizeRate;
        transform.localScale = new Vector3(scale.x / parentScale.x, scale.y / parentScale.y, scale.z / parentScale.z);
    }

    // 총처럼 앞을 겨누는 아이템인지. 손에 들고 있는 동안 손목 각도와 관계없이 캐릭터의 정면을 향한다
    [SerializeField] bool aimForward = false;

    // 들고 다니는 자세 (캐릭터 기준 각도, 손에서 아이템 원점까지의 위치). 걷거나 뛰어도 몸 옆에 그대로 든다
    [SerializeField] Vector3 carryEuler = Vector3.zero;
    [SerializeField] Vector3 carryOffset = Vector3.zero;
    // 몸을 뚫지 않게 밀어낼 때 쓰는 아이템의 크기: 공으로 본 반지름(월드)과 그 중심(아이템 기준). 0이면 밀어내지 않는다
    [SerializeField] float bodyClearRadius = 0.0f;
    [SerializeField] Vector3 bodyClearCenter = Vector3.zero;
    // 손을 얹을 자리: 위의 공 중심에서 본 방향(캐릭터 기준). 0이면 쓰지 않는다.
    // 폭탄처럼 큰 아이템은 몸에서 밀려나 손과 떨어지므로, 손을 아이템 겉면으로 옮긴다
    [SerializeField] Vector3 gripDirection = Vector3.zero;

    // 캐릭터 몸의 높이별(0.05 간격) 반지름. 캐릭터 크기 1 기준이고, 걷고 뛰는 세 캐릭터를 잰 값이다
    // 머리(headStart부터)는 캐릭터마다 크기가 달라 PlayerController.HeadRadius에 곱하는 비율로 적는다
    const float bodyStep = 0.05f;
    // 던지기, 시전 같은 동작 중에는 머리와 팔이 크게 움직이므로 이만큼 더 떼어 놓는다
    protected const float actionClearMargin = 0.05f;
    const int headStart = 8;
    static readonly float[] bodyRadii =
    {
        0.15f, 0.15f, 0.15f, 0.15f, 0.15f, 0.13f, 0.12f, 0.12f, 0.86f, 1.0f, 1.0f, 0.97f, 0.9f, 0.85f, 0.82f, 0.65f
    };

    /// <summary>
    /// 손에 든 위치와 각도를 정한다. 애니메이션이 적용된 뒤 PlayerController.LateUpdate가 부른다
    /// </summary>
    /// <param name="carryPoint">들고 다니는 자세의 손 위치(월드)</param>
    /// <param name="bodyRotation">상체가 향하는 방향</param>
    /// <param name="carryWeight">들고 다니는 자세의 비율. 던지거나 쏘는 모션에서는 0이 되어 손을 그대로 따라간다</param>
    /// <param name="isUpright">서 있는지. 쓰러져 있으면 몸에서 밀어내지 않는다</param>
    public virtual void UpdateHeldPose(Vector3 carryPoint, Quaternion bodyRotation, float carryWeight, bool isUpright)
    {
        if (myPlayer == null || myPlayer.ItemPoint == null || transform.parent != myPlayer.ItemPoint) return;

        Transform hand = myPlayer.ItemPoint;
        Vector3 position = hand.TransformPoint(holdPosition);
        Quaternion rotation = aimForward ? myPlayer.transform.rotation : hand.rotation * Quaternion.Euler(holdEuler);
        if (carryWeight > 0.0f)
        {
            float scale = myPlayer.transform.lossyScale.y;
            position = Vector3.Lerp(position, carryPoint + bodyRotation * (carryOffset * scale), carryWeight);
            rotation = Quaternion.Slerp(rotation, bodyRotation * Quaternion.Euler(carryEuler), carryWeight);
        }
        transform.SetPositionAndRotation(position, rotation);
        if (isUpright) PushOutOfBody(bodyRotation, actionClearMargin * (1.0f - carryWeight));
    }

    // 아이템이 몸과 겹치면 겹친 만큼 캐릭터의 오른쪽으로 옮긴다
    protected void PushOutOfBody(Quaternion bodyRotation, float margin)
    {
        if (bodyClearRadius <= 0.0f) return;

        float scale = myPlayer.transform.lossyScale.y;
        Vector3 center = Quaternion.Inverse(bodyRotation) * (transform.TransformPoint(bodyClearCenter) - myPlayer.transform.position) / scale;
        float radius = bodyClearRadius * myPlayer.SizeRate / scale + margin;
        float need = center.x;
        for (int i = 0; i < bodyRadii.Length; i++)
        {
            float height = (i + 0.5f) * bodyStep - center.y;
            if (Mathf.Abs(height) >= radius) continue;
            float body = i < headStart ? bodyRadii[i] : bodyRadii[i] * myPlayer.HeadRadius;
            float reach = body + Mathf.Sqrt(radius * radius - height * height);
            if (Mathf.Abs(center.z) >= reach) continue;
            need = Mathf.Max(need, Mathf.Sqrt(reach * reach - center.z * center.z));
        }
        transform.position += bodyRotation * Vector3.right * ((need - center.x) * scale);
    }

    /// <summary>
    /// 들고 있는 손을 얹을 겉면의 위치(월드). 손을 얹지 않는 아이템이면 false. UpdateHeldPose 다음에 부른다
    /// </summary>
    public bool TryGetGripPoint(Quaternion bodyRotation, out Vector3 point)
    {
        point = Vector3.zero;
        if (gripDirection == Vector3.zero || myPlayer == null) return false;
        point = transform.TransformPoint(bodyClearCenter) + bodyRotation * gripDirection.normalized * (bodyClearRadius * myPlayer.SizeRate);
        return true;
    }

    // 사용자 전달
    public virtual void ItemUse()
    {
        // 오브젝트가 꺼져잇다면
        if (!gameObject.activeSelf)
        {

        }

        // 잔여 작업이 있는지 확인 후 종료
        if (ItemAction != null)
        {
            StopCoroutine(ItemAction);
            ItemAction = ItemActions();
        }
        isItemUse = true;
        if (myPlayer != null) PlayUseMotion();
        Debug.Log($"{gameObject.name} ItemUse");
    }

    /// <summary>
    /// 사용할 때 캐릭터의 모션. 비슷한 아이템끼리 같은 모션을 쓴다 (던지는 아이템은 PlayThrow, 두루마리는 PlayCast)
    /// </summary>
    protected virtual void PlayUseMotion()
    {

    }

    public virtual void ItemHitAction()
    {
        isTarget = true;
    }

    // 아이템을 오브젝트 풀에 반납할때
    public virtual void ReturnItem()
    {
        //myPlayer = null;
        //GetComponent<myHitScanner>()?.SetMyTeam(myHitScanner.Team.NotSetting);
        ItemEnd();
        Debug.Log($"{gameObject.name} ObjectReturn");
        ObjectPoolingManager.instance.ReturnObject(gameObject);
    }

    // 아이템의 동작이 종료될때
    public virtual void ItemEnd()
    {
        isItemUseEnd = true;
        SetModelVisible(true);
        // 풀에서 재사용될 때 준비 즉시 발동하지 않도록 사용 상태 초기화
        isItemUse = false;
        if (ItemAction != null) StopCoroutine(ItemAction);
        // 던진 플레이어가 먼저 사라졌을 수 있다 (연결 끊김, 지시자로 바뀜)
        // 이미 칸을 비운 설치물(바나나, 폭탄)이 끝날 때는 그 플레이어가 새로 쓰는 아이템을 건드리지 않는다
        ReleaseSlot();
        myPlayer = null;
        ItemAction = null;
        StopAllCoroutines();
        dir = Vector3.zero;
        Targets.Clear();
        Debug.Log($"{myPlayer} , {ItemAction} , {dir} , {Targets} ");
        GetComponent<HitScanner>()?.Reset();
    }

    /// <summary>
    /// 사용 동작을 끝내고 플레이어의 아이템 칸을 비운다. 던져서 바닥에 남는 아이템은 착지할 때 부르면,
    /// 바닥에서 계속 동작하는 동안에도 플레이어가 새 아이템을 받을 수 있다. 적 팀 판정에 쓰는 myPlayer는 그대로 둔다
    /// </summary>
    protected void ReleaseSlot()
    {
        if (myPlayer == null || myPlayer.curItems != this) return;
        myPlayer.ItemUseEnd();
        myPlayer.curItems = null;
    }

    protected virtual IEnumerator ItemActions()
    {
        Debug.Log($"{gameObject.name} ItemStandby");

        // 사용 시작전 정보갱신
        while (!isItemUse)
        {
            // 어떤 아이템이든 사용방향은 캐릭터의 전방
            SetDir(myPlayer.transform.forward);


            yield return null;
        }
        // 아이템 사용동작의 최근시점
        Debug.Log($"{gameObject.name} Activate");
        // 상속받는 아이템이 사용중 동작 작성
        // 
    }

    public List<float> GetValues()
    {
        List<float> Values = new List<float>
        {
            Value1,
            Value2,
            Value3,
            Value4,
            Value5
        };
        return Values;
    }

    protected void OnDestroy()
    {
        if (myPlayer != null && myPlayer.curItems == this) 
        {
            myPlayer.curItems = null;
        }
    }


    public PlayerController GetPlayer()
    {
        return myPlayer;
    }

    public void SetDir(Vector3 Dir)
    {
        dir = Dir;
    }


    public void AddTargets(List<GameObject> target)
    {
        if (target == null) return;
        //foreach (GameObject targetItem in target)
        //{
        //    if (!Targets.Contains(targetItem))
        //    {
        //        Targets.Add(targetItem);
                
        //    }
        //}
        Targets.AddRange(target);
    }


    public void AddTargets(GameObject target)
    {
        if (target == null) return;
        Targets.Add(target);
    }

    /// <summary>
    /// 범위 안의 적 팀 플레이어를 찾아 명중 대상으로 지정하는 함수
    /// 사용자 본인과 같은 팀은 제외한다
    /// 명중하면 IHitScanner.AddTarget / Hit 를 호출해 아이템의 명중 상태를 켠다
    /// </summary>
    /// <param name="range">스캔 범위</param>
    /// <returns>명중한 플레이어 (없으면 null)</returns>
    protected PlayerController ScanHitTarget(float range)
    {
        List<PlayerController> targets = ScanEnemies(range);
        if (targets.Count == 0) return null;

        IHitScanner scanner = this as IHitScanner;
        if (scanner != null)
        {
            scanner.AddTarget(new Component[] { targets[0] });
            scanner.Hit();
        }
        return targets[0];
    }

    /// <summary>
    /// 범위 안의 적 팀 플레이어를 모두 찾는 함수. 사용자 본인과 같은 팀은 제외하고, 콜라이더가 여러 개여도 한 번만 넣는다.
    /// includeAllies이면 사용자 본인만 빼고 같은 팀도 찾는다
    /// </summary>
    protected List<PlayerController> ScanEnemies(float range, bool includeAllies = false)
    {
        List<PlayerController> targets = new List<PlayerController>();
        if (myPlayer == null) return targets;

        Component[] scanned = HitScan.Inst.HitScans(gameObject, range, ScanTarget.Player, ScanType.Sphere);
        if (scanned == null) return targets;

        Team enemyTeam = myPlayer.GetEnemyTeam();

        foreach (Component comp in scanned)
        {
            PlayerController target = comp as PlayerController;
            if (target == null) continue;
            if (target == myPlayer) continue;
            if (!includeAllies && target.myTeam != enemyTeam) continue;
            if (!targets.Contains(target)) targets.Add(target);
        }

        return targets;
    }

    /// <summary>
    /// target이 이 아이템을 쓴 사람과 같은 팀인지
    /// </summary>
    public bool IsUsedByTeamOf(PlayerController target)
    {
        return myPlayer != null && target != null && myPlayer.myTeam == target.myTeam;
    }

    // 총류 아이템의 발사 높이 (캐릭터 몸 가운데)
    const float shootHeight = 0.4f;

    protected Vector3 ShootOrigin => myPlayer.transform.position + Vector3.up * shootHeight * myPlayer.SizeRate;

    /// <summary>
    /// 캐릭터 정면으로 length까지, 반경 radius 안에 있는 적을 모두 찾는다. 벽이나 블록에 가려진 적은 제외한다.
    /// includeAllies이면 사용자 본인만 빼고 같은 팀도 찾는다
    /// </summary>
    protected List<PlayerController> ScanEnemiesAhead(float length, float radius, bool includeAllies = false)
    {
        List<PlayerController> targets = new List<PlayerController>();
        if (myPlayer == null) return targets;

        Vector3 origin = ShootOrigin;
        Vector3 forward = myPlayer.transform.forward;
        Team enemyTeam = myPlayer.GetEnemyTeam();
        foreach (Collider col in Physics.OverlapCapsule(origin, origin + forward * length, radius))
        {
            PlayerController target = col.GetComponentInParent<PlayerController>();
            if (target == null || target == myPlayer || targets.Contains(target)) continue;
            if (!includeAllies && target.myTeam != enemyTeam) continue;

            Vector3 toTarget = target.transform.position + Vector3.up * shootHeight * target.SizeRate - origin;
            // 캡슐의 둥근 끝이 뒤쪽까지 닿으므로 정면의 적만 남긴다
            if (Vector3.Dot(toTarget, forward) <= 0.0f) continue;
            if (GetClearDistance(origin, toTarget.normalized, toTarget.magnitude) < toTarget.magnitude) continue;
            targets.Add(target);
        }
        return targets;
    }

    /// <summary>
    /// 캐릭터 정면으로 length까지, 반경 radius 안에 있고 다른 것에 가려지지 않은 블록을 앞쪽으로 dist만큼 민다.
    /// 블록은 캐릭터를 향한 면의 축으로만 밀리고, 벽이나 다른 블록, 캐릭터에 막히면 그 앞에서 멈춘다.
    /// 옮긴 위치를 BlockObject가 전송하므로 사용자 본인의 클라이언트에서만 부른다
    /// </summary>
    protected void PushBlocksAhead(float length, float radius, float dist)
    {
        Vector3 origin = ShootOrigin;
        Vector3 forward = myPlayer.transform.forward;
        HashSet<BlockObject> pushed = new HashSet<BlockObject>();
        foreach (Collider col in Physics.OverlapCapsule(origin, origin + forward * length, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            BlockObject block = col.GetComponentInParent<BlockObject>();
            if (block == null || !pushed.Add(block)) continue;
            // 다른 클라이언트가 옮기는 중인 블록은 그쪽 위치를 따른다
            if (!block.CanBePushedBy(myPlayer) || block.IsNetMoving) continue;

            Bounds bounds = block.GetGrabBounds();
            // 딛고 선 블록이나 머리 위의 블록은 밀지 않는다
            if (origin.y <= bounds.min.y || origin.y >= bounds.max.y) continue;
            Vector3 pushDir = -PushPose.GetFaceNormal(bounds, origin);
            if (Vector3.Dot(forward, pushDir) < 0.7f) continue;

            Vector3 toBlock = bounds.ClosestPoint(origin) - origin;
            if (Vector3.Dot(toBlock, forward) < 0.0f) continue;
            // 앞의 벽이나 다른 블록에 가려졌으면 바람이 닿지 않는다
            if (GetClearDistance(origin, toBlock.normalized, toBlock.magnitude) < toBlock.magnitude - 0.05f) continue;

            block.PushMove(pushDir * block.GetMovableDistance(pushDir, dist, null));
        }
    }

    /// <summary>
    /// dir 방향으로 벽이나 블록에 막히기까지의 거리 (막히지 않으면 length). 캐릭터와 아이템은 막지 않는다
    /// </summary>
    protected float GetClearDistance(Vector3 origin, Vector3 dir, float length)
    {
        return GetClearDistance(origin, dir, length, out _);
    }

    // normal은 막은 면이 향한 방향 (막히지 않으면 zero)
    protected float GetClearDistance(Vector3 origin, Vector3 dir, float length, out Vector3 normal)
    {
        float distance = length;
        normal = Vector3.zero;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, dir, length, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (hit.collider.GetComponentInParent<Items>() != null) continue;
            if (hit.distance >= distance) continue;
            distance = hit.distance;
            normal = hit.normal;
        }
        return distance;
    }

    /// <summary>
    /// 던진 아이템을 아래 바닥(또는 블록 윗면)에 내려놓는 함수.
    /// 던지기 경로(Route_Arc)는 던진 손의 높이에서 끝나므로, 그대로 두면 땅 위에 떠 있다
    /// </summary>
    protected void SnapToGround()
    {
        if (isThrowBlocked && IsExplodingAtWall) return;

        float bottom = transform.position.y;
        // 바나나의 감지 범위처럼 모델보다 큰 콜라이더가 있어, 보이는 모델의 아랫면을 기준으로 한다
        foreach (MeshRenderer model in GetComponentsInChildren<MeshRenderer>())
        {
            bottom = Mathf.Min(bottom, model.bounds.min.y);
        }

        // 블록 윗면에 닿은 원점은 윗면보다 조금 낮을 수 있어 공의 중심에서 찾는다
        if (!TryGetGround(transform.TransformPoint(bodyClearCenter), out float groundY)) return;

        transform.position += Vector3.up * (groundY - bottom);
    }

    // from 아래에 있는 바닥(또는 블록 윗면)의 높이
    static bool TryGetGround(Vector3 from, out float groundY)
    {
        bool found = false;
        groundY = 0.0f;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 5.0f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (hit.collider.GetComponentInParent<Items>() != null) continue;
            if (!found || hit.point.y > groundY) groundY = hit.point.y;
            found = true;
        }
        return found;
    }

    /// <summary>
    /// 던지기 전에 보여 줄 범위의 반지름. 0이면 던지는 아이템이 아니다 (폭탄은 터지는 범위)
    /// </summary>
    protected virtual float ThrowRange => 0.0f;
    // 착지한 뒤 구르는지 (폭탄 3종)
    protected virtual bool IsRolling => false;
    // 벽이나 블록 옆면에 맞은 자리에서 터지는지. false면 그 앞 바닥에 떨어진다 (바나나, 거미줄 폭탄)
    protected virtual bool IsExplodingAtWall => false;

    // 중력에 끌려 바닥까지 떨어지는지. false면 던진 높이로 돌아온 자리에서 멈춘다 (바나나)
    protected virtual bool IsFalling => false;

    // 바닥까지 떨어지는 아이템이 바닥을 못 찾았을 때(맵 밖) 멈추는 지점. 바닥이 있으면 그 전에 닿아 멈춘다
    const float fallEndRate = Mathf.PI * 1.5f;

    /// <summary>
    /// 던지기 경로가 끝나는 지점 (Route_Arc의 rate)
    /// </summary>
    public float ThrowEndRate => IsFalling ? fallEndRate : Mathf.PI;

    /// <summary>
    /// 던진 아이템이 지나는 위치. 실제 던지기(Route_Arc)와 미리보기가 함께 쓴다
    /// </summary>
    public Vector3 GetThrowPoint(Vector3 start, Vector3 forward, float dist, float rate)
    {
        return IsFalling ? Route_Arc.GetFallPoint(start, forward, dist, rate) : Route_Arc.GetPoint(start, forward, dist, rate);
    }

    // 던진 아이템이 벽이나 블록 옆면에 맞아 멈췄는지 (바닥이나 블록 윗면에 착지하면 false)
    bool isThrowBlocked = false;

    static readonly RaycastHit[] throwHits = new RaycastHit[32];

    // 공이 from에서 to로 갈 때 처음 닿는 벽, 블록, 바닥을 찾는다. 캐릭터와 아이템은 지나친다. stop은 닿은 순간 공의 중심
    static bool TryGetThrowStop(Vector3 from, Vector3 to, float radius, out Vector3 stop, out RaycastHit nearest)
    {
        stop = to;
        nearest = default;
        Vector3 move = to - from;
        float length = move.magnitude;
        if (length <= 0.0f) return false;

        Ray ray = new Ray(from, move);
        float distance = float.MaxValue;
        int count = Physics.SphereCastNonAlloc(ray, radius, throwHits, length, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = throwHits[i];
            if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (hit.collider.GetComponentInParent<Items>() != null) continue;
            // 벽에 붙어 서서 던지면 처음부터 겹쳐 있다. 옆으로 스치면 지나가고, 중심이 벽 안으로 들어가려 하면 막는다
            if (hit.distance <= 0.0f && !hit.collider.Raycast(ray, out hit, length)) continue;
            if (hit.distance >= distance) continue;
            distance = hit.distance;
            nearest = hit;
        }
        if (distance > length) return false;

        stop = from + ray.direction * Mathf.Max(0.0f, distance - 0.01f);
        return true;
    }

    // 멈춘 공(중심 center)이 바닥이나 블록 윗면에 얹혔는지. 아니면 옆면에 맞은 것이다
    static bool IsOnGround(Vector3 center, float radius)
    {
        return TryGetGround(center, out float groundY) && center.y - groundY < radius * 1.3f;
    }

    /// <summary>
    /// 던진 아이템이 from에서 to로 가는 동안 벽이나 블록에 닿으면 true와 멈출 위치. 던지기 경로(Route_Arc)가 매 프레임 부른다
    /// </summary>
    public bool TryStopThrow(Vector3 from, Vector3 to, out Vector3 stop)
    {
        Vector3 offset = transform.TransformPoint(bodyClearCenter) - transform.position;
        float radius = BodyRadius;
        isThrowBlocked = false;
        if (!TryGetThrowStop(from + offset, to + offset, radius, out stop, out _)) return false;

        isThrowBlocked = !IsOnGround(stop, radius);
        stop -= offset;
        return true;
    }

    /// <summary>
    /// 지금 던졌을 때 멈출 자리 (TryGetThrowPreview)
    /// </summary>
    public struct ThrowLanding
    {
        public Vector3 center;      // 터지거나 놓이는 자리. 이 점에서 range 안이 범위다
        public float range;
        public bool hasContact;     // 벽이나 블록에 맞는지
        public Vector3 contact;     // 맞는 자리. 맞지 않으면 center와 같다
        public Vector3 heldCenter;  // 지금 손에 든 아이템 (범위가 그 위에 그려지지 않게 뺀다)
        public float heldRadius;
    }

    /// <summary>
    /// 지금 던지면 지날 경로를 path에 채우고, 멈출 자리와 범위를 구한다. 던지는 아이템이 아니면 false
    /// </summary>
    public bool TryGetThrowPreview(Vector3[] path, out ThrowLanding landing)
    {
        landing = new ThrowLanding { range = ThrowRange };
        if (landing.range <= 0.0f || isItemUse || myPlayer == null) return false;

        // 실제 던지기(Route_Arc)와 같은 식을 쓴다. 높이와 거리는 Value4로 정해진다
        Vector3 forward = myPlayer.transform.forward.normalized;
        Vector3 offset = transform.TransformPoint(bodyClearCenter) - transform.position;
        Vector3 start = transform.position + offset;
        float radius = BodyRadius;
        int last = path.Length - 1;
        float wholeRate = ThrowEndRate;
        float endRate = wholeRate;
        Vector3 center = GetThrowPoint(start, forward, Value4, endRate);
        bool isBlocked = false;
        Vector3 from = start;
        for (int i = 1; i <= last; i++)
        {
            Vector3 to = GetThrowPoint(start, forward, Value4, wholeRate * i / last);
            if (TryGetThrowStop(from, to, radius, out Vector3 stop, out RaycastHit hit))
            {
                endRate = wholeRate * (i - 1 + Vector3.Distance(from, stop) / Vector3.Distance(from, to)) / last;
                center = stop;
                isBlocked = !IsOnGround(stop, radius);
                landing.hasContact = isBlocked;
                landing.contact = hit.point;
                break;
            }
            from = to;
        }
        for (int i = 0; i < last; i++)
        {
            path[i] = GetThrowPoint(start, forward, Value4, endRate * i / last);
        }
        path[last] = center;

        // 옆면에 맞아 그 자리에서 터지는 아이템이 아니면 바닥이나 블록 윗면에 내려놓인다
        if (!(isBlocked && IsExplodingAtWall) && TryGetGround(center, out float groundY)) center.y = groundY + radius;
        if (!isBlocked && IsRolling) center += forward * GetRollDistance(center, forward, radius);
        landing.center = center + Vector3.down * radius;
        if (!isBlocked)
        {
            landing.contact = landing.center;
            landing.hasContact = landing.center.y - myPlayer.transform.position.y > 0.3f;
        }
        landing.heldCenter = start;
        landing.heldRadius = radius;
        return true;
    }

    const float rollTime = 0.35f;
    const float rollDistance = 0.5f;

    // 공으로 본 아이템의 반지름(월드). 소인화된 캐릭터가 던지면 폭탄도 작다
    float BodyRadius => bodyClearRadius * (normalScale.y > 0.0f ? transform.lossyScale.y / normalScale.y : 1.0f);

    // center에 놓인 아이템이 벽이나 블록에 닿거나, 얹힌 블록의 끝에 이르기 전까지 구르는 거리
    float GetRollDistance(Vector3 center, Vector3 forward, float radius)
    {
        const float step = 0.05f;
        float distance = Mathf.Max(0.0f, GetClearDistance(center, forward, rollDistance + radius) - radius);
        for (float moved = step; moved <= distance; moved += step)
        {
            if (!IsOnGround(center + forward * moved, radius)) return moved - step;
        }
        return distance;
    }

    /// <summary>
    /// 착지한 폭탄을 던진 방향으로 조금 굴린다. 벽이나 블록에 닿으면 거기서 멈추고, 옆면에 맞은 폭탄은 구르지 않는다. SnapToGround 다음에 부른다.
    /// 끝나면 아이템 원점을 공이 닿은 바닥에 맞추므로, 그 자리에서 바로 터뜨리면 된다
    /// </summary>
    protected IEnumerator RollOnGround()
    {
        Vector3 forward = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
        if (isThrowBlocked || forward == Vector3.zero || bodyClearRadius <= 0.0f) yield break;

        float radius = BodyRadius;
        Vector3 start = transform.TransformPoint(bodyClearCenter);
        Quaternion startRotation = transform.rotation;
        float distance = GetRollDistance(start, forward, radius);
        Vector3 axis = Vector3.Cross(Vector3.up, forward);

        for (float t = 0.0f; t < rollTime; t += Time.deltaTime)
        {
            float left = 1.0f - t / rollTime;
            float moved = distance * (1.0f - left * left);
            transform.rotation = Quaternion.AngleAxis(moved / radius * Mathf.Rad2Deg, axis) * startRotation;
            // 원점이 아니라 공의 중심을 축으로 구른다
            transform.position += start + forward * moved - transform.TransformPoint(bodyClearCenter);
            yield return null;
        }
        transform.position = start + forward * distance + Vector3.down * radius;
    }

    /// <summary>
    /// 구르지 않고 닿은 자리에서 바로 터지는 폭탄의 원점을 공이 닿은 바닥에 맞춘다. SnapToGround 다음에 부른다
    /// </summary>
    protected void MoveOriginToGround()
    {
        if (isThrowBlocked || bodyClearRadius <= 0.0f) return;

        transform.position = transform.TransformPoint(bodyClearCenter) + Vector3.down * BodyRadius;
    }



}

