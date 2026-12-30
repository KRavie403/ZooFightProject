using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using DataScripts;

interface IBlock
{
    public int blockNum { get; } // 블록 번호
    public int type { get; }     // 블록 타입
    public Vector3 position { get; } // 초기 위치

    // 초기화 함수
    public abstract void Initialize(int blockNum, int type, Vector3 position);


    public abstract void SendPositionToServer();


}


public class BlockObject : MonoBehaviour , IBlock , IObjectId
{

    protected bool isGrab = false;
    protected PlayerController myPlayer=null;

    public Team myTeam = Team.NotSetting;

    float BlockMoveSpeed
    {
        get => myPlayer.MoveSpeed;
    }

    public Transform myBlockObj;

    public Vector2 curDir = Vector2.zero;

    // 잡은 동안 블록이 움직이는 월드 축 (Vector3.right 또는 Vector3.forward). 잡지 않았으면 zero
    // 잡는 순간 플레이어가 붙은 면으로 정하고 놓을 때까지 바꾸지 않는다 (PlayerController.BasicMove도 이 축으로만 이동)
    Vector3 grabAxis = Vector3.zero;
    public Vector3 GrabAxis => grabAxis;

    /// <summary>
    /// 플레이어가 블록의 어느 면에 붙어 있는지로 이동 축을 정하는 함수. 블록은 0°/90°로만 배치되므로 면 방향이 월드 축이다
    /// </summary>
    Vector3 SelectGrabAxis(PlayerController player)
    {
        Vector3 toPlayer = player.transform.position - transform.position;
        return Mathf.Abs(toPlayer.x) >= Mathf.Abs(toPlayer.z) ? Vector3.right : Vector3.forward;
    }

    /// <summary>
    /// 잡기 판정과 위치 정렬에 쓰는 블록 범위 (이동 충돌 검사와 같은 BoxCollider 기준)
    /// </summary>
    public Bounds GetGrabBounds()
    {
        BoxCollider col = GetMoveCollider();
        if (col != null) return col.bounds;

        Collider any = GetComponentInChildren<Collider>();
        return any != null ? any.bounds : new Bounds(transform.position, Vector3.one);
    }

    /// <summary>
    /// 잡은 동안 잡은 플레이어와 이 블록 사이의 충돌만 끄고, 놓으면 되돌리는 함수.
    /// 블록과 플레이어 간격은 코드로 유지하므로, 몸이 블록에 닿아 물리 겹침 해소로 옆이나 뒤로 튕기지 않게 한다.
    /// 벽, 다른 블록, 다른 플레이어와의 충돌은 그대로다
    /// </summary>
    void SetGrabberCollision(PlayerController player, bool ignore)
    {
        if (player == null) return;

        Collider[] blockCols = GetComponentsInChildren<Collider>();
        Collider[] playerCols = player.GetComponentsInChildren<Collider>();
        foreach (Collider b in blockCols)
        {
            if (b == null || b.isTrigger) continue;
            foreach (Collider c in playerCols)
            {
                if (c == null || c.isTrigger) continue;
                Physics.IgnoreCollision(b, c, ignore);
            }
        }
    }

    // 이동 전 충돌 검사용. 블록은 transform.position으로 옮기므로 물리 엔진이 막아 주지 않는다
    // 검사 상자를 콜라이더보다 이만큼 작게 잡아, 바닥에 닿아 있는 면을 충돌로 보지 않고 벽 앞에서는 이만큼 띄워 멈춘다
    const float castSkin = 0.01f;
    BoxCollider moveCollider = null;
    bool isMoveColliderSearched = false;

    BoxCollider GetMoveCollider()
    {
        if (!isMoveColliderSearched)
        {
            isMoveColliderSearched = true;
            foreach (BoxCollider col in GetComponentsInChildren<BoxCollider>())
            {
                if (!col.isTrigger)
                {
                    moveCollider = col;
                    break;
                }
            }
        }
        return moveCollider;
    }

    /// <summary>
    /// 블록을 dir 방향으로 dist만큼 옮길 때 다른 물체(벽, 다른 블록, 다른 플레이어)에 막히지 않고 갈 수 있는 거리를 돌려주는 함수
    /// 잡은 플레이어(grabber)와 트리거는 무시한다. 콜라이더를 찾지 못하면 검사 없이 dist를 돌려준다
    /// </summary>
    public float GetMovableDistance(Vector3 dir, float dist, PlayerController grabber)
    {
        if (dist <= 0.0f) return 0.0f;

        BoxCollider col = GetMoveCollider();
        if (col == null) return dist;

        Transform colTr = col.transform;
        Vector3 center = colTr.TransformPoint(col.center);
        Vector3 halfExtents = Vector3.Scale(col.size, colTr.lossyScale) * 0.5f - Vector3.one * castSkin;
        halfExtents = Vector3.Max(halfExtents, Vector3.one * castSkin);

        float movable = dist;
        RaycastHit[] hits = Physics.BoxCastAll(center, halfExtents, dir.normalized, colTr.rotation,
            dist + castSkin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            // 자기 자신과 잡은 플레이어는 장애물이 아니다
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (grabber != null && hit.collider.transform.IsChildOf(grabber.transform)) continue;
            // 시작부터 겹쳐 있던 콜라이더는 거리 0으로 온다. 이미 겹친 상태에서는 막지 않는다
            if (hit.distance <= 0.0f) continue;

            movable = Mathf.Min(movable, Mathf.Max(0.0f, hit.distance - castSkin));
        }

        return movable;
    }

    public int BlockId = -1;

    #region Blocks 인터페이스 관련

    int blockNum;
    int type;
    Vector3 position;

    int IBlock.blockNum => blockNum;

    int IBlock.type => type;

    Vector3 IBlock.position => position;

    #region IObjectId
    int myObjectId = -1;
    ObjectType myObjType = ObjectType.Block;

    int IObjectId.ObjectId => myObjectId;

    ObjectType IObjectId.ObjectType => myObjType;

    #endregion

    public void Initialize(int blockNum, int type, Vector3 position)
    {
        this.blockNum = blockNum;
        this.type = type;
        this.position = position;

        // 블록의 실제 위치를 설정
        transform.position = position;
    }
    public void SendPositionToServer()
    {

    }

    #endregion

    [SerializeField] protected GameObject RedBlock;
    [SerializeField] protected GameObject BlueBlock;
    [SerializeField] protected GameObject[] DefaultBlock;
    // 팀 상자(Gift_Box_R/B)의 몸통 재질. 두 상자는 모델이 같고 이 재질만 달라서, 팀이 바뀌면 재질을 바꾼다
    [SerializeField] Material redTeamMaterial;
    [SerializeField] Material blueTeamMaterial;

    protected Vector2[] JudgeVector = new Vector2[2] {new(1,1),new(-1,1) };
    protected Vector3[] myDirs = new Vector3[5] {Vector3.zero , Vector3.forward, Vector3.left, Vector3.back, Vector3.right };

    //NormalBlockdata myBlockData;
    DataScripts.BlockData myBlockData;

    public bool isChangeActive = false;

    protected virtual void Awake()
    {
        // 블록은 잡은 클라이언트가 transform.position으로 옮기고(BlockMove), 나머지 클라이언트는 받은 위치를 따라간다(FollowNetworkPosition).
        // 동적 Rigidbody로 두면 플레이어 몸이나 다른 블록에 부딪혀 물리로 밀리는데, 이 위치는 전송되지 않아 클라이언트마다 배치가 달라진다.
        // 키네마틱으로 바꿔 스크립트로만 움직이게 한다. 프리팹 값은 건드리지 않고 여기서 일괄 적용한다
        // (프리팹의 Y 위치·회전 고정 때문에 중력 낙하는 원래 없었다. 트리거 판정과 OverlapSphere, BoxCast는 키네마틱에서도 그대로 동작한다)
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
        {
            rb.isKinematic = true;
        }
    }

    // Start is called before the first frame update
    protected virtual void Start()
    {
        
        // 오브젝트가 생성될때 이미 존재하는 블럭이 있으면 삭제
        if(Gamemanager.Inst.GetTeamBlock(myTeam) != null)
        {
            if(Gamemanager.Inst.GetTeamBlock(myTeam) != this)
            {
                Destroy(gameObject);
            }
        }
        else
        {
                Gamemanager.Inst.AddBlockObj(this);
        }
        if(myTeam != Team.NotSetting)
        {
            Initate(myTeam);
        }
    }

    // Update is called once per frame
    protected virtual void Update()
    {
        FollowNetworkPosition();
        CheckPushStop();
    }

    public void Initate(Team myteam)
    {
        myTeam = myteam;
        // 팀 블록 프리팹(Gift_Box_R/B)은 RedBlock/BlueBlock 대신 재질로 팀 색을 나타낸다
        ApplyTeamMaterial();
        if (myTeam == Team.BlueTeam)
        {
            if (RedBlock != null) RedBlock.SetActive(false);
            if (BlueBlock != null) BlueBlock.SetActive(true);
            Gamemanager.Inst.BlueTeamBlock = this;
        }
        if (myTeam == Team.RedTeam)
        {
            if (RedBlock != null) RedBlock.SetActive(true);
            if (BlueBlock != null) BlueBlock.SetActive(false);
            Gamemanager.Inst.RedTeamBlock = this;
        }
    }

    // 팀 색 재질을 쓰는 부분만 지금 팀의 재질로 바꾼다 (리본은 그대로 둔다)
    void ApplyTeamMaterial()
    {
        if (redTeamMaterial == null || blueTeamMaterial == null) return;
        if (myTeam != Team.RedTeam && myTeam != Team.BlueTeam) return;

        Material from = myTeam == Team.RedTeam ? blueTeamMaterial : redTeamMaterial;
        Material to = myTeam == Team.RedTeam ? redTeamMaterial : blueTeamMaterial;
        foreach (MeshRenderer part in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (part.sharedMaterial == from) part.sharedMaterial = to;
        }
    }

    public int CreateBlockId()
    {

        while (BlockId != -1)
        {

        }

        return -1;
    }

    public void IdInsert(int id)
    {
        BlockId = id;
    }

    #region 잡기관련
    // 실행 중인 BlockMove 코루틴. StopCoroutine(BlockMove())는 새 열거자를 넘겨 멈추지 못하므로 핸들로 관리한다
    Coroutine blockMoveRoutine = null;

    void StopBlockMove()
    {
        if (blockMoveRoutine != null)
        {
            StopCoroutine(blockMoveRoutine);
            blockMoveRoutine = null;
        }
    }

    // 잡기 상태 데이터. 생성하는 곳이 없어 Grab에서 NRE가 나던 것을 처음 사용할 때 생성한다
    DataScripts.BlockData GetBlockData()
    {
        if (myBlockData == null)
        {
            myBlockData = new DataScripts.BlockData(BlockId);
        }
        return myBlockData;
    }

    public void Grab(PlayerController player)
    {
        Grab(player, Vector3.zero);
    }

    /// <summary>
    /// faceNormal: 플레이어가 바라보고 잡은 블록 면의 바깥 방향(월드 축). zero이면 플레이어 위치로 축을 정한다
    /// </summary>
    public void Grab(PlayerController player, Vector3 faceNormal)
    {
        // 블럭교환 동작 중 잡기 불가능
        if(isChangeActive)
        {
            DeGrab(player);
            return;
        }

        // 거미줄 폭탄으로 고정된 동안 해당 팀은 잡기 불가능
        if (IsLockedFor(player))
        {
            Debug.Log($"{name} is locked for {player.myTeam}");
            return;
        }

        if(player.myTeam == myTeam)
        {

        }

        myPlayer = player;
        grabAxis = faceNormal != Vector3.zero
            ? (Mathf.Abs(faceNormal.x) >= Mathf.Abs(faceNormal.z) ? Vector3.right : Vector3.forward)
            : SelectGrabAxis(player);
        SetGrabberCollision(myPlayer, true);

        myPlayer.grabPoint.curGrabBlock = this;
        myPlayer.isGrab = true;
        GetBlockData().isGrab = true;
        // 이 클라이언트가 위치를 결정하므로 받은 위치는 더 이상 따라가지 않는다
        hasNetTarget = false;
        Debug.Log($"{player.name} Grab");
        // 이전 이동 코루틴이 남아 있으면 정지 후 새로 시작 (중복 실행 방지)
        StopBlockMove();
        // 잡기 전에 남아 있던 이동 표시는 버린다
        myPlayer.ConsumeInputMove();
        blockMoveRoutine = StartCoroutine(BlockMove());
    }

    public void DeGrab(PlayerController player)
    {
        // 잡고 있지 않은 상태(예: 블럭교환 중 Grab 시도)에서는 해제할 것이 없다
        if (myPlayer == null) return;

        myPlayer.isGrab = false;

        myPlayer.grabPoint.curGrabBlock = null;
        SetGrabberCollision(myPlayer, false);


        StopBlockMove();
        Debug.Log($"{player.name} DeGrab");

        myPlayer = null;
        grabAxis = Vector3.zero;
        GetBlockData().isGrab = false;
        GetBlockData().isMoving = false;

        // 놓은 위치를 다른 클라이언트에 확정 전송
        SendBlockStop();
    }
    #endregion

    #region 블럭 고정 관련 (거미줄 폭탄)
    // 고정이 끝나는 시각(Time.time 기준)과 잡기가 금지된 팀
    float lockEndTime = 0.0f;
    Team lockedTeam = Team.NotSetting;
    BlockWeb web = null;

    /// <summary>
    /// time초 동안 lockTeam 팀 플레이어가 이 블럭을 잡지 못하게 고정하는 함수
    /// 이미 그 팀 플레이어가 잡고 있으면 놓게 한다 (블럭을 잡는 것은 이 클라이언트의 플레이어뿐이므로 놓은 위치는 BlockNoMove로 전송된다)
    /// </summary>
    /// <param name="time">고정 시간</param>
    /// <param name="lockTeam">잡기가 금지되는 팀</param>
    /// <param name="webMaterial">고정된 동안 블록에 씌울 거미줄 재질. 없으면 씌우지 않는다</param>
    public void LockBlock(float time, Team lockTeam, Material webMaterial = null)
    {
        if (time <= 0.0f) return;

        lockedTeam = lockTeam;
        lockEndTime = Mathf.Max(lockEndTime, Time.time + time);
        if (web != null) web.SetEndTime(lockEndTime);
        else if (webMaterial != null) web = BlockWeb.Create(this, webMaterial, lockEndTime);

        if (myPlayer != null && myPlayer.myTeam == lockTeam)
        {
            ForceDeGrab();
        }
    }

    /// <summary>
    /// player가 이 블럭을 고정 때문에 잡을 수 없는지 확인하는 함수
    /// </summary>
    public bool IsLockedFor(PlayerController player)
    {
        if (player == null) return false;
        if (Time.time >= lockEndTime) return false;
        return player.myTeam == lockedTeam;
    }
    #endregion

    #region 블럭 교환 관련
    public void ChangeBlockTeam()
    {
        // 블럭의 팀을 변경
        switch (myTeam) 
        {
            case Team.RedTeam:
                myTeam = Team.BlueTeam;
                Initate(myTeam);
                Debug.Log($"{this.gameObject.name} ChangeTeam");
                break;
            case Team.NotSetting:
                return;
            case Team.BlueTeam:
                myTeam= Team.RedTeam;
                Initate(myTeam);
                Debug.Log($"{this.gameObject.name} ChangeTeam");
                break;
            case Team.AllTarget:
                return;
            default:
                break;
        }
        
    }

    public void ForceDeGrab()
    {
        if(myPlayer != null)
        {
            myPlayer.isGrab = false;
            myPlayer.grabPoint.curGrabBlock = null;
            SetGrabberCollision(myPlayer, false);

            StopBlockMove();

            myPlayer = null;
            grabAxis = Vector3.zero;
            GetBlockData().isGrab = false;
            GetBlockData().isMoving = false;
            GetBlockData().dirPos = transform.position;
            GetBlockData().curPos = transform.position;

            // 놓은 위치를 다른 클라이언트에 확정 전송
            SendBlockStop();
        }
        else
        {

        }


    }

    #endregion

    #region 블럭이동관련
    IEnumerator BlockMove()
    {
        Vector3 curdir = Vector3.zero;

        Debug.Log("MoveStart");

        // 플레이어가 실제로 움직인 거리만큼 블록을 옮긴다.
        // 입력 키나 고정 속도(BlockMoveSpeed) 기준으로 옮기면 기절·넉백 중에도 블록만 움직이고, 달리기·대각선 이동에서 플레이어와 간격이 벌어진다
        Vector3 lastPlayerPos = myPlayer.transform.position;

        while (GetBlockData().isGrab)
        {
            // 코루틴은 Update 뒤에 실행되므로 이번 프레임의 플레이어 이동이 반영된 위치다 (벽에 막혀 밀려난 만큼도 포함)
            Vector3 playerPos = myPlayer.transform.position;
            Vector3 playerDelta = playerPos - lastPlayerPos;
            lastPlayerPos = playerPos;

            // 입력 이동이 있었던 프레임에만, 잡을 때 정한 축 방향 성분만큼 옮긴다 (양수는 +축, 음수는 -축: 밀기와 당기기 모두)
            float moveAmount = 0.0f;
            if (myPlayer.ConsumeInputMove())
            {
                moveAmount = Vector3.Dot(new Vector3(playerDelta.x, 0.0f, playerDelta.z), grabAxis);

                // 벽이나 다른 블록에 막히면 그 앞까지만 옮긴다 (플레이어 이동도 BasicMove에서 같은 검사로 제한된다)
                if (moveAmount != 0.0f)
                {
                    float sign = Mathf.Sign(moveAmount);
                    moveAmount = sign * GetMovableDistance(grabAxis * sign, Mathf.Abs(moveAmount), myPlayer);
                }
            }

            if (Mathf.Abs(moveAmount) > 1e-5f)
            {
                GetBlockData().isMoving = true;
                curdir = grabAxis * Mathf.Sign(moveAmount);
                transform.position += grabAxis * moveAmount;

                // 옮긴 뒤의 위치를 다른 클라이언트에 전송 (잡은 클라이언트가 위치 결정)
                SendBlockMove(curdir);
            }
            else
            {
                // 멈춘 순간 한 번 위치를 확정 전송
                if (GetBlockData().isMoving)
                {
                    SendBlockStop();
                }
                GetBlockData().isMoving = false;
            }
            yield return null;
        }
        if(myPlayer != null)
        {
            myPlayer.isGrab = false;
        }
    }

    #region 블럭 위치 동기화
    // 블록을 잡은 클라이언트가 위치를 보내고, 나머지 클라이언트는 받은 위치를 따라간다
    const float netFollowSpeed = 15.0f;
    Vector3 netTargetPos;
    bool hasNetTarget = false;

    // 이동 중 위치 전송 간격. 플레이어 상태 전송(PlayerController.sendInterval 기본값 0.05초)과 맞춘다
    // 매 프레임 보내면 프레임레이트에 따라 전송량이 늘고, 원격 화면에서 블록과 플레이어의 지연이 서로 달라진다
    const float blockSendInterval = 0.05f;
    float nextBlockSendTime = 0.0f;

    void SendBlockMove(Vector3 dir)
    {
        // 간격 안의 이동은 보내지 않는다. 멈추거나 놓을 때 SendBlockStop이 최종 위치를 확정한다
        if (Time.time < nextBlockSendTime) return;
        nextBlockSendTime = Time.time + blockSendInterval;

        Protocol.BlockMoveMessage msg = new Protocol.BlockMoveMessage(
            BackEndMatchManager.GetInstance().GetMySessionId(), BlockId, transform.position, dir);
        BackEndMatchManager.GetInstance().SendDataToInGame<Protocol.BlockMoveMessage>(msg);
    }

    void SendBlockStop()
    {
        // 다음 이동은 바로 보낸다
        nextBlockSendTime = 0.0f;

        Protocol.BlockNoMove msg = new Protocol.BlockNoMove(
            BackEndMatchManager.GetInstance().GetMySessionId(), BlockId, transform.position);
        BackEndMatchManager.GetInstance().SendDataToInGame<Protocol.BlockNoMove>(msg);
    }

    /// <summary>
    /// 다른 클라이언트가 보낸 블록 위치 적용. isStop이면 바로 그 위치로 맞춘다
    /// </summary>
    public void ApplyNetworkPosition(Vector3 pos, bool isStop)
    {
        // 이 클라이언트가 잡고 있는 블록은 자기 위치가 기준이다
        if (myPlayer != null) return;

        if (isStop)
        {
            transform.position = pos;
            hasNetTarget = false;
        }
        else
        {
            netTargetPos = pos;
            hasNetTarget = true;
        }
    }

    #region 걸어서 밀기
    // 방향키로 블록 쪽으로 걸어가면(잡기 키 없이) 플레이어가 이 블록을 민다. 위치 결정과 전송은 미는 클라이언트가 한다
    // 마지막으로 밀린 뒤 이 시간 동안 다시 밀리지 않으면 멈춘 것으로 보고 위치를 확정 전송한다
    const float pushStopDelay = 0.1f;
    bool isPushing = false;
    float lastPushTime = 0.0f;

    /// <summary>
    /// player가 걸어서 밀 수 있는 블록인지. 누가 잡고 있거나, 블럭교환 중이거나, 거미줄로 고정된 블록은 밀리지 않는다
    /// </summary>
    public bool CanBePushedBy(PlayerController player)
    {
        return myPlayer == null && !isChangeActive && !IsLockedFor(player);
    }

    /// <summary>
    /// 걸어서 밀기 이동. 이동 가능 거리는 호출 전에 GetMovableDistance로 제한한다
    /// </summary>
    public void PushMove(Vector3 delta)
    {
        if (delta.sqrMagnitude < 1e-10f) return;

        // 이 클라이언트가 위치를 결정하므로 받은 위치는 더 이상 따라가지 않는다
        hasNetTarget = false;
        transform.position += delta;
        // 물리 갱신보다 프레임이 빠르면 콜라이더가 옛 위치에 남아, 다음 프레임에 이미 겹친 것으로 보고 밀기가 끊긴다
        Physics.SyncTransforms();
        GetBlockData().isMoving = true;
        isPushing = true;
        lastPushTime = Time.time;
        SendBlockMove(delta.normalized);
    }

    void CheckPushStop()
    {
        if (!isPushing || Time.time - lastPushTime < pushStopDelay) return;

        isPushing = false;
        GetBlockData().isMoving = false;
        SendBlockStop();
    }
    #endregion

    /// <summary>
    /// 다른 클라이언트가 옮기는 중인지
    /// </summary>
    public bool IsNetMoving => hasNetTarget;

    /// <summary>
    /// 다른 클라이언트가 옮기는 중이고, 지금 dir 쪽으로 따라가고 있는지
    /// </summary>
    public bool IsNetMovingAlong(Vector3 dir)
    {
        return hasNetTarget && Vector3.Dot(netTargetPos - transform.position, dir.normalized) > 0.001f;
    }

    void FollowNetworkPosition()
    {
        if (!hasNetTarget || myPlayer != null) return;

        transform.position = Vector3.Lerp(transform.position, netTargetPos, Time.deltaTime * netFollowSpeed);
    }
    #endregion

    public void SetcurDir(Vector2 dir,Vector3 curForward)
    {
        curDir = dir;

    }

    // 진행 가능 방향 결정함수 - 목표 방향 , 현재 전방
    public Vector2 DistSelect(Vector3 pos,Vector3 curForward)
    {
        if(pos == Vector3.zero) return Vector2.zero;
        Quaternion rot =  Quaternion.FromToRotation(Vector3.forward, curForward);

        Vector3 vector3 = rot * pos;

        Vector2 dir = new Vector2(vector3.x, vector3.z);
        


        if (Vector2.Dot(JudgeVector[0],dir) > 0)
        {
            if (Vector2.Dot(JudgeVector[1], dir) > 0)
            {
                return Vector2.up;
            }
            else if (Vector2.Dot(JudgeVector[1], dir) < 0)
            {
                return Vector2.right;
            }
            else
            {
                return Vector2.zero;
            }

        }
        else if (Vector2.Dot(JudgeVector[0],dir)< 0)
        {
            if (Vector2.Dot(JudgeVector[1], dir) > 0)
            {
                return Vector2.left;
            }
            else if (Vector2.Dot(JudgeVector[1], dir) < 0)
            {
                return Vector2.down;
            }
            else
            {
                return Vector2.zero;
            }
        }
        else
        {
            return Vector2.zero;
        }


    }

    #endregion

    #region 승리판정관련

    public void VictoryDecide(Team BeaconTeam)
    {
        if (BeaconTeam == Team.NotSetting) return;

        if(myTeam == BeaconTeam)
        {
            // 승리시 동작할것 실행

            Debug.Log($"{myTeam} Victory!!");
        }

    }

    void IBlock.Initialize(int blockNum, int type, Vector3 position)
    {
        throw new System.NotImplementedException();
    }




    #endregion



}
