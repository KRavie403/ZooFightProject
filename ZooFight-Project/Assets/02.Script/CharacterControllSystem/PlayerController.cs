using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using DataScripts;
using Protocol;
using BackEnd;
using BackEnd.Tcp;
using Unity.Mathematics;

public class PlayerController : MovementController, IHitScanTarget , IHitScanner , IObjectId
{
    
    #region 참조 변수 목록
    public enum pState
    {
        Create = 0, 
        Idle,
        Move,
        Jump,
        ItemReady,
        ItemUse,

        Down,
        Recovery,


        GameReady,
        GameEnd,
        StateCount
    }

    // 캐릭터동작에 필요한 함수들 목록
    public enum pFunc
    {
        Move,
        Jump,
        ItemReady,
        ItemUse,
        ItemRelease,
        BasicAttack,
        EnterSuperArmor,

        AllStop,
        FuncCount
    }

    [SerializeField]
    private pState State;
    protected StateMachine PlayerSM;

    // 기본 모든 상태목록
    public Dictionary<pState, BaseState> p_States = new Dictionary<pState, BaseState>();
    // 슈퍼아머 상태 목록
    public Dictionary<pState, BaseState> S_States = new Dictionary<pState, BaseState>();

    // 쓰러진(Down) 상태일 때 true
    public bool IsDown => PlayerSM.CurrentState == p_States[pState.Down];

    [Header("Controlls")]
    public LayerMask groundMask;

    [Range(-1.0f, 1.0f)]
    public float AxisX, AxisY = 0;

    public Vector3 Dir => Vector3.right * AxisX + Vector3.forward * AxisY;
    public Vector3 curNetPos = Vector3.zero;
    public Vector3 curNetRot = Vector3.zero;
    public Vector2 curNetAxis = Vector2.zero;
    public float curNetDist = 0.0f;
    public bool curNetIsRunning;

    public CharacterCamera TargetCamera;

    public GrabPoint grabPoint;
    public Transform AttackPoint;
    public Transform ItemPoint;
    // 머리(귀 포함)의 반지름 (캐릭터 크기 1 기준). 손에 든 아이템이 머리를 뚫지 않게 할 때 쓴다
    [SerializeField] float headRadius = 0.21f;
    public float HeadRadius => headRadius;


    // 이펙트 작용점
    [Header("EffectPoint")]
    public Transform StunEffectPoint;
    public Transform BuffEffectPoint;
    public Transform SlowEffectPoint;
    public Transform ReverseEffectPoint;


    public Items curItems;

    CharacterData myData;
    C_MovementData movementData;


    [SerializeField] private float sendInterval = 0.05f;
    private float sendTimer;

    public bool isPlayersConrtol
    {
        get
        {
            if (Gamemanager.Inst.currentPlayer == this)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    bool isMoving 
    {
        get
        {
            if (isPlayersConrtol || IsAIControlled)
            {
                if (AxisX == 0 && AxisY == 0)
                {
                    return false;
                }
                else
                {
                    return true;
                }
            }
            else
            {
                if (curNetPos == transform.position)
                {
                    return false;
                }
                else
                {
                    return true;
                }
            }
        }
    }



    bool isSuperArmor = false;
    bool isUIOpen = false;
    bool isRunning = false;
    bool isJump = false;
    bool isAbleMove = false;

    // 기절/속박으로 이동이 막히는 종료 시각. 겹쳐 걸리면 더 늦게 끝나는 쪽을 따른다
    float moveLockEndTime = 0.0f;
    bool IsMoveLocked => Time.time < moveLockEndTime;

    // 기절이 끝나는 시각. 기절 중에는 아이템을 준비/사용할 수 없다 (속박은 이동만 막는다)
    float stunEndTime = 0.0f;
    bool IsStunned => Time.time < stunEndTime;
    // 기절 중 머리 위에 재생하는 별 이펙트 (프리팹 안 EF_Stun, Play On Awake 꺼짐)
    ParticleSystem[] stunParticles = new ParticleSystem[0];

    // 쓰러짐(Down) 유지 시간과 일어나는(Recovery) 시간. 방어막이 깨질 때 쓰러진다 (임시값)
    [SerializeField] float downTime = 2.0f;
    [SerializeField] float wakeUpTime = 0.5f;
    public float DownTime => downTime;
    public float WakeUpTime => wakeUpTime;

    /// <summary>
    /// time초 동안 이동·점프·아이템 준비/사용을 막는다 (기절과 같은 잠금). 쓰러짐·일어남 상태에서 쓴다
    /// </summary>
    public void LockActions(float time)
    {
        moveLockEndTime = Mathf.Max(moveLockEndTime, Time.time + time);
        stunEndTime = Mathf.Max(stunEndTime, Time.time + time);
    }

    [SerializeField]
    bool isForceMoving = false;
    
    [SerializeField]
    bool isPushing = false;
    bool isSliding = false;
    bool isBind = false;
    bool isSlow = false;
    bool isStun = false;
    
    // 샌드박스 모드의 AI 캐릭터를 이 클라이언트(호스트)가 조종하는지. 내 캐릭터와 같은 규칙으로 여기서 움직이고 판정한다
    public bool IsAIControlled { get; private set; } = false;
    SessionId aiSession;

    /// <summary>
    /// 이 클라이언트가 AI 캐릭터를 조종할지 정한다 (SandboxAIPlayer가 호스트일 때만 켠다)
    /// </summary>
    public void SetAIControl(bool isControlled, SessionId session)
    {
        aiSession = session;
        if (IsAIControlled == isControlled) return;
        IsAIControlled = isControlled;
        // 조종을 넘기면 지금 자리에서 받은 위치를 따라가기 시작한다
        curNetPos = transform.position;
        curNetRot = transform.eulerAngles;
    }

    // 이 캐릭터의 상태를 알릴 때 쓰는 세션. AI는 호스트가 AI의 세션으로 대신 알린다
    SessionId MySession => IsAIControlled ? aiSession : BackEndMatchManager.GetInstance().GetMySessionId();

    /// <summary>
    /// 지금 입력으로 움직일 수 있는지 (기절, 속박, 쓰러짐, 밀려남이면 false)
    /// </summary>
    public bool CanControlMove => !IsMoveLocked && !isForceMoving;

    /// <summary>
    /// 이동 입력의 방향(월드, 수평). 입력이 없으면 zero. 다른 플레이어의 캐릭터는 받은 입력을 쓴다
    /// </summary>
    public Vector3 GetMoveIntent()
    {
        Vector2 axis = isOwner ? new Vector2(AxisX, AxisY) : curNetAxis;
        if (axis == Vector2.zero) return Vector3.zero;
        return MakeDir(axis.x, axis.y);
    }

    // 사용자의 캐릭터 여부 (호스트가 조종하는 AI 포함)
    bool isOwner 
    { 
        get
        {
            if(Gamemanager.Inst.currentPlayer == this || IsAIControlled)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
    }


    public bool isCrashed = false;
    public bool isKeyReverse;

    public bool isGrab;


    #region 히트스캔코드

    #region Object ID

    int IObjectId.ObjectId => myObjectNum;

    ObjectType IObjectId.ObjectType => myObjType;

    #endregion

    Component IHitScanner.myComp => this as Component;
    Component IHitScanTarget.myComp => this as Component;

    int IHitScanTarget.testcode => TestCode;
    public int TestCode = 0;
    Component[] myTarget;
    Component[] IHitScanner.myTargets => myTarget;


    void IHitScanner.AddTarget(Component[] target)
    {
        
    }

    void IHitScanner.Hit()
    {

    }


    /// <summary>
    /// 타격을 전달받은 주체가 플레이어일때 
    /// </summary>
    /// <param name="component"></param>
    void IHitScanTarget.Hit(Component component)
    {
        Debug.Log(component);

        if (component.GetComponent<ScanTester>() != null) 
        {
            Debug.Log("Scanned");
            PushedOut(component.transform.position, 5.5f, 10.0f);
            return;
        }
        // 주체가 플레이어일때
        if (component.GetComponent<PlayerController>() != null)
        {

        }
        // 주체가 아이템일때
        else if (component.GetComponent<Items>() != null) 
        {
            // 아이템 효과는 맞은 플레이어 본인의 클라이언트에서만 적용한다
            // (각 클라이언트가 아이템 동작을 똑같이 재생하므로, 다른 클라이언트의 캐릭터에는 적용하지 않는다)
            // 효과로 바뀐 위치와 상태는 본인 클라이언트의 이동 동기화로 전달된다
            // 승패가 정해진 뒤에는 맞지 않는다 (승패 모션 유지)
            if (Gamemanager.Inst.IsGameEnd) return;

            Items item = component.GetComponent<Items>();
            if (!isOwner)
            {
                // 다른 플레이어의 캐릭터는 효과 없이 맞는 모습만 보여 준다
                if (item.myCode == ItemCode.Bomb || item.myCode == ItemCode.ToyHammer || item.myCode == ItemCode.WhippingMachine) PlayHit();
                if (item.myCode == ItemCode.InkBomb)
                {
                    PlayLightHit();
                    CharacterInk.Play(gameObject, item.Value2);
                }
                if (item.myCode == ItemCode.MinimalRazer) GetShrink(item.Value1);
                if (item.myCode == ItemCode.ToyHammer) StartCoroutine(ShowRemoteStun(item.Value2));
                if (item.myCode == ItemCode.BananaTrap && !IsHitMotionBlocked) StartCoroutine(ShowRemoteSlip(item.Value3 / item.Value1));
                return;
            }

            switch (item.myCode)
            {
                case ItemCode.Bomb:
                    PushedOut(component.transform.position, component.GetComponent<Item_Bomb>().Value3, 10.0f);
                    // 같은 팀이 던진 폭탄에는 피해 없이 밀려나기만 한다
                    if (!item.IsUsedByTeamOf(this)) GetDamaged(component.GetComponent<Item_Bomb>().Value1);
                    PlayHit();
                    break;
                case ItemCode.BananaTrap:
                    // 바라보는 방향이 아니라 움직이던 방향으로 미끄러진다
                    Slide(GetMoveVector(),component.GetComponent<Item_BananaTrap>().Value3,component.GetComponent<Item_BananaTrap>().Value1);
                    break;
                case ItemCode.BlockChangeScroll:
                    //미동작
                    break;
                case ItemCode.CurseScroll:
                    GetCrowdControl(StatusCode.Reverse,component.GetComponent<Item_CurseScroll>().Value1);

                    RunEffect msg = new RunEffect(MySession,EffectCode.E_CurseScroll);
                    BackEndMatchManager.GetInstance().SendDataToInGame<RunEffect>(msg);

                    break;
                case ItemCode.SpiderBomb:
                    GetCrowdControl(StatusCode.Slow,component.GetComponent<Item_SpiderBomb>().Value2,component.GetComponent<Item_SpiderBomb>().Value1);
                    break;
                case ItemCode.InkBomb:
                    GetCrowdControl(StatusCode.Blind, component.GetComponent<Item_InkBomb>().Value2, component.GetComponent<Item_InkBomb>().Value1);
                    PlayLightHit();
                    CharacterInk.Play(gameObject, item.Value2);
                    break;
                case ItemCode.WhippingMachine:
                    PushedOut(component.transform.position, component.GetComponent<Item_WhippingMachine>().PushDistance, item.Value1);
                    PlayHit();
                    break;
                case ItemCode.MinimalRazer:
                    GetShrink(item.Value1);
                    break;
                case ItemCode.ToyHammer:
                    GetDamaged(component.GetComponent<Item_ToyHammer>().Value1);
                    GetCrowdControl(StatusCode.Stun, component.GetComponent<Item_ToyHammer>().Value2);
                    PlayHit();
                    break;
                default:
                    break;
            }
        }
    }

    System.Type IHitScanTarget.GetMyType() 
    { 
        return GetType();
    }

    #endregion

    #endregion

    #region Monobehavior
    protected override void Awake()
    {
        base.Awake();
        AxisX = 0;
        AxisY = 0;
        TargetCamera = GetComponentInChildren<CharacterCamera>();
        grabPoint = GetComponentInChildren<GrabPoint>();
        // 프리팹 안 기절 이펙트(StunPoints/EF_Stun). 바나나 이펙트가 나중에 같은 위치에 붙으므로 생성 시점에 모아 둔다
        stunParticles = StunEffectPoint != null ? StunEffectPoint.GetComponentsInChildren<ParticleSystem>(true) : new ParticleSystem[0];

    }

    // Start is called before the first frame update
    protected override void Start()
    {
        // 나중에는 패킷 묶는곳에 던지고 묶인 패킷을 주기적으로 전송하기
        //Gamemanager.OnPollingRate += () => ;
        PlayerSM = new StateMachine();

        p_States.Add(pState.Create, new Character_Create(this, PlayerSM));

        p_States.Add(pState.Idle, new Character_Idle(this, PlayerSM));
        p_States.Add(pState.Move, new Character_Move(this, PlayerSM));
        p_States.Add(pState.Jump, new Character_Jump(this, PlayerSM));

        p_States.Add(pState.ItemReady, new Characater_ItemReady(this, PlayerSM));
        p_States.Add(pState.ItemUse, new Character_ItemUse(this, PlayerSM));

        p_States.Add(pState.Down, new Character_Down(this, PlayerSM));
        p_States.Add(pState.Recovery, new Character_Recovery(this, PlayerSM));

        BaseSpeedRate = 1.0f;

        //CharacterInitalize(myTeam, SessionId, CharacterID);

        StateInitiate();

        PlayerSM.Initalize(p_States[pState.Create]);

        CharacterInitate();

        StartCoroutine(StaminaWork());
    }

    // Update is called once per frame
    protected override void Update()
    {
        base.Update();
        pushPose?.Restore();
        //MoveStateCheck();
        PlayerSM.CurrentState.LogicUpdate();
        //if (Input.GetKeyDown(KeyCode.Space))
        //{
        //    Slide(transform.forward, 1, 0.5f);
        //}
        //CharacterMove(AxisX, AxisY,isDenial);

        if (isOwner)
        {
            UpdateGrabAlign();
            UpdateCharacterGrab();
            StatusPolling();
            // AI는 아직 아이템을 쓰지 않으므로 받지 않는다
            if (!IsAIControlled) AutoGiveItem();
            SendHpIfChanged();
        }
        else
        {
            UpdateCharacterGrab();
            // 다른 플레이어의 아이템은 메시지로 받는다. 여기서는 상태 창에 보여 줄 시간만 잰다
            UpdateItemGiveTimer();
        }

        UpdateUpperBodyLayer();
        UpdateRunDust();
        UpdateSlideMotion();

    }
    protected override void LateUpdate()
    {
        base.LateUpdate();
        //PlayerSM.CurrentState.PhysicsUpdate();

        // 애니메이션이 적용된 뒤 손 위치를 읽어야 하므로 LateUpdate에서 한다
        UpdatePushPose();
        UpdateItemCarry();
        HoldDrinkItem();
        UpdateThrowPreview();

    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();

    }

    #endregion

    public void StateInitiate()
    {
        for (int i = 0; i < (int)pState.StateCount; i++)
        {
            if (p_States.ContainsKey((pState)i))
            {
                p_States[(pState)i].Initate();
            }
        }
    }

    #region 정보 폴링

    /// <summary>
    /// 현재 이 캐릭터의 상태정보 전송
    /// </summary>
    Vector3 sentAIPos, sentAIRot, sentAIAxis;
    float nextAIIdleSendTime = 0.0f;

    public void StatusPolling()
    {
        sendTimer += Time.deltaTime;

        if (sendTimer < sendInterval)
            return;

        sendTimer = 0;

        C_MovementData data =
            new C_MovementData(MySession);

        data.curPos = transform.position;
        data.curRot = transform.eulerAngles;

        data.curAxis = new Vector3(AxisX, 0f, AxisY);

        // AI는 여러 명을 호스트 한 명이 보내므로, 가만히 있으면 1초에 한 번만 보낸다
        if (IsAIControlled)
        {
            if (data.curPos == sentAIPos && data.curRot == sentAIRot && data.curAxis == sentAIAxis && Time.time < nextAIIdleSendTime) return;
            sentAIPos = data.curPos;
            sentAIRot = data.curRot;
            sentAIAxis = data.curAxis;
            nextAIIdleSendTime = Time.time + 1.0f;
        }

        BackEndMatchManager.GetInstance()
            .SendDataToInGame(data);
    }

    /// <summary>
    /// 현재 이 캐릭터의 상태정보 취합
    /// </summary>
    public void StatusRenewal()
    {

    }

    /// <summary>
    /// 
    /// </summary>
    public void InsertPlayerInfo()
    {

    }

    /// <summary>
    /// 플레이어 정보주입 - 세션id , 팀 , 플레이어 id
    /// 정보주입 전까지는 생성상태 유지될수 있도록 유지 필요
    /// </summary>
    /// <param name="PlayerTeam"></param>
    /// <param name="SessionID"></param>
    /// <param name="PlayerID"></param>
    public void CharacterInitalize(Team PlayerTeam,int SessionID,int PlayerID)
    {
        myTeam = PlayerTeam;
        SessionId = SessionID;
        CharacterID = PlayerID;
        Gamemanager.Inst.GetTeam(PlayerTeam).Add(CharacterID, this);
        Gamemanager.Inst.GetTeamId(PlayerTeam).Add(CharacterID);
    }

    public void CharacterInitate()
    {
        PlayerSM.ChangeState(p_States[pState.Idle]);
    }
    public void StateChanged()
    {
        //switch (switch_on)
        //{
        //    default:
        //}
    }

    #endregion

    #region 캐릭터 무브먼트

    public IEnumerator ForceMovement;

    #region 캐릭터 이동

    public void SetIsMoving(bool IsMoving)
    {
        //isMoving = IsMoving;
    }
    public bool GetIsMoving()
    {
        return isMoving;
    }

    // 이번 프레임에 입력 이동(BasicMove)으로 실제로 움직였는지. 잡은 블록이 이 값을 보고 따라온다
    // 기절, 넉백, 미끄러짐, 아이템 사용처럼 입력 이동이 실행되지 않는 프레임에는 false로 남는다
    bool movedByInput = false;

    /// <summary>
    /// 이번 프레임에 입력 이동이 있었는지 확인하고 표시를 지운다 (잡은 블록이 프레임마다 한 번 호출)
    /// </summary>
    public bool ConsumeInputMove()
    {
        bool moved = movedByInput;
        movedByInput = false;
        return moved;
    }


    public void SetRunning(bool IsRunning)
    {
        isRunning = IsRunning;
    }

    // 실제로 달리는지. 달리기 키를 누르고 있어도 마시는 동안, 탈진한 동안, 캐릭터를 잡거나 잡힌 동안은 걷는다
    bool IsRunActive => isRunning && !isDrinking && !IsExhausted && !IsHoldingCharacter && !IsHeldByCharacter;

    // 달리기, 탈진, 소인화를 모두 반영한 지금 이동 속도
    float CurMoveSpeed => MoveSpeed
        * (IsRunActive ? RunSpeedRate : 1.0f)
        * (IsExhausted ? exhaustSpeedRate : 1.0f)
        * (IsShrunk ? shrinkRate : 1.0f)
        * (IsHoldingCharacter ? grabberSpeedRate : 1.0f)
        * (IsHeldByCharacter ? grabbedSpeedRate : 1.0f);

    // 블록을 옮길 때(밀기, 잡고 밀고 당기기)의 속도. 걷는 속도의 배수다. 블록이 무겁게 느껴지도록 걷기보다 느리다
    const float walkPushRate = 0.6f;
    const float runPushRate = 0.8f;
    // 블록에 힘을 주기 시작해서 움직일 때까지 버티는 시간과, 그 뒤 제 속도가 될 때까지의 시간
    const float pushStartDelay = 0.15f;
    const float pushRampTime = 0.5f;
    // 이 시간보다 오래 힘을 주지 않으면 처음부터 다시 버틴다. 화면이 순간 끊긴 프레임은 계속 민 것으로 본다
    const float pushResetTime = 0.15f;
    BlockObject heavyBlock = null;
    Vector3 heavyDir = Vector3.zero;
    float heavyTime = 0.0f;
    float heavyHold = 0.0f;

    /// <summary>
    /// dir 쪽으로 블록을 옮기려는 이번 프레임의 이동에 곱할 배수. 힘을 주는 동안 매 프레임 한 번 부른다
    /// </summary>
    float GetPushScale(BlockObject block, Vector3 dir)
    {
        bool isKeepPushing = block == heavyBlock && Vector3.Dot(dir, heavyDir) > 0.9f && Time.time - heavyTime <= Mathf.Max(pushResetTime, Time.deltaTime * 1.5f);
        heavyHold = isKeepPushing ? heavyHold + Time.deltaTime : 0.0f;
        heavyBlock = block;
        heavyDir = dir;
        heavyTime = Time.time;

        // 버티는 동안에도 아주 조금은 움직여, 미는 중으로 처리되게 한다
        float ramp = Mathf.Lerp(0.02f, 1.0f, Mathf.SmoothStep(0.0f, 1.0f, (heavyHold - pushStartDelay) / pushRampTime));
        return ramp * (IsRunActive ? runPushRate / Mathf.Max(RunSpeedRate, runPushRate) : walkPushRate);
    }

    public bool GetIsRunning()
    {
        return isRunning;
    }

    //작업 필요
    public void MoveStateCheck()
    {
        if (isJump)
        {
            return;
        }
        if (isForceMoving)
        {
            return;
        }

        if (isMoving)
        {

            PlayerSM.ChangeState(p_States[pState.Move]);
            SetIsMoving(true);
        }
        else
        {

            PlayerSM.ChangeState(p_States[pState.Idle]);
            SetIsMoving(false);
        }

    }

    #region 이동관련 신규코드


    //public void Move()
    //{
    //    float Speed = isRunning ? MoveSpeed * RunSpeedRate : MoveSpeed;

    //    if (!isForceMoving)
    //    {
    //        // 구조 변환 예정
    //        if (isOwner)
    //        {
    //            PlayerMove(new Vector2(AxisX, AxisY), transform.forward, Speed * Time.deltaTime);
    //        }
    //        else
    //        {
    //            PlayerMove(curNetPos, curNetRot,curNetDist);
    //        }
    //    }

    //}
    public void Move()
    {
        float Speed = CurMoveSpeed;

        if (isForceMoving)
            return;

        if (isOwner)
        {
            // 기절/속박 중에는 입력으로 이동하지 않는다
            if (IsMoveLocked)
            {
                MoveMotionStop();
                return;
            }

            // 내 캐릭터는 입력으로 이동
            PlayerMove(
                new Vector2(AxisX, AxisY),
                transform.forward,
                Speed * Time.deltaTime
            );
        }
        else
        {
            // 다른 플레이어는 받은 위치를 따라감
            NetworkMove();
        }
    }

    private void NetworkMove()
    {
        transform.position = Vector3.Lerp(
        transform.position,
        curNetPos,
        Time.deltaTime * 15f
    );

        transform.rotation = Quaternion.Lerp(
            transform.rotation,
            Quaternion.Euler(curNetRot),
            Time.deltaTime * 15f
        );

        UpdateMoveAnimation(curNetAxis);
        //transform.position = Vector3.Lerp(
        //    transform.position,
        //    curNetPos,
        //    Time.deltaTime * 15f
        //);

        //transform.rotation = Quaternion.Lerp(
        //    transform.rotation,
        //    Quaternion.Euler(curNetRot),
        //    Time.deltaTime * 15f
        //);
    }

    // MoveAxisX/Y가 목표값을 따라가는 시간(초). Walking/Running 블렌드 트리의 방향 전환에 쓰인다
    const float moveAxisDampTime = 0.08f;

    // 방향키를 바꾸는 사이 모든 키가 잠깐 떨어진 프레임에는 이동 모션을 멈추지 않는다.
    // Walking/Running → Idle 전환은 Exit Time 없이 바로 시작하고, 진행 중인 이 전환은 다시 이동 상태로 끊기지 않아서
    // 짧은 정지에도 Idle을 거쳐 0.25초씩 두 번 전환되기 때문이다
    const float moveStopGraceTime = 0.1f;
    float lastMoveAnimTime = -1.0f;

    // 이동 중 MoveAxis 방향이 도는 속도(도/초). 반대 방향까지 약 0.2초
    const float moveAxisTurnSpeed = 900.0f;

    /// <summary>
    /// 현재 MoveAxis를 목표 방향으로 각속도만큼 회전시키고, 크기는 moveAxisDampTime 정도에 걸쳐 맞춘다.
    /// 각도는 0 = 앞(+Y), 90 = 오른쪽(+X). 정반대로 바꿀 때는 앞쪽을 거쳐 돈다(앞뒤 반전은 옆을 거친다)
    /// </summary>
    Vector2 RotateMoveAxis(Vector2 current, Vector2 target)
    {
        float curMag = current.magnitude;
        float tgtMag = target.magnitude;
        if (curMag < 0.05f || tgtMag < 1e-4f)
            return target;

        float curAngle = Mathf.Atan2(current.x, current.y) * Mathf.Rad2Deg;
        float tgtAngle = Mathf.Atan2(target.x, target.y) * Mathf.Rad2Deg;
        float delta = Mathf.DeltaAngle(curAngle, tgtAngle);

        // 거의 정반대면 어느 쪽으로 돌지 정한다: 중간 각도가 앞(0도)에 더 가까운 쪽
        if (Mathf.Abs(delta) > 179.0f)
        {
            float viaPlus = Mathf.Abs(Mathf.DeltaAngle(curAngle + 90.0f, 0.0f));
            float viaMinus = Mathf.Abs(Mathf.DeltaAngle(curAngle - 90.0f, 0.0f));
            delta = viaPlus <= viaMinus ? 180.0f : -180.0f;
        }

        float step = moveAxisTurnSpeed * Time.deltaTime;
        float angle = curAngle + Mathf.Clamp(delta, -step, step);
        float mag = Mathf.MoveTowards(curMag, tgtMag, Time.deltaTime / moveAxisDampTime);

        float rad = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * mag;
    }

    private void UpdateMoveAnimation(Vector2 axis)
    {
        if (axis == Vector2.zero)
        {
            MoveMotionStop();
            return;
        }

        float targetX = Mathf.Clamp(axis.x * MotionSpeed, -1f, 1f);
        float targetY = Mathf.Clamp(axis.y * MotionSpeed, -1f, 1f);
        if (myAnim.GetBool("IsMoving") && isGrab)
        {
            // 블록을 잡고 밀고 당길 때는 축 방향 성분만 바뀌므로 기존처럼 moveAxisDampTime에 걸쳐 따라간다
            myAnim.SetFloat("MoveAxisX", targetX, moveAxisDampTime, Time.deltaTime);
            myAnim.SetFloat("MoveAxisY", targetY, moveAxisDampTime, Time.deltaTime);
        }
        else if (myAnim.GetBool("IsMoving"))
        {
            // 이동 중 방향을 바꿀 때는 방향(각도)과 크기를 나눠 따라간다.
            // 값을 직선으로 보간하면 반대 방향으로 바꿀 때 블렌드 트리 중앙(Standing Idle)을 지나 멈췄다 다시 걷는 것처럼 보인다
            Vector2 next = RotateMoveAxis(
                new Vector2(myAnim.GetFloat("MoveAxisX"), myAnim.GetFloat("MoveAxisY")),
                new Vector2(targetX, targetY));
            myAnim.SetFloat("MoveAxisX", next.x);
            myAnim.SetFloat("MoveAxisY", next.y);
        }
        else
        {
            // 정지에서 출발할 때는 바로 넣는다. 0부터 따라가면 그동안 블렌드 트리 중앙(Standing Idle)이 재생되어 걸음이 늦게 나온다
            myAnim.SetFloat("MoveAxisX", targetX);
            myAnim.SetFloat("MoveAxisY", targetY);
        }

        myAnim.SetBool("IsMoving", true);
        // 미는 모션은 Walking 상태에만 있으므로(PushBlend), 달리며 밀 때도 모션은 Walking을 쓴다. 속도는 runPushRate로 줄인다
        bool isRunMotion = IsRunActive && !IsPushingBlock();
        if (myAnim.GetBool("IsRunning") != isRunMotion)
            CrossFadeRunKeepingPhase(isRunMotion);
        myAnim.SetBool("IsRunning", isRunMotion);
        lastMoveAnimTime = Time.time;
    }

    // Walking ↔ Running 전환 시간 (BasicMoving.controller의 두 전환과 같은 값). 앞으로 갈 때는 클립이 달라(Happy Walk ↔ Fast Run) 이 시간에 걸쳐 섞는다
    const float runTransitionTime = 0.25f;
    // 옆·뒤로 갈 때의 전환 시간. 걷기와 달리기가 같은 클립을 재생 속도만 바꿔 쓰고 위상도 맞추므로 오래 섞을 필요가 없다.
    // 0.25초 동안 섞으면 느린 걸음과 빠른 걸음이 겹쳐 가속하는 것처럼 보여 반응이 늦게 느껴진다
    const float runTransitionTimeSameClip = 0.08f;

    /// <summary>
    /// 이동 중 Shift로 걷기와 달리기를 바꿀 때, 다음 상태를 지금 걸음의 위상(normalizedTime)에서 시작한다.
    /// Animator 조건 전환은 다음 상태를 처음(0)부터 재생해서, 옆·뒤처럼 같은 클립을 속도만 바꿔 쓰는 방향에서도
    /// 섞이는 0.25초 동안 발 위치가 어긋나 전환이 늦고 끊겨 보인다
    /// </summary>
    void CrossFadeRunKeepingPhase(bool toRun)
    {
        if (myAnim.IsInTransition(0)) return;   // 이미 전환 중이면 Animator 조건 전환에 맡긴다
        AnimatorStateInfo cur = myAnim.GetCurrentAnimatorStateInfo(0);
        if (!cur.IsName(toRun ? "Walking" : "Running")) return;

        float phase = Mathf.Repeat(cur.normalizedTime, 1.0f);

        // 앞으로 가는 비중만큼 긴 전환 시간을 쓴다 (옆·뒤는 같은 클립이라 짧게)
        Vector2 dir = new Vector2(myAnim.GetFloat("MoveAxisX"), myAnim.GetFloat("MoveAxisY"));
        float forwardShare = dir.sqrMagnitude > 1e-4f ? Mathf.Clamp01(dir.normalized.y) : 1.0f;
        float duration = Mathf.Lerp(runTransitionTimeSameClip, runTransitionTime, forwardShare);

        // 전환 길이는 지금 상태 길이에 대한 비율, 시작 시간은 다음 상태의 정규화 시간으로 준다
        myAnim.CrossFade(toRun ? "Running" : "Walking", duration / Mathf.Max(cur.length, 0.01f), 0, phase);
    }

    /// <summary>
    /// 지금 입력으로 움직이는 방향(월드). 멈춰 있으면 바라보는 방향
    /// </summary>
    public Vector3 GetMoveVector()
    {
        Vector3 axis = new Vector3(AxisX, 0.0f, AxisY);
        if (axis.sqrMagnitude < 0.01f) return transform.forward;
        return transform.TransformDirection(axis).normalized;
    }

    /// <summary>
    /// 플레이어의 이동동작
    /// </summary>
    /// <param name="Axis">플레이어의 전방기준 이동방향</param>
    /// <param name="rot">플레이어의 전방벡터</param>
    /// <param name="dist">플레이어의 이동거리</param>
    /// <param name="e"></param>
    public void PlayerMove(Vector2 Axis, Vector3 rot, float dist, UnityAction e = null)
    {
        BasicMove(Axis, rot, dist);

    }


    public Quaternion GetCharacterRot()
    {
        return transform.rotation;
    }

    public void BasicMove(Vector2 Axis, Vector3 rot, float dist)
    {
        // 이동거리가 0일때 모션정지
        if (dist == 0)
        {
            MoveMotionStop();
            return;
        }
        // Axis가 없을때 정지
        if (Axis == Vector2.zero)
        {
            MoveMotionStop();
            return;
        }


        // 블록을 잡은 직후 위치와 방향을 맞추는 동안에는 입력으로 움직이지 않는다
        if (isGrabAligning)
        {
            MoveMotionStop();
            return;
        }

        Vector3 Direction = new Vector3(Axis.x, 0, Axis.y);
        Direction = Vector3.Normalize(Direction);

        Vector3 moveDelta = MakeDir(AxisX, AxisY) * dist;
        Vector2 animAxis = Axis;

        // 블록을 잡은 동안에는 잡을 때 정한 블록 축으로만 이동한다 (밀고 당기기)
        // 축과 비스듬한 입력은 축 방향 성분만큼만 움직이고, 축과 수직인 입력은 움직이지 않는다
        if (isGrab && grabPoint.curGrabBlock != null && grabPoint.curGrabBlock.GrabAxis != Vector3.zero)
        {
            Vector3 grabAxis = grabPoint.curGrabBlock.GrabAxis;
            float along = Vector3.Dot(moveDelta, grabAxis);
            if (Mathf.Abs(along) > 1e-6f) along *= GetPushScale(grabPoint.curGrabBlock, grabAxis * Mathf.Sign(along));

            // 블록이 벽이나 다른 블록에 막히면 플레이어도 그 거리까지만 움직인다 (블록 안으로 파고들지 않게)
            float sign = Mathf.Sign(along);
            float movable = grabPoint.curGrabBlock.GetMovableDistance(grabAxis * sign, Mathf.Abs(along), this);
            moveDelta = grabAxis * (sign * movable);

            // 잡고 밀거나 당길 때도 그냥 밀 때와 같은 미는 자세를 쓴다. 막힌 채 당기는 것은 멈춘 것으로 본다
            bool isGrabPushing = Mathf.Abs(along) > 1e-6f && Vector3.Dot(grabAxis * sign, grabFaceNormal) < 0.0f;
            if (isGrabPushing || moveDelta.sqrMagnitude >= 1e-8f)
            {
                lastPushContactTime = Time.time;
                pushedBlock = grabPoint.curGrabBlock;
            }

            if (moveDelta.sqrMagnitude < 1e-8f)
            {
                // 막혀서 움직이지 않아도 미는 동안은 미는 모션을 유지한다
                Vector3 localPush = Quaternion.Inverse(transform.rotation) * -grabFaceNormal;
                if (isGrabPushing) UpdateMoveAnimation(new Vector2(localPush.x, localPush.z));
                else MoveMotionStop();
                return;
            }

            // 이동 모션은 실제로 움직이는 방향(캐릭터 기준)으로 맞춘다
            Vector3 localMove = Quaternion.Inverse(transform.rotation) * moveDelta.normalized;
            animAxis = new Vector2(localMove.x, localMove.z);
        }
        else if (!isGrab && TryPushBlock(ref moveDelta))
        {
            if (moveDelta.sqrMagnitude < 1e-8f)
            {
                // 블록이 막혀 움직이지 않아도, 면에 닿아 밀고 있으면 미는 모션을 유지한다
                if (IsPushingBlock()) UpdateMoveAnimation(animAxis);
                else MoveMotionStop();
                return;
            }

            Vector3 localMove = Quaternion.Inverse(transform.rotation) * moveDelta.normalized;
            animAxis = new Vector2(localMove.x, localMove.z);
        }
        else if (!isGrab)
        {
            moveDelta = LimitWalk(moveDelta);
        }

        transform.position += moveDelta;
        movedByInput = true;

        if (isGrab)
        {
            Vector2 BlockDir = Vector2.zero;
            BlockDir = grabPoint.curGrabBlock.DistSelect(Direction, transform.forward);
            grabPoint.curGrabBlock.SetcurDir(BlockDir, transform.forward);

            // 블록 위치 전송은 블록을 실제로 옮기는 BlockObject.BlockMove에서 BlockMoveMessage로 한다.
            // (DataScripts.BlockData는 type 값이 Protocol.Type.PlayerAttack과 겹쳐 수신 측에서 공격 처리로 해석된다)
        }

        //myAnim.SetFloat("MoveAxisX", Mathf.Clamp(AxisX * MotionSpeed, -1.0f, 1.0f));
        //myAnim.SetFloat("MoveAxisY", Mathf.Clamp(AxisY * MotionSpeed, -1.0f, 1.0f));

        //myAnim.SetBool("IsMoving", true);
        //if (isRunning)
        //{
        //    myAnim.SetBool("IsRunning", true);
        //}
        //else
        //{
        //    myAnim.SetBool("IsRunning", false);
        //}
        UpdateMoveAnimation(animAxis);

    }
     
    public void BasicMove()
    {
        float Speed = CurMoveSpeed;
        
        BasicMove(curNetAxis, curNetRot, Time.deltaTime * Speed);

    }

    public void MoveMotionStop()
    {
        if (Time.time - lastMoveAnimTime < moveStopGraceTime) return;

        myAnim.SetBool("IsMoving", false);
        myAnim.SetBool("IsRunning", false);
        // MoveAxisX/Y는 마지막 방향을 그대로 둔다. 0으로 내리면 Walking/Running → Idle 전환 중 블렌드 트리 중앙(Standing Idle)을 거쳐
        // 정지 자세가 두 번 바뀐다. 다음 출발 때 UpdateMoveAnimation이 새 값을 바로 넣는다
    }

    public void SendPlayerMove()
    {
        Vector2 Axis = new Vector2(AxisX, AxisY);
        Vector3 rot = transform.forward;
        float dist = Time.deltaTime;
    }

    #endregion
      

    public void CurAxisMove()
    {
        //CharacterMove(AxisX, AxisY, isDenial);
        if(!isForceMoving)
        {
            //CharacterMove(myData.isDenial, AxisX, AxisY);
        }
    }

    /// <summary>
    /// 사용자의 직접 조작에 의한 이동함수
    /// </summary>
    /// <param name="AxisX"></param>
    /// <param name="AxisY"></param>
    public void PlayersMove(float AxisX , float AxisY)
    {


        // 입력 이동값이 0일때 아무것도안하기
        if (AxisX == 0 && AxisY == 0)
        {
            MoveMotionStop();
            return;
        }

        Vector3 Direction = Vector3.Normalize(new Vector3 (AxisX,0,AxisY));

        float Speed = CurMoveSpeed;

        // 프로토콜 전송용 벡터
        Vector3 Dir = MakeDir(AxisX, AxisY);
        //transform.Translate(MoveSpeed * duringTime.deltaTime * Direction, Space.Self);
        transform.position += MakeDir(AxisX, AxisY) * Speed * Time.deltaTime;

        if (isGrab)
        {
            Vector2 BlockDir = Vector2.zero;
            BlockDir = grabPoint.curGrabBlock.DistSelect(Direction,transform.forward);
            grabPoint.curGrabBlock.SetcurDir(BlockDir, transform.forward);

            // 블록 위치 전송은 BlockObject.BlockMove에서 BlockMoveMessage로 한다 (BasicMove와 동일)
        }

        myAnim.SetFloat("MoveAxisX", Mathf.Clamp(AxisX * MotionSpeed, -1.0f, 1.0f));
        myAnim.SetFloat("MoveAxisY", Mathf.Clamp(AxisY * MotionSpeed, -1.0f, 1.0f));

        myAnim.SetBool("IsMoving", true);
        if(IsRunActive)
        {
            myAnim.SetBool("IsRunning", true);
        }
        else
        {
            myAnim.SetBool("IsRunning", false);
        }

    }

    public Vector3 MakeDir(float AxisX,float AxisY)
    {
        Vector3 dir = Vector3.Normalize(new Vector3(AxisX,0,AxisY));

        return transform.rotation * dir;
    }

    public void CharacterMove(bool denial , float AxisX = 0,float AxisY = 0)
    {
        if (!denial)
        {
            PlayersMove(AxisX, AxisY);
        }
        else
        {
            myAnim.SetBool("IsMoving", false);
            myAnim.SetBool("IsRunning", false);
        }
    }

    /// <summary>
    /// 캐릭터를 특정 방향(dir)으로 일정 거리(dist)만큼 speed 만큼의 속도로 미끄러지게 하는 함수
    /// </summary>
    /// <param name="dir"></param>
    /// <param name="dist"></param>
    /// <param name="Speed"></param>
    /// <param name="e"></param>
    public void Slide(Vector3 dir, float dist, float Speed, UnityAction e = null)
    {
        // 밀려나는 중(폭탄)에는 미끄러지지 않는다. 밀려남이 미끄러짐보다 우선이다
        if (isPushing) return;
        // 미끄러지면 잡고 있던 블록을 놓는다
        if (isGrab || isGrabAligning) DeGrab();
        BreakCharacterGrab();

        if (!isSliding)
        {
            if (ForceMovement != null)
            {
                StopCoroutine(ForceMovement);
            }
            ForceMovement = CharacterSlide(dir, dist, Speed, () => { if (e != null)  e?.Invoke();  isForceMoving = false; });
            StartCoroutine(ForceMovement);
            isSliding = true;
        }
        else
        {
            StopCoroutine(ForceMovement);
            ForceMovement = CharacterSlide(dir, dist, Speed, () => { if (e != null)  e?.Invoke();  isForceMoving = false; });
            StartCoroutine(ForceMovement);
            isSliding = true;
        }
        //myAnim.SetBool("");
        //StartCoroutine(CharacterSlide(dir, dist, Speed, e));   
    }

    // 밟자마자 발이 앞으로 빠지도록 Slide 클립의 앞부분을 건너뛴다 (클립 길이 비율)
    const float slideStartTime = 0.08f;

    /// <summary>
    /// Slide 함수의 동적 연출을 담당하는 함수
    /// </summary>
    /// <param name="dir">밀려나는 방향</param>
    /// <param name="Dist">밀려나는 거리</param>
    /// <param name="Speed">평균 속도. 처음에는 두 배로 빠르게 미끄러지고 점점 느려져 멈춘다</param>
    /// <param name="e">행동종료후 동작</param>
    /// <returns></returns>
    public IEnumerator CharacterSlide(Vector3 dir, float Dist,float Speed, UnityAction e = null)
    {
        float duringTime = 0.0f;

        Vector3 newDir = new Vector3(dir.x, 0.0f, dir.z);
        newDir.Normalize();

        myAnim.SetBool("IsSlide", true);
        CrossFadeBaseState("Slide", slideStartTime);

        float slideTime = Dist / Speed;
        float moved = 0.0f;
        while (duringTime < slideTime)
        {
            duringTime += Time.deltaTime;
            //CharacterMove(false, dir.x, dir.z);
            float left = 1.0f - Mathf.Clamp01(duringTime / slideTime);
            float target = Dist * (1.0f - left * left);
            transform.position += newDir * LimitForcedMove(newDir, target - moved);
            moved = target;
            yield return null;
        }
        
        myAnim.SetBool("IsSlide", false);

        e?.Invoke();
        // 미끄러짐이 끝나면 해제한다 (PushOut의 isPushing과 같음)
        isSliding = false;
    }


    /// <summary>
    /// 밀려나거나 미끄러질 때 벽·블록·다른 캐릭터를 뚫지 않게 이번 프레임의 이동 거리를 줄인다
    /// </summary>
    float LimitForcedMove(Vector3 dir, float dist)
    {
        if (dir.sqrMagnitude < 0.01f) return 0.0f;
        if (!CastBody(dir, dist + pushSkin, out RaycastHit hit)) return dist;
        return Mathf.Clamp(hit.distance - pushSkin, 0.0f, dist);
    }

    /// <summary>
    /// 바라보는 반대쪽으로 dist만큼 물러난다 (휘핑기 반동). 벽·블록·다른 캐릭터 앞에서 멈추고, 조작과 상태는 그대로 둔다
    /// </summary>
    public void Recoil(float dist)
    {
        Vector3 back = -transform.forward;
        back.y = 0.0f;
        back.Normalize();
        transform.position += back * LimitForcedMove(back, dist);
    }

    /// <summary>
    /// Pos 기준으로 거리 Dist 만큼까지 밀려나는 함수
    /// Dist 와 Player의 위치의 연관없이 거리만큼만 밀려남 
    /// </summary>
    /// <param name="Pos"></param>
    /// <param name="Dist"></param>
    /// <param name="Speed"></param>
    /// <param name="e"></param>
    public void PushedOut(Vector3 Pos, float Dist, float Speed, UnityAction e = null)
    {
        // 밀려나면 잡고 있던 블록을 놓는다
        if (isGrab || isGrabAligning) DeGrab();
        BreakCharacterGrab();

        // 미끄러지는 중이면 미끄러짐을 끊고 밀려난다. 끊긴 미끄러짐 코루틴은 끝 처리를 못 하므로 여기서 해제한다
        if (isSliding)
        {
            isSliding = false;
            myAnim.SetBool("IsSlide", false);
        }

        if(!isPushing)
        {
            if(ForceMovement != null)
            {
                StopCoroutine(ForceMovement);
            }
            ForceMovement = PushOut(Pos, Dist, Speed, () => {
                if (e != null) e?.Invoke(); 
                isForceMoving = false;
                Debug.Log("PushEnd");
            });
            Debug.Log("PushStart");
            StartCoroutine(ForceMovement);
        }
        else
        {
            StopCoroutine(ForceMovement);
            ForceMovement = PushOut(Pos, Dist, Speed, () => {
                if (e != null) e?.Invoke();
                isForceMoving = false;
                Debug.Log("PushEnd");
            });
            Debug.Log("PushStart"); 
            StartCoroutine(ForceMovement);
        }
    }

    /// <summary>
    /// PushedOut 함수의 연속적 동작을 담당하는 함수
    /// </summary>
    /// <param name="Pos"></param>
    /// <param name="Dist"></param>
    /// <param name="Speed"></param>
    /// <param name="e"></param>
    /// <returns></returns>
    IEnumerator PushOut(Vector3 Pos, float Dist, float Speed, UnityAction e = null)
    {
        isPushing = true;
        isForceMoving = true;

        Vector3 NewPos = new Vector3(Pos.x, 0.0f, Pos.z);
        Vector3 NewTpos = new Vector3(transform.position.x, 0.0f, transform.position.z);
        // 지점부터 플레이어 방향으로의 벡터를 생성
        Vector3 Dir = NewTpos - NewPos;

        // 이동해야할 거리를 측정
        float newDist = Dist - Dir.magnitude;

        float duringTime = 0;
        // 벡터의 크기를 1로 고정
        Dir.Normalize();
        Debug.Log(Dir.magnitude);

        // 이동시간만큼 이동
        while (duringTime < newDist/Speed)
        {
            duringTime += Time.deltaTime;

            transform.position += Dir * LimitForcedMove(Dir, Speed * Time.deltaTime);
            //transform.Translate(Dir * Speed * duringTime.deltaTime);

            yield return null;
        }
        e?.Invoke();
        isPushing = false;  
    }



    //public void SetPosition(Vector3 pos)
    //{
    //    //transform.position = pos;
    //}
    public Vector3 GetPosition()
    {
        return transform.position;
    }
 

    #endregion

    #region 특수이동

    public void Jump()
    {
        // 기절/속박 중에는 점프하지 않는다
        if (IsMoveLocked) return;
        // 잡힌 동안에는 뛰는 대신 벗어나려고 버둥거리고, 잡고 있는 동안에는 뛰지 않는다
        if (IsHeldByCharacter)
        {
            StruggleFromGrab();
            return;
        }
        if (IsHoldingCharacter) return;
        // 아이템 사용 동작(던지기·내리찍기 등)이 끝날 때까지와 쓰러짐·일어남 중에는 점프하지 않는다
        if (PlayerSM.CurrentState == p_States[pState.ItemUse]
            || PlayerSM.CurrentState == p_States[pState.Down]
            || PlayerSM.CurrentState == p_States[pState.Recovery])
            return;
        // 아이템 준비 중에 뛰면 E로 해제할 때와 같이 준비를 풀고(다른 클라이언트에도 알림) 뛴다
        if (PlayerSM.CurrentState == p_States[pState.ItemReady])
            ItemReady();
        if(PlayerSM.CurrentState != p_States[pState.Jump])
            PlayerSM.ChangeState(p_States[pState.Jump]);
    }

    // Jump 클립(2.17초)에서 발이 땅을 떠나기 직전 지점(초). 앞쪽은 웅크리는 준비 동작이라 건너뛴다
    const float jumpAnimStartTime = 0.7f;
    const float jumpAnimFadeTime = 0.1f;
    const float landAnimFadeTime = 0.15f;

    public void CharacterJump()
    {
        if (!isJump)
        {
            Debug.Log("isJump");
            GetComponent<Rigidbody>().AddForce(Vector3.up*JumpHeight, ForceMode.Impulse);
            isJump = true;
            PlayJumpMotion();
        }
    }

    // 점프 모션: Movement Layer의 Jump 상태를 도약 지점부터 재생한다. IsJump가 켜져 있는 동안 Landing으로 넘어가지 않는다
    void PlayJumpMotion()
    {
        Animator anim = myAnim;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (isResultMotion) return;
        anim.SetBool("IsJump", true);
        AudioManager.Inst.PlayCharacterSound("CharacterJump", transform.position);
        if (anim.HasState(0, Animator.StringToHash("Jump")))
            anim.CrossFadeInFixedTime("Jump", jumpAnimFadeTime, 0, jumpAnimStartTime);
    }

    // 착지 모션: Jump 상태에서 지금 이동 입력에 맞는 상태(Idle/Walking/Running)로 바로 돌아간다
    // (Jump → Landing 전이는 클립 88% 지점까지 기다리고 Landing 상태에 모션이 없어 쓰지 않는다)
    void StopJumpMotion()
    {
        Animator anim = myAnim;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        anim.SetBool("IsJump", false);
        bool inJump = anim.GetCurrentAnimatorStateInfo(0).IsName("Jump")
            || (anim.IsInTransition(0) && anim.GetNextAnimatorStateInfo(0).IsName("Jump"));
        if (!inJump) return;
        string next = !anim.GetBool("IsMoving") ? "Idle" : (anim.GetBool("IsRunning") ? "Running" : "Walking");
        anim.CrossFadeInFixedTime(next, landAnimFadeTime, 0);
    }

    public void SetisJump(bool IsJump)
    {
        isJump = IsJump;
    }
    public bool GetisJump()
    {
        return isJump;
    }

    public void JumpEnd()
    {
        PlayerSM.ChangeState(p_States[pState.Idle]);
        if(PlayerSM.CurrentState == p_States[pState.Jump])
        {
            Debug.Log("JumpEnd");
        }
        isJump = false;
        StopJumpMotion();
    }

    // 입력받은 타겟을 대상으로 입력받은 거리만큼 밀려나기
    public void KnockBack(Transform target, float dist, float Speed, UnityAction e = null)
    {

        StartCoroutine(KnockBackStart(target, dist, Speed, e));
    }

    public IEnumerator KnockBackStart(Transform target, float dist, float Speed, UnityAction e = null)
    {

        isForceMoving = true;

        Vector3 dir = Vector3.Normalize(transform.position - target.position); 
        
        float duringDist = 0;

        while (duringDist < dist)
        {
            duringDist += Speed * Time.deltaTime;

            transform.position += dir * Speed * Time.deltaTime;


            // 물체 또는 벽에 충돌시 중단
            if (isCrashed) break;


            yield return null;
        }

        isForceMoving = false;   
    }

    #endregion

    #region 블럭잡기

    // 잡기 시작 판정: 캐릭터 정면과 블록 면을 마주보는 방향의 차이가 이 각도 이내여야 잡는다
    const float grabFacingAngle = 45.0f;
    // 옆에 있는 블록과 캐릭터는 정면에서 이 각도까지 잡는다. 정면에 잡을 것이 있으면 그쪽이 먼저다
    const float grabSideAngle = 135.0f;
    // 옆으로 잡을 때는 몸에서 이 거리(중심에서 블록 면까지) 이내여야 한다. 앞보다 짧게 두어 지나가다 옆 블록이 잡히지 않게 한다
    const float grabSideReach = 0.5f;
    // 잡기 시작 판정: 캐릭터 중심에서 블록 면까지 이 거리 이내여야 잡는다 (GrabPoint 감지 구의 앞쪽 끝)
    const float grabReach = 0.8f;
    // 잡은 뒤 블록 면과 캐릭터 콜라이더 사이에 두는 간격
    const float grabGap = 0.02f;
    // 잡은 뒤 블록 면 앞으로 위치를 맞추는 시간(초). 방향은 CharacterCamera가 같은 시간 안에 돌려 맞춘다
    const float grabAlignDuration = 0.1f;

    bool isGrabAligning = false;
    float grabAlignTimer = 0.0f;
    Vector3 grabAlignStart;
    Vector3 grabAlignTarget;
    Vector3 grabFaceNormal;     // 잡은 면의 바깥 방향
    bool hasGrabYaw = false;
    float grabYaw = 0.0f;

    /// <summary>
    /// 블록을 잡고 있어 몸 방향이 잡은 면에 고정되어 있는지. CharacterCamera가 마우스 좌우 회전 대신 GrabYaw로 돌린다
    /// </summary>
    public bool HasGrabYaw => isGrab && hasGrabYaw;
    public float GrabYaw => grabYaw;

    public void Grab()
    {
        if (isGrab) return;
        // 탈진한 동안에는 블록도 캐릭터도 잡지 못한다
        if (IsExhausted) return;
        // 쓰러졌거나 일어나는 중에는 잡지 않는다
        if (PlayerSM.CurrentState == p_States[pState.Down] || PlayerSM.CurrentState == p_States[pState.Recovery]) return;

        if (IsHoldingCharacter || IsHeldByCharacter) return;

        // 정면 블록, 정면 캐릭터, 옆 블록, 옆 캐릭터 순서로 잡는다
        if (!FindGrabTarget(false, out BlockObject block, out Vector3 faceNormal))
        {
            if (TryGrabCharacter(grabFacingAngle)) return;
            if (!FindGrabTarget(true, out block, out faceNormal))
            {
                TryGrabCharacter(characterGrabSideAngle);
                return;
            }
        }

        block.Grab(this, faceNormal);

        // 블럭교환 중이거나 거미줄로 고정된 블록이면 잡히지 않는다
        if (!isGrab || grabPoint.curGrabBlock != block) return;

        StartGrabAlign(block, faceNormal);
    }
    public void DeGrab()
    {
        isGrabAligning = false;
        ReleaseCharacter(this);
        if (grabPoint.curGrabBlock != null)
        {
            isGrab = false;
            grabPoint.curGrabBlock.DeGrab(this);
        }
    }

    #region 캐릭터 잡기

    // 블록 잡기와 같은 키로 앞에 있는 캐릭터(팀 구분 없음)를 잡아 끌어온다. 블록을 잡을 수 있으면 블록이 먼저다.
    // 잡힌 캐릭터가 끌려가는 움직임은 그 플레이어의 클라이언트가 계산한다(각자 자기 이동에 권한이 있다). 수치는 임시값
    [SerializeField] float characterGrabTime = 1.5f;            // 최대로 잡고 있는 시간
    [SerializeField] float characterGrabImmuneTime = 3.0f;      // 풀려난 뒤 다시 잡히지 않는 시간
    [SerializeField] int characterGrabEscapeCount = 5;          // 벗어나는 데 필요한 점프 키 횟수
    [SerializeField, Range(0.1f, 1.0f)] float grabberSpeedRate = 0.6f;
    [SerializeField, Range(0.1f, 1.0f)] float grabbedSpeedRate = 0.4f;
    const float characterGrabReach = 0.5f;                      // 두 캐릭터의 몸 사이가 이 거리 이내여야 잡는다
    const float characterGrabBreakReach = 1.0f;                 // 이보다 멀어지면 놓친다
    const float characterGrabGap = 0.03f;                       // 끌어와 붙였을 때 몸 사이의 간격
    const float characterGrabSideAngle = 110.0f;                // 옆에 있는 캐릭터는 정면에서 이 각도까지 잡는다
    const float characterGrabBreakAngle = 135.0f;               // 잡은 쪽이 이보다 많이 돌아서면 놓친다
    const float characterGrabMaxHeight = 0.5f;                  // 높이 차이가 이보다 크면 잡지 못한다
    const float characterGrabNetworkMargin = 0.5f;              // 놓기 메시지를 받지 못해도 이만큼 더 지나면 푼다

    PlayerController heldCharacter = null;      // 내가 잡고 있는 캐릭터
    PlayerController heldBy = null;             // 나를 잡고 있는 캐릭터
    float characterGrabEndTime = 0.0f;
    float characterGrabImmuneEndTime = 0.0f;
    int escapeCount = 0;

    public bool IsHoldingCharacter => heldCharacter != null;
    public bool IsHeldByCharacter => heldBy != null;

    bool IsDownOrRecovering => PlayerSM.CurrentState == p_States[pState.Down] || PlayerSM.CurrentState == p_States[pState.Recovery];

    // 몸과 몸 사이의 수평 거리와 이 캐릭터에서 other로 가는 수평 방향
    float GetBodyGap(PlayerController other, out Vector3 dir)
    {
        dir = Vector3.ProjectOnPlane(other.transform.position - transform.position, Vector3.up);
        float dist = dir.magnitude;
        dir = dist > 1e-4f ? dir / dist : transform.forward;
        return dist - GetBodyRadius() - other.GetBodyRadius();
    }

    bool CanBeHeldBy(PlayerController grabber)
    {
        return heldBy == null && heldCharacter != grabber && Time.time >= characterGrabImmuneEndTime
            && !IsDownOrRecovering && !Gamemanager.Inst.IsGameEnd;
    }

    /// <summary>
    /// 정면에서 maxAngle 안, 손이 닿는 거리에서 가장 가까운 캐릭터를 잡고 다른 클라이언트에 알린다. 잡았으면 true
    /// </summary>
    bool TryGrabCharacter(float maxAngle)
    {
        if (heldCharacter != null || heldBy != null) return false;
        // 기절·밀려남·아이템 사용 중에는 손을 쓸 수 없다
        if (IsMoveLocked || isForceMoving || PlayerSM.CurrentState == p_States[pState.ItemUse] || Gamemanager.Inst.IsGameEnd) return false;

        PlayerController target = null;
        float bestGap = characterGrabReach;
        foreach (Collider col in Physics.OverlapSphere(transform.position, characterGrabReach + 1.0f, ~0, QueryTriggerInteraction.Ignore))
        {
            PlayerController other = col.GetComponentInParent<PlayerController>();
            if (other == null || other == this || !other.CanBeHeldBy(this)) continue;
            if (Mathf.Abs(other.transform.position.y - transform.position.y) > characterGrabMaxHeight) continue;

            float gap = GetBodyGap(other, out Vector3 dir);
            if (gap > bestGap || Vector3.Angle(transform.forward, dir) > maxAngle) continue;
            // 사이에 벽이나 블록이 있으면 잡지 못한다
            if (CastBody(dir, Mathf.Max(gap, 0.01f), out RaycastHit hit, default, true) && hit.collider.GetComponentInParent<PlayerController>() == null) continue;

            bestGap = gap;
            target = other;
        }
        if (target == null) return false;

        StartCharacterHold(target);
        SendCharacterGrab(this, target, true);
        return true;
    }

    void StartCharacterHold(PlayerController target)
    {
        heldCharacter = target;
        characterGrabEndTime = Time.time + characterGrabTime;
        target.heldBy = this;
        target.escapeCount = 0;

        // 잡힌 캐릭터는 잡고 있던 블록과 캐릭터를 놓는다
        if (target.isOwner) target.DeGrab();
    }

    void EndCharacterHold()
    {
        PlayerController target = heldCharacter;
        heldCharacter = null;
        if (target == null || target.heldBy != this) return;

        target.heldBy = null;
        target.characterGrabImmuneEndTime = Time.time + characterGrabImmuneTime;
    }

    // 잡고 있는 캐릭터를 놓는다. sender는 놓게 만든 쪽(잡은 캐릭터나 잡힌 캐릭터)이고, 이 클라이언트가 조종할 때만 알린다
    void ReleaseCharacter(PlayerController sender)
    {
        if (heldCharacter == null) return;
        PlayerController target = heldCharacter;
        EndCharacterHold();
        if (sender.isOwner) sender.SendCharacterGrab(this, target, false);
    }

    // 잡고 있던 것과 잡혀 있던 것을 모두 푼다 (쓰러짐, 밀려남, 미끄러짐)
    void BreakCharacterGrab()
    {
        ReleaseCharacter(this);
        if (heldBy != null) heldBy.ReleaseCharacter(this);
    }

    void SendCharacterGrab(PlayerController grabber, PlayerController target, bool isGrabbing)
    {
        Player grabberInfo = grabber.GetComponent<Player>();
        Player targetInfo = target.GetComponent<Player>();
        if (grabberInfo == null || targetInfo == null) return;
        BackEndMatchManager.GetInstance().SendDataToInGame<PlayerGrabMessage>(
            new PlayerGrabMessage(MySession, grabberInfo.GetIndex(), targetInfo.GetIndex(), isGrabbing));
    }

    /// <summary>
    /// 다른 클라이언트가 알린 잡기. 잡힌 쪽이 내 캐릭터이고 잡힐 수 없는 상태면 놓으라고 답한다
    /// </summary>
    public void ReceiveCharacterGrab(PlayerController target)
    {
        if (target.heldBy == this) return;
        if (!target.CanBeHeldBy(this))
        {
            if (target.isOwner) target.SendCharacterGrab(this, target, false);
            return;
        }
        if (heldCharacter != null) EndCharacterHold();
        StartCharacterHold(target);
    }

    public void ReceiveCharacterRelease(PlayerController target)
    {
        if (heldCharacter == target) EndCharacterHold();
    }

    void UpdateCharacterGrab()
    {
        if (heldCharacter != null)
        {
            if (Gamemanager.Inst.IsGameEnd) EndCharacterHold();
            else if (isOwner)
            {
                float gap = GetBodyGap(heldCharacter, out Vector3 dir);
                if (Time.time >= characterGrabEndTime || gap > characterGrabBreakReach
                    || Vector3.Angle(transform.forward, dir) > characterGrabBreakAngle) ReleaseCharacter(this);
            }
            else if (Time.time >= characterGrabEndTime + characterGrabNetworkMargin) EndCharacterHold();
        }

        // 끌려가는 움직임은 잡힌 캐릭터를 조종하는 클라이언트에서만 계산한다
        if (heldBy != null && isOwner && !isForceMoving)
        {
            float gap = GetBodyGap(heldBy, out Vector3 dir) - characterGrabGap;
            if (gap > 0.0f) transform.position += dir * LimitForcedMove(dir, Mathf.Min(gap, MoveSpeed * Time.deltaTime));
        }
    }

    // 잡힌 동안 점프 키를 연타하면 벗어난다
    void StruggleFromGrab()
    {
        escapeCount++;
        if (escapeCount >= characterGrabEscapeCount) heldBy.ReleaseCharacter(this);
    }

    #endregion

    // 걸어서 밀기: 이동 방향이 블록 면을 미는 방향과 이 각도 이내일 때만 민다 (비스듬하면 밀지 않고 물리 충돌로 막힌다)
    const float pushAngle = 45.0f;
    // 걸어서 밀기: 미는 동안 블록 면과 캐릭터 몸 사이에 두는 간격 (닿아서 물리 겹침 해소로 튕기지 않게)
    const float pushSkin = 0.02f;

    /// <summary>
    /// 이동 방향(월드, 수평)이 캐릭터 정면 기준 뒤쪽 성분을 가지는지. 뒤로 걷거나 대각선 뒤로 걸을 때 true
    /// </summary>
    bool IsMovingBackward(Vector3 moveDir)
    {
        Vector3 forward = transform.forward;
        forward.y = 0.0f;
        return Vector3.Dot(moveDir, forward.normalized) < -0.01f;
    }

    /// <summary>
    /// 이번 이동(moveDelta) 경로에 블록이 있고 그 면을 정면으로 밀고 있으면, 블록을 밀고 moveDelta를 미는 축 방향으로 바꾸는 함수.
    /// 블록은 벽이나 다른 블록에 막히면 그 앞까지만 밀리고, 캐릭터도 같은 거리만큼만 움직인다. 밀지 않으면 false
    /// </summary>
    bool TryPushBlock(ref Vector3 moveDelta)
    {
        Vector3 flat = new Vector3(moveDelta.x, 0.0f, moveDelta.z);
        float len = flat.magnitude;
        if (len < 1e-6f) return false;
        Vector3 dir = flat / len;

        // 뒤로 걷는 중(이동 방향에 캐릭터 뒤쪽 성분이 있으면)에는 밀지 않고 물리 충돌로 막힌다
        if (IsMovingBackward(dir)) return false;

        if (!CastBody(dir, len + pushSkin, out RaycastHit nearest)) return false;

        // 가장 먼저 닿는 것이 블록이 아니면(벽 등) 기존처럼 물리 충돌에 맡긴다
        BlockObject block = nearest.collider.GetComponentInParent<BlockObject>();
        if (block == null || !block.CanBePushedBy(this)) return false;

        // 캐릭터가 블록의 어느 면 바깥에 있는지로 미는 축을 정한다. 블록은 0°/90°로만 배치되므로 면 방향이 월드 축이다
        Bounds b = block.GetGrabBounds();
        Vector3 rel = transform.position - b.center;
        Vector3 faceNormal = PushPose.GetFaceNormal(b, transform.position);
        Vector3 pushDir = -faceNormal;

        // 정면으로 밀 때만 민다. 비스듬한 입력이나 모서리(캐릭터 중심이 면 폭 밖)에서는 밀지 않는다
        if (Vector3.Dot(dir, pushDir) < Mathf.Cos(pushAngle * Mathf.Deg2Rad)) return false;
        Vector3 side = Vector3.Cross(Vector3.up, faceNormal);
        if (Mathf.Abs(Vector3.Dot(rel, side)) > Mathf.Abs(Vector3.Dot(b.extents, side))) return false;

        // 블록 면에 닿아 있으면 미는 애니메이션을 재생한다 (벽에 막혀 블록이 움직이지 않아도 미는 자세)
        if (nearest.distance <= pushSkin + pushContactTolerance)
        {
            lastPushContactTime = Time.time;
            pushedBlock = block;
        }

        // 미는 동안 캐릭터는 미는 축으로만 움직인다 (옆으로 미끄러지지 않게)
        float along = Vector3.Dot(flat, pushDir);
        float gap = Mathf.Max(0.0f, nearest.distance - pushSkin);
        float pushAmount = along - gap;
        float pushed = 0.0f;
        if (pushAmount > 0.0f)
        {
            pushAmount *= GetPushScale(block, pushDir);
            pushed = block.GetMovableDistance(pushDir, pushAmount, this);
            block.PushMove(pushDir * pushed);
        }

        moveDelta = pushDir * (Mathf.Min(along, gap) + pushed) + Vector3.up * moveDelta.y;
        return true;
    }

    /// <summary>
    /// 걸어서 이동할 거리를 벽과 블록 앞까지로 줄이고, 남은 이동은 면을 따라 미끄러지게 하는 함수.
    /// 막혔는데도 몸을 밀어 넣으면 블록 두 개의 이음새에 끼었을 때 물리 겹침 해소로 캐릭터가 위로 올라간다
    /// </summary>
    Vector3 LimitWalk(Vector3 moveDelta)
    {
        Vector3 remain = new Vector3(moveDelta.x, 0.0f, moveDelta.z);
        Vector3 moved = Vector3.zero;
        Vector3 firstNormal = Vector3.zero;

        for (int i = 0; i < 3; i++)
        {
            float len = remain.magnitude;
            if (len < 1e-5f) break;
            Vector3 dir = remain / len;
            if (!CastBody(dir, len + pushSkin, out RaycastHit hit, moved, true))
            {
                moved += remain;
                break;
            }

            float step = Mathf.Clamp(hit.distance - pushSkin, 0.0f, len);
            moved += dir * step;
            remain -= dir * step;

            Vector3 normal = new Vector3(hit.normal.x, 0.0f, hit.normal.z).normalized;
            remain -= normal * Mathf.Min(0.0f, Vector3.Dot(remain, normal));
            // 먼저 닿은 면 쪽으로 다시 파고들게 되면 두 면 사이에 낀 것이므로 멈춘다
            if (firstNormal != Vector3.zero && Vector3.Dot(remain, firstNormal) < 0.0f) break;
            firstNormal = normal;
        }
        return moved + Vector3.up * moveDelta.y;
    }

    // 걸을 때 막히는 물체(벽, 블록)인지. 다른 캐릭터와 떨어진 아이템은 기존처럼 물리 충돌에 맡긴다
    bool IsFixedObstacle(RaycastHit hit)
    {
        // 위를 향한 면(블록 윗면의 모서리 등)은 딛고 넘어간다
        if (hit.normal.y > 0.5f) return false;
        Rigidbody body = hit.rigidbody;
        return body == null || body.isKinematic || body.constraints == RigidbodyConstraints.FreezeAll
            || hit.collider.GetComponentInParent<BlockObject>() != null;
    }

    /// <summary>
    /// 캐릭터 몸(캡슐)을 dir 방향으로 dist만큼 쓸어 가장 먼저 닿는 물체를 찾는 함수. 바닥에 닿지 않게 반지름을 조금 줄이고,
    /// 자기 콜라이더와 시작부터 겹친 물체(거리 0), 트리거는 무시한다. offset만큼 옮긴 자리에서 쓸 수 있고, onlyFixed면 벽과 블록만 찾는다
    /// </summary>
    bool CastBody(Vector3 dir, float dist, out RaycastHit nearest, Vector3 offset = default, bool onlyFixed = false)
    {
        nearest = new RaycastHit();
        CapsuleCollider body = GetComponent<CapsuleCollider>();
        if (body == null) return false;

        float radius = GetBodyRadius();
        float castRadius = radius * 0.95f;
        Vector3 center = transform.TransformPoint(body.center) + offset;
        float halfLine = Mathf.Max(0.0f, body.height * 0.5f * Mathf.Abs(transform.lossyScale.y) - radius);
        Vector3 top = center + Vector3.up * halfLine;
        Vector3 bottom = center - Vector3.up * halfLine;

        bool found = false;
        foreach (RaycastHit hit in Physics.CapsuleCastAll(top, bottom, castRadius, dir, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.distance <= 0.0f) continue;
            if (onlyFixed && !IsFixedObstacle(hit)) continue;
            if (!found || hit.distance < nearest.distance)
            {
                nearest = hit;
                found = true;
            }
        }
        return found;
    }

    #region 상체 애니메이션 (UpperBody Layer)
    // BasicMoving.controller의 UpperBody Layer(상체 마스크, Override)를 걷기·달리기와 블록 밀기 때만 켠다.
    // 블록 면에 닿아 밀 때는 상체 Pushing, 그 외 걷기·달리기에는 상체 Idle(다리는 Movement Layer의 걷기)
    const string upperBodyLayerName = "UpperBody Layer";
    // 블록 면에 닿았다고 보는 거리 여유 (pushSkin 간격에 더한다)
    const float pushContactTolerance = 0.05f;
    // 원격 캐릭터가 블록을 당기는지 볼 때의 거리. 캐릭터와 블록이 따라오는 시차가 달라 여유를 둔다
    const float pullContactRange = 0.2f;
    // 마지막으로 블록 면에 닿은 뒤 이 시간 안이면 밀고 있는 것으로 본다
    const float pushAnimHoldTime = 0.1f;
    // 레이어 가중치가 0↔1로 바뀌는 시간(초)
    const float upperBodyBlendTime = 0.15f;
    const float upperBodyRaiseTime = 0.04f;

    float lastPushContactTime = -1.0f;
    BlockObject pushedBlock = null;     // 마지막으로 민 블록
    PushPose pushPose = null;
    int upperBodyLayer = -2;   // -2: 아직 찾지 않음, -1: 이 캐릭터의 Animator에 레이어가 없음

    // 아이템 사용 모션: 상체 레이어의 상태를 한 번 재생하고, 하체는 기본 레이어의 Idle/걷기를 따른다.
    // 비슷한 아이템끼리 같은 모션을 쓴다 (마시는 아이템: Drink, 던지는 아이템: Throw, 두루마리: Cast)
    const string upperDrinkState = "Drink";
    const string upperThrowState = "Throw";
    const string upperCastState = "Cast";
    const string upperSmashState = "Smash";
    const string upperShootState = "Shoot";
    // 피격: 약한 피격(먹물)은 Hit, 강한 피격(폭탄·뿅망치)은 HitHeavy, 기절해 있는 동안은 Dizzy
    const string upperHitState = "Hit";
    const string upperHitHeavyState = "HitHeavy";
    const string upperDizzyState = "Dizzy";
    const float upperActionFadeOutTime = 0.25f;
    // Throw(Goalie Throw)는 앞부분이 준비 자세라, 아이템이 손을 떠나는 순간에 맞춰 팔을 젖힌 지점부터 재생한다
    const float throwStartTime = 0.4f;
    // 던지기·주문은 동작이 끝나고 서 있는 뒷부분을 자른다
    const float throwEndTime = 0.8f;
    const float castEndTime = 0.8f;
    // Smash(Standing 2H Magic Area Attack 02, 3.27초, 상태 속도 2배)는 25% 지점(망치를 뒤로 드는 중)부터 재생하고,
    // 45% 지점에서 망치가 앞 바닥을 내리찍는다. 망치가 반납된 뒤 빈손으로 팔을 벌리는 마무리 동작은 보이지 않게
    // 내리찍은 직후인 50% 지점에서 끝내고 상체 Idle로 섞는다
    const float smashStartTime = 0.25f;
    const float smashEndTime = 0.5f;
    /// <summary>
    /// PlaySmash 후 망치가 바닥을 내리찍기까지의 시간(초): (0.45 - 0.25) × 3.27초 ÷ 2배속
    /// </summary>
    public const float SmashImpactDelay = 0.33f;
    string upperAction = null;          // 재생 중인 상체 모션 상태 이름 (없으면 null)
    float upperActionEndTime = 1.0f;    // 이 normalizedTime에 이르면 끝낸다
    float upperActionStartTime = 0.0f;
    bool isDrinking => upperAction == upperDrinkState;
    public bool IsDrinking => isDrinking;

    /// <summary>
    /// 상체 모션을 재생한다. Animator의 상체 레이어에 그 상태가 없으면 false
    /// </summary>
    bool PlayUpperAction(string state, float startTime, float endTime)
    {
        Animator anim = myAnim;
        if (anim == null || anim.runtimeAnimatorController == null) return false;
        if (upperBodyLayer == -2) upperBodyLayer = anim.GetLayerIndex(upperBodyLayerName);

        int hash = Animator.StringToHash(state);
        if (upperBodyLayer < 0 || !anim.HasState(upperBodyLayer, hash)) return false;

        // 마시던 중 다른 모션으로 바뀌면 병을 제자리로 돌린다
        EndDrinkHold();
        anim.Play(hash, upperBodyLayer, startTime);
        anim.SetLayerWeight(upperBodyLayer, 1.0f);
        upperAction = state;
        upperActionEndTime = endTime;
        upperActionStartTime = Time.time;
        return true;
    }

    // 재생 중인 상체 모션을 멈춘다 (쓰러질 때)
    void StopUpperAction()
    {
        if (upperAction == null) return;
        upperAction = null;
        EndDrinkHold();
        if (myAnim != null && upperBodyLayer >= 0)
            myAnim.CrossFadeInFixedTime("Idle", upperActionFadeOutTime, upperBodyLayer);
    }

    /// <summary>
    /// 마시는 모션을 재생한다. 끝날 때까지 상체만 마시고, 이동은 걷기만 된다(달리기 키를 눌러도 걷는다)
    /// </summary>
    public void PlayDrink()
    {
        if (!PlayUpperAction(upperDrinkState, 0.0f, 1.0f))
        {
            // 상체 레이어에 Drink가 없는 Animator는 기존처럼 전신으로 마신다
            if (myAnim != null && myAnim.runtimeAnimatorController != null) myAnim.SetTrigger("Drinking");
            return;
        }

        BeginDrinkHold();
        AudioManager.Inst.PlayItemSound("Drink(1)", transform.position);
    }

    // 던지기, 주문, 마시기 같은 상체 모션을 재생하는 중인지
    public bool IsUpperMotionPlaying => upperAction != null;

    /// <summary>
    /// 던지는 모션을 재생한다 (Bomb, BananaTrap, SpiderBomb, InkBomb)
    /// </summary>
    public void PlayThrow()
    {
        PlayUpperAction(upperThrowState, throwStartTime, throwEndTime);
    }

    /// <summary>
    /// 주문 모션을 재생한다 (BlockChangeScroll, CurseScroll)
    /// </summary>
    public void PlayCast()
    {
        PlayUpperAction(upperCastState, 0.0f, castEndTime);
    }

    /// <summary>
    /// 앞을 겨누고 쏘는 모션을 재생한다 (WhippingMachine, MinimalRazer)
    /// </summary>
    public void PlayShoot()
    {
        PlayUpperAction(upperShootState, 0.0f, 1.0f);
    }

    /// <summary>
    /// 망치를 내리찍는 모션을 재생한다 (ToyHammer)
    /// </summary>
    public void PlaySmash()
    {
        PlayUpperAction(upperSmashState, smashStartTime, smashEndTime);
    }

    // Hit(Standing React Small From Right)은 몸이 되돌아온 뒤 서 있는 뒷부분을 자른다
    const float hitEndTime = 0.7f;
    // HitHeavy(Rifle Hit To Back)는 맞고 몸을 숙이는 앞부분만 쓴다. 뒷부분은 뒤로 넘어지는 동작이라 쓰러짐(Stun)에서 쓴다
    const float hitHeavyEndTime = 0.42f;
    // Dizzy(Running Tired, 반복)는 몸을 숙이고 비틀거리는 지점부터 재생하고, 기절이 끝날 때 멈춘다
    const float dizzyStartTime = 0.3f;

    // 승패 모션 중이거나 쓰러졌거나 일어나는 중에는 피격 모션을 재생하지 않는다
    bool IsHitMotionBlocked => isResultMotion
        || PlayerSM.CurrentState == p_States[pState.Down] || PlayerSM.CurrentState == p_States[pState.Recovery];

    /// <summary>
    /// 강한 피격 모션을 재생한다 (Bomb, ToyHammer). 재생 중에 다시 맞으면 처음부터 다시 재생한다
    /// </summary>
    public void PlayHit()
    {
        if (IsHitMotionBlocked) return;
        PlayUpperAction(upperHitHeavyState, 0.0f, hitHeavyEndTime);
    }

    /// <summary>
    /// 약한 피격 모션을 재생한다 (InkBomb). 아이템 사용이나 다른 피격 모션은 끊지 않는다
    /// </summary>
    public void PlayLightHit()
    {
        if (IsHitMotionBlocked) return;
        if (upperAction != null && upperAction != upperHitState) return;
        PlayUpperAction(upperHitState, 0.0f, hitEndTime);
    }

    // 기절해 있는 동안 피격 모션이 끝나면 비틀거린다
    void PlayDizzy()
    {
        if (upperAction != null || IsHitMotionBlocked) return;
        PlayUpperAction(upperDizzyState, dizzyStartTime, float.PositiveInfinity);
    }

    void StopDizzy()
    {
        if (upperAction == upperDizzyState) StopUpperAction();
    }

    /// <summary>
    /// 다른 플레이어가 미끄러져 넘어지는 모습만 보여 준다. 실제 이동은 그 플레이어의 위치 동기화를 따른다
    /// </summary>
    IEnumerator ShowRemoteSlip(float time)
    {
        myAnim.SetBool("IsSlide", true);
        CrossFadeBaseState("Slide", slideStartTime);
        yield return new WaitForSeconds(time);
        myAnim.SetBool("IsSlide", false);
    }

    // 쓰러짐·일어나기: 기본 레이어의 Stun(Rifle Hit To Back, 뒤로 넘어져 누움)과 WakeUp(Hit On Legs의 일어나는 구간)
    const float downMotionFadeTime = 0.1f;
    // Hit On Legs는 넘어졌다 일어나는 클립이라, 누운 자세가 끝나는 60% 지점부터 재생한다
    // (Slide→WakeUp 전이의 Offset 0.6과 같은 지점)
    const float wakeUpStartTime = 0.6f;

    /// <summary>
    /// 쓰러지는 모션을 재생한다 (Character_Down)
    /// </summary>
    public void PlayDownMotion()
    {
        StopUpperAction();
        CrossFadeBaseState("Stun", 0.0f);
    }

    /// <summary>
    /// 일어나는 모션을 재생한다 (Character_Recovery). 끝나면 Animator 전이로 Idle에 돌아간다
    /// </summary>
    public void PlayWakeUpMotion()
    {
        CrossFadeBaseState("WakeUp", wakeUpStartTime);
    }

    // startTime: 상태 클립의 어느 지점(0~1)부터 재생할지
    void CrossFadeBaseState(string state, float startTime)
    {
        Animator anim = myAnim;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (!anim.HasState(0, Animator.StringToHash(state))) return;
        // CrossFade의 전환 시간은 지금 상태 길이에 대한 비율이라 초를 비율로 바꾼다
        float curLength = anim.GetCurrentAnimatorStateInfo(0).length;
        float fade = curLength > 0.01f ? downMotionFadeTime / curLength : 0.0f;
        anim.CrossFade(state, fade, 0, startTime);
    }

    // 마시는 동안 병을 왼손 쪽(입 앞)으로 옮긴다. Drinking 클립은 왼손으로 마시는데 아이템은 오른손(ItemPoint)에 붙어 있기 때문이다.
    // 이 캐릭터는 머리가 커서 왼손이 입에 닿지 않고 턱 아래에 들어가므로, 손이 아니라 입에 병 입구를 맞춘다
    const string headBoneName = "mixamorig:Head";
    // 입 위치 (머리 뼈 회전 기준 오프셋, 미터)
    [SerializeField] Vector3 drinkMouthOffset = new Vector3(0.0f, 0.07f, 0.16f);
    // 병 몸통이 입에서 뻗는 방향 (머리 뼈 회전 기준). 기본은 얼굴 정면에서 조금 위
    [SerializeField] Vector3 drinkBottleDir = new Vector3(0.0f, 0.5f, 1.0f);
    // 병 몸통이 수평에서 최소 이만큼은 들려 있게 한다(도). 클립 중간에 고개를 숙여도 병 바닥이 땅을 향하지 않게
    [SerializeField, Range(-30.0f, 60.0f)] float drinkMinRaiseAngle = 30.0f;
    // Drink 클립의 처음·끝에서 손(ItemPoint) 자리와 입 앞 자리 사이를 옮겨 가는 구간 (클립 길이 비율)
    [SerializeField, Range(0.01f, 0.5f)] float drinkMoveRange = 0.1f;
    Transform headBone;
    bool drinkBonesSearched = false;
    Transform drinkItem;
    Transform drinkItemParent;
    Vector3 drinkItemLocalPos;
    Quaternion drinkItemLocalRot;
    Vector3 drinkItemCenter;    // 병 루트 기준 메시 중심
    float drinkItemHeight;      // 병 루트 기준 높이(+Y가 입구)

    void BeginDrinkHold()
    {
        EndDrinkHold();
        if (curItems == null) return;

        if (!drinkBonesSearched)
        {
            drinkBonesSearched = true;
            // 캐릭터 모델이 여러 개 들어 있을 수 있으므로, 지금 쓰는 Animator 아래에서 찾는다
            Transform root = myAnim != null ? myAnim.transform : transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == headBoneName) { headBone = t; break; }
            }
        }
        if (headBone == null) return;

        drinkItem = curItems.transform;
        drinkItemParent = drinkItem.parent;
        drinkItemLocalPos = drinkItem.localPosition;
        drinkItemLocalRot = drinkItem.localRotation;

        // 병 메시 범위(병 루트 기준)
        bool any = false;
        Vector3 min = Vector3.zero, max = Vector3.zero;
        foreach (MeshFilter mf in drinkItem.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = drinkItem.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { min = max = p; any = true; }
                else { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            }
        }
        drinkItemCenter = any ? (min + max) * 0.5f : Vector3.zero;
        drinkItemHeight = any ? max.y - min.y : 0.0f;
    }

    void HoldDrinkItem()
    {
        if (drinkItem == null) return;
        if (!isDrinking) { EndDrinkHold(); return; }
        // 마시는 중에 아이템이 반납되면(부모가 바뀜) 더 건드리지 않는다
        if (drinkItem.parent != drinkItemParent || !drinkItem.gameObject.activeInHierarchy) { drinkItem = null; return; }

        // 원래 자리(ItemPoint 기준)
        Vector3 basePos = drinkItemParent.TransformPoint(drinkItemLocalPos);
        Quaternion baseRot = drinkItemParent.rotation * drinkItemLocalRot;

        // 클립 처음과 끝에서는 원래 자리와 입 앞 사이를 옮겨 간다
        float weight = 1.0f;
        if (upperBodyLayer >= 0)
        {
            AnimatorStateInfo st = myAnim.GetCurrentAnimatorStateInfo(upperBodyLayer);
            if (st.IsName(upperDrinkState))
            {
                float nt = Mathf.Clamp01(st.normalizedTime);
                weight = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Min(nt, 1.0f - nt) / drinkMoveRange);
            }
        }

        Vector3 mouth = headBone.position + headBone.rotation * drinkMouthOffset;
        Vector3 outDir = headBone.rotation * drinkBottleDir;
        if (outDir.sqrMagnitude < 1e-6f) outDir = transform.forward;
        outDir.Normalize();
        float raise = 90.0f - Vector3.Angle(transform.up, outDir);
        if (raise < drinkMinRaiseAngle)
        {
            Vector3 axis = Vector3.Cross(outDir, transform.up);
            if (axis.sqrMagnitude > 1e-6f) outDir = Quaternion.AngleAxis(drinkMinRaiseAngle - raise, axis.normalized) * outDir;
        }
        // 병 +Y(입구)는 입 쪽, 몸통은 얼굴 앞쪽
        Vector3 aim = -outDir.normalized;

        Vector3 forward = Vector3.ProjectOnPlane(headBone.rotation * Vector3.up, aim);
        if (forward.sqrMagnitude < 1e-6f) forward = Vector3.ProjectOnPlane(transform.up, aim);
        drinkItem.rotation = Quaternion.LookRotation(forward.normalized, aim);

        // 병 입구 끝이 입에 오게 한다
        Vector3 tipLocal = drinkItemCenter + Vector3.up * drinkItemHeight * 0.5f;
        drinkItem.position += mouth - drinkItem.TransformPoint(tipLocal);

        if (weight < 1.0f)
        {
            drinkItem.SetPositionAndRotation(
                Vector3.Lerp(basePos, drinkItem.position, weight),
                Quaternion.Slerp(baseRot, drinkItem.rotation, weight));
        }
    }

    // 다 마신 병은 손에서 숨긴다. 효과가 끝날 때까지 아이템 칸은 그대로 차지한다
    void EndDrinkHold()
    {
        if (drinkItem != null && drinkItem.parent == drinkItemParent)
        {
            drinkItem.localPosition = drinkItemLocalPos;
            drinkItem.localRotation = drinkItemLocalRot;
            if (drinkItem.TryGetComponent(out Items drink)) drink.SetModelVisible(false);
        }
        drinkItem = null;
    }

    bool IsPushingBlock()
    {
        if (isOwner)
        {
            return Time.time - lastPushContactTime < pushAnimHoldTime;
        }

        // 원격 캐릭터는 밀기 여부를 받지 않으므로, 이동 중 이동 방향 바로 앞에 블록이 닿아 있는지로 판단한다
        if (curNetAxis == Vector2.zero) return false;
        Vector3 moveDir = transform.rotation * new Vector3(curNetAxis.x, 0.0f, curNetAxis.y);
        moveDir.y = 0.0f;
        if (moveDir.sqrMagnitude < 1e-6f) return false;
        // 이동 방향 반대쪽에 붙은 블록이 같이 움직이고 있으면 잡고 당기는 중이다
        if (CastBody(-moveDir.normalized, pullContactRange, out RaycastHit behind, default, true))
        {
            BlockObject pulled = behind.collider.GetComponentInParent<BlockObject>();
            if (pulled != null && pulled.IsNetMovingAlong(moveDir))
            {
                pushedBlock = pulled;
                return true;
            }
        }
        if (IsMovingBackward(moveDir.normalized)) return false;   // 뒤로 걸을 때는 밀지 않는다 (TryPushBlock과 같은 규칙)
        if (!CastBody(moveDir.normalized, pushSkin + pushContactTolerance, out RaycastHit hit)) return false;
        BlockObject block = hit.collider.GetComponentInParent<BlockObject>();
        if (block != null) pushedBlock = block;
        return block != null;
    }

    /// <summary>
    /// 미는 동안 상체를 블록 쪽으로 돌리고 손을 블록 면에 붙인다. 캐릭터를 잡고 있으면 그 캐릭터에게 손을 뻗는다. 상체 모션(마시기, 던지기, 피격 등) 중에는 그 모션을 따른다
    /// </summary>
    void UpdatePushPose()
    {
        if (myAnim == null) return;
        if (pushPose == null) pushPose = new PushPose(transform);

        bool isUpperAction = upperAction != null;
        bool isHoldingItem = curItems != null && curItems.gameObject.activeInHierarchy && !curItems.IsModelHidden && ItemPoint != null && curItems.transform.IsChildOf(ItemPoint);
        // 잡고 있는 동안에는 멈춰 있어도 손을 붙여 둔다. 잡은 직후 위치와 방향을 맞추는 동안은 뺀다
        BlockObject touchedBlock = isGrab && !isGrabAligning && grabPoint.curGrabBlock != null ? grabPoint.curGrabBlock
            : IsPushingBlock() ? pushedBlock : null;
        pushPose.Apply(isUpperAction ? null : touchedBlock, isUpperAction, !isHoldingItem,
            isUpperAction || heldCharacter == null ? null : heldCharacter.transform,
            heldCharacter != null ? heldCharacter.GetBodyRadius() : 0.0f);
    }

    // 아이템을 든 손의 자리 (캐릭터 기준, 크기 1). 흔드는 손을 그대로 따라가면 아이템이 몸을 뚫으므로 몸 옆에 고정한다
    static readonly Vector3 carryPoint = new Vector3(0.2f, 0.24f, 0.04f);
    const float carryBlendTime = 0.12f;
    float carryWeight = 0.0f;

    /// <summary>
    /// 손에 든 아이템을 몸 옆에 들게 한다. 던지기, 쏘기 같은 상체 모션과 쓰러짐, 승패 모션에서는 애니메이션의 손을 따라간다
    /// </summary>
    void UpdateItemCarry()
    {
        bool isHolding = curItems != null && curItems.gameObject.activeInHierarchy && !curItems.IsModelHidden && ItemPoint != null && curItems.transform.parent == ItemPoint;
        if (!isHolding || pushPose == null)
        {
            carryWeight = 0.0f;
            return;
        }
        bool isUpright = !IsDownOrRecovering && !isResultMotion;
        bool isCarrying = isUpright && upperAction == null;
        carryWeight = Mathf.MoveTowards(carryWeight, isCarrying ? 1.0f : 0.0f, Time.deltaTime / carryBlendTime);
        // 마시는 동안의 병 위치는 HoldDrinkItem이 정한다
        if (isDrinking) return;

        Quaternion bodyRotation = Quaternion.AngleAxis(pushPose.BodyAngle, Vector3.up) * transform.rotation;
        Vector3 point = transform.position + bodyRotation * (carryPoint * transform.lossyScale.y);
        pushPose.CarryRight(ItemPoint, point, carryWeight);
        curItems.UpdateHeldPose(point, bodyRotation, carryWeight, isUpright);

        // 큰 아이템은 겉면에 손을 얹는다. 아이템은 손의 자식이므로 손만 옮기고 제자리에 되돌린다
        if (!isUpright || carryWeight <= 0.0f || !curItems.TryGetGripPoint(bodyRotation, out Vector3 grip)) return;
        Transform item = curItems.transform;
        Vector3 itemPosition = item.position;
        Quaternion itemRotation = item.rotation;
        pushPose.CarryRight(ItemPoint, grip, carryWeight);
        item.SetPositionAndRotation(itemPosition, itemRotation);
    }

    ThrowPreview throwPreview;

    /// <summary>
    /// 던지는 아이템을 준비한 동안 날아갈 경로와 떨어질 자리를 내 화면에만 보여 준다. 쓸 수 없는 상태(기절, 탈진)에서는 숨긴다
    /// </summary>
    void UpdateThrowPreview()
    {
        bool canThrow = Gamemanager.Inst.currentPlayer == this && curItems != null && curItems.gameObject.activeInHierarchy
            && !isResultMotion && PlayerSM.CurrentState == p_States[pState.ItemReady] && !IsStunned && !IsItemBlockedByExhaustion;
        if (!canThrow)
        {
            if (throwPreview != null) throwPreview.Hide();
            return;
        }
        if (throwPreview == null) throwPreview = gameObject.AddComponent<ThrowPreview>();
        throwPreview.Show(curItems);
    }

    void UpdateUpperBodyLayer()
    {
        Animator anim = myAnim;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (upperBodyLayer == -2) upperBodyLayer = anim.GetLayerIndex(upperBodyLayerName);
        if (upperBodyLayer < 0) return;

        if (upperAction != null)
        {
            // 상체 모션이 끝나면 상체를 Idle로 되돌리고, 아래 일반 처리로 가중치를 푼다
            AnimatorStateInfo upperState = anim.GetCurrentAnimatorStateInfo(upperBodyLayer);
            bool started = Time.time - upperActionStartTime > 0.1f;
            if (started && (!upperState.IsName(upperAction) || upperState.normalizedTime >= upperActionEndTime))
            {
                upperAction = null;
                anim.CrossFadeInFixedTime("Idle", upperActionFadeOutTime, upperBodyLayer);
            }
            else
            {
                anim.SetLayerWeight(upperBodyLayer, 1.0f);
                return;
            }
        }

        bool pushing = IsPushingBlock();
        AnimatorStateInfo baseState = anim.GetCurrentAnimatorStateInfo(0);
        bool walking = baseState.IsName("Walking");
        bool running = baseState.IsName("Running");

        anim.SetBool("IsPushing", pushing);
        float target = 0.0f;
        if (pushing)
        {
            // 미는 동안은 원래 앞으로 걷기(Standing Walk Forward, 두 팔을 앞으로 뻗은 자세)를 전신에 그대로 쓴다
            target = 0.0f;
        }
        else
        {
            // 옆으로 가는 클립(Standing Walk Left, Right Mirror: 걷기는 그대로, 달리기는 빠르게 재생)은 팔을 든 자세라
            // 블록을 밀지 않는 동안 옆 성분이 있으면 걷기·달리기 모두 상체 Idle(팔 내린 자세)을 덮는다.
            // 앞·뒤 클립(Happy Walk, Fast Run, Walking Backwards)은 팔이 자연스러우므로 덮지 않는다.
            // 걷기/달리기 상태에서 멈춰 가운데(Standing Idle, 팔을 든 자세)만 재생될 때는 덮는다
            Vector2 axis = new Vector2(anim.GetFloat("MoveAxisX"), anim.GetFloat("MoveAxisY"));
            if (!walking && !running && !anim.GetBool("IsMoving"))
                target = 0.0f; // Idle 상태 (멈춘 뒤 MoveAxis가 마지막 방향으로 남아 있어도 덮지 않는다)
            else if (Mathf.Abs(axis.x) > 0.05f) // 방향을 바꿀 때 MoveAxis가 Damp로 천천히 줄어드므로, 옆 클립 비중이 눈에 띄는 동안만 덮는다
                target = 1.0f;
            else if (axis.sqrMagnitude > 1e-4f)
                target = 0.0f;
            else
                target = (walking || running) ? 1.0f : 0.0f;
        }
        // 덮기 시작은 빠르게(옆 클립의 든 팔이 보이기 전에), 풀기는 upperBodyBlendTime에 걸쳐 한다
        float current = anim.GetLayerWeight(upperBodyLayer);
        float blendTime = target > current ? upperBodyRaiseTime : upperBodyBlendTime;
        float weight = Mathf.MoveTowards(current, target, Time.deltaTime / blendTime);
        anim.SetLayerWeight(upperBodyLayer, weight);

        // 미는 동안 다리는 원래 걷기(Standing Walk Forward)를 쓴다 (Walking 블렌드 트리의 앞으로 걷기 자리)
        float pushBlend = Mathf.MoveTowards(anim.GetFloat("PushBlend"), pushing ? 1.0f : 0.0f, Time.deltaTime / upperBodyBlendTime);
        anim.SetFloat("PushBlend", pushBlend);
    }
    #endregion

    float GetBodyRadius()
    {
        CapsuleCollider body = GetComponent<CapsuleCollider>();
        if (body == null) return 0.2f;
        Vector3 scale = transform.lossyScale;
        return body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
    }

    /// <summary>
    /// GrabPoint 감지 구 안의 블록 중, 캐릭터가 정면으로 마주보고 면 폭 안에 서 있는 면을 고르는 함수. isSide면 몸 바로 옆에 있는 면을 고른다.
    /// 블록은 0°/90°로만 배치되므로 면 방향은 월드 ±x, ±z 중 하나다
    /// </summary>
    bool FindGrabTarget(bool isSide, out BlockObject target, out Vector3 faceNormal)
    {
        target = null;
        faceNormal = Vector3.zero;

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-6f) return false;
        forward.Normalize();

        // 후보: 감지 구와 겹친 블록 + GrabPoint가 마지막으로 감지한 블록
        List<BlockObject> candidates = new List<BlockObject>();
        SphereCollider sensor = grabPoint.GetComponent<SphereCollider>();
        Vector3 sensorCenter = sensor != null ? sensor.transform.TransformPoint(sensor.center) : grabPoint.transform.position;
        float sensorRadius = 0.3f;
        if (sensor != null)
        {
            Vector3 s = sensor.transform.lossyScale;
            sensorRadius = sensor.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }
        if (isSide)
        {
            // 감지 구는 앞에 있으므로 옆은 몸 가운데를 중심으로 찾는다. 높이는 감지 구와 같게 둔다
            sensorCenter = new Vector3(transform.position.x, sensorCenter.y, transform.position.z);
            sensorRadius = grabSideReach;
        }
        foreach (Collider col in Physics.OverlapSphere(sensorCenter, sensorRadius, ~0, QueryTriggerInteraction.Collide))
        {
            BlockObject block = col.GetComponentInParent<BlockObject>();
            if (block != null && !candidates.Contains(block)) candidates.Add(block);
        }
        if (grabPoint.GrabableBlock != null && !candidates.Contains(grabPoint.GrabableBlock))
        {
            candidates.Add(grabPoint.GrabableBlock);
        }

        float minFacing = Mathf.Cos((isSide ? grabSideAngle : grabFacingAngle) * Mathf.Deg2Rad);
        float reach = isSide ? grabSideReach : grabReach;
        float bodyRadius = GetBodyRadius();
        Vector3 pos = transform.position;
        float bestDist = float.MaxValue;
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

        foreach (BlockObject block in candidates)
        {
            Bounds b = block.GetGrabBounds();
            foreach (Vector3 n in normals)
            {
                // 캐릭터가 이 면을 마주보는지 (정면이 면 안쪽 방향 -n과 45° 이내, 옆으로 잡을 때는 135° 이내)
                if (Vector3.Dot(forward, -n) < minFacing) continue;

                // 면에서 캐릭터 중심까지 거리. 블록 안쪽으로 몸 반지름 이상 들어가 있거나 손이 닿지 않으면 제외
                float halfDepth = Mathf.Abs(Vector3.Dot(b.extents, n));
                float dist = Vector3.Dot(pos - b.center, n) - halfDepth;
                if (dist < -bodyRadius || dist > reach) continue;

                // 캐릭터 중심이 면 폭 안에 있어야 한다 (모서리, 옆면 끝에서는 잡지 않는다)
                Vector3 side = Vector3.Cross(Vector3.up, n);
                float halfWidth = Mathf.Abs(Vector3.Dot(b.extents, side));
                if (Mathf.Abs(Vector3.Dot(pos - b.center, side)) > halfWidth) continue;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    target = block;
                    faceNormal = n;
                }
            }
        }

        return target != null;
    }

    /// <summary>
    /// 잡은 면 앞(면 + 몸 반지름 + 간격)으로 위치를, 면을 마주보는 방향(옆으로 잡았으면 면과 나란한 방향)으로 몸을 맞추기 시작한다. 좌우 위치와 높이는 그대로 둔다
    /// </summary>
    void StartGrabAlign(BlockObject block, Vector3 faceNormal)
    {
        Bounds b = block.GetGrabBounds();
        float halfDepth = Mathf.Abs(Vector3.Dot(b.extents, faceNormal));
        float targetDist = halfDepth + GetBodyRadius() + grabGap;
        float curDist = Vector3.Dot(transform.position - b.center, faceNormal);

        grabAlignStart = transform.position;
        grabAlignTarget = transform.position + faceNormal * (targetDist - curDist);
        grabAlignTimer = 0.0f;
        isGrabAligning = true;

        // 옆으로 잡았으면 블록이 있던 쪽 옆구리가 면을 향하게 한다. 상체는 PushPose가 면 쪽으로 돌린다
        grabFaceNormal = faceNormal;
        float sideAngle = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), -faceNormal, Vector3.up);
        grabYaw = Quaternion.LookRotation(-faceNormal, Vector3.up).eulerAngles.y
            - (Mathf.Abs(sideAngle) > grabFacingAngle ? 90.0f * Mathf.Sign(sideAngle) : 0.0f);
        hasGrabYaw = true;
    }

    /// <summary>
    /// 잡기 정렬 위치 이동. Update에서 실행되므로 같은 프레임의 BlockMove 코루틴보다 먼저 반영되고,
    /// 입력 이동이 아니므로(ConsumeInputMove false) 블록은 따라 움직이지 않는다
    /// </summary>
    void UpdateGrabAlign()
    {
        if (!isGrabAligning) return;
        if (!isGrab)
        {
            isGrabAligning = false;
            return;
        }

        grabAlignTimer += Time.deltaTime;
        float t = Mathf.Clamp01(grabAlignTimer / grabAlignDuration);
        Vector3 next = Vector3.Lerp(grabAlignStart, grabAlignTarget, t);
        // 높이는 중력과 바닥 충돌에 맡긴다
        next.y = transform.position.y;
        transform.position = next;

        if (t >= 1.0f) isGrabAligning = false;
    }

    public void BlockGrab(Transform targat)
    {
        targat.GetComponent<BlockObject>().Grab(this);
    }

    public void BlockFree(Transform targat)
    {
        targat.GetComponent<BlockObject>().DeGrab(this);
    }

    #endregion

    #endregion

    #region 아이템

    // 아이템 꺼내기 or 집어넣기
    public void ItemRelease()
    {

        if(PlayerSM.CurrentState == p_States[pState.ItemUse])
        {
            PlayerSM.ChangeState(p_States[pState.Idle]);
            MoveStateCheck();
        }
        else if (PlayerSM.CurrentState == p_States[pState.ItemReady])
        {
            MoveStateCheck();

            // 넉백·점프 중에는 MoveStateCheck가 상태를 바꾸지 않는다.
            // 준비 상태가 그대로면 아이템도 그대로 둔다 (숨기면 사용 대기 코루틴이 멈춰 F 사용이 끝나지 않는다)
            if (PlayerSM.CurrentState != p_States[pState.ItemReady])
            {
                HideReadyItem();
            }
        }

    }

    /// <summary>
    /// 준비만 하고 쓰지 않은 아이템을 손에서 숨기는 함수 (OnDisable에서 사용 대기 코루틴도 멈춘다)
    /// 다시 준비하면 Characater_ItemReady.Enter가 Initate 후 SetActive(true)로 다시 켠다
    /// </summary>
    private void HideReadyItem()
    {
        if (curItems != null && !curItems.IsItemUsed)
        {
            curItems.gameObject.SetActive(false);
        }
    }

    // 동작 불가능상태 = 아이템 사용중 , 상태이상, 기상, 점프
    //public void ItemReady()
    //{
    //    if (curItems == null) return;
    //    if (PlayerSM.CurrentState == p_States[pState.ItemUse]) return;
    //    if (PlayerSM.CurrentState == p_States[pState.Down]) return;
    //    if (PlayerSM.CurrentState == p_States[pState.Recovery]) return;
    //    if (PlayerSM.CurrentState == p_States[pState.Jump]) return;

    //    if (PlayerSM.CurrentState == p_States[pState.ItemReady])
    //    {
    //        ItemRelease();
    //    }
    //    else
    //    {
    //        PlayerSM.ChangeState(p_States[pState.ItemReady]);
    //    }
    //}
    public void ItemReady()
    {
        if (curItems == null) return;
        // 이미 사용한 아이템(지속 효과 중)은 다시 준비하지 않는다
        if (curItems.IsItemUsed) return;
        if (PlayerSM.CurrentState == p_States[pState.ItemUse]) return;
        if (PlayerSM.CurrentState == p_States[pState.Down]) return;
        if (PlayerSM.CurrentState == p_States[pState.Recovery]) return;
        if (PlayerSM.CurrentState == p_States[pState.Jump]) return;

        bool ready;

        if (PlayerSM.CurrentState == p_States[pState.ItemReady])
        {
            ready = false;
            ItemRelease();
        }
        else
        {
            // 기절 중에는 아이템을 준비할 수 없다 (준비 해제는 허용)
            if (IsStunned) return;
            if (IsItemBlockedByExhaustion) return;

            ready = true;
            PlayerSM.ChangeState(p_States[pState.ItemReady]);
        }

        ItemReady msg = new ItemReady(
            BackEndMatchManager.GetInstance().GetMySessionId(),
            ready
        );

        BackEndMatchManager.GetInstance()
            .SendDataToInGame<ItemReady>(msg);
    }

    public void ExecuteItemReady(bool ready)
    {
        if (curItems == null) return;
        if (curItems.IsItemUsed) return;

        if (ready)
        {
            if (PlayerSM.CurrentState == p_States[pState.ItemUse])
                return;

            PlayerSM.ChangeState(p_States[pState.ItemReady]);
        }
        else
        {
            if (PlayerSM.CurrentState == p_States[pState.ItemReady])
            {
                ItemRelease();
            }
        }
    }


    /// <summary>
    /// 아이템 사용동작의 시작을 알리는 함수
    /// </summary>
    //public void ItemUse()
    //{
    //    if(curItems != null)
    //    {
    //        if(PlayerSM.CurrentState == p_States[pState.ItemReady])
    //        {
    //            PlayerSM.ChangeState(p_States[pState.ItemUse]);

    //            curItems.ItemUse();
    //        }
    //    }
    //}
    public void ItemUse()
    {
        if (curItems == null) return;

        if (PlayerSM.CurrentState != p_States[pState.ItemReady])
            return;

        // 준비한 뒤 기절한 경우에도 사용할 수 없다
        if (IsStunned) return;
        if (IsItemBlockedByExhaustion) return;

        // 아이템을 쓰면 잡고 있던 캐릭터를 놓는다
        ReleaseCharacter(this);
        PlayerSM.ChangeState(p_States[pState.ItemUse]);
        curItems.ItemUse();

        ImmediateUseItem msg =
            new ImmediateUseItem(BackEndMatchManager.GetInstance().GetMySessionId());

        BackEndMatchManager.GetInstance()
            .SendDataToInGame<ImmediateUseItem>(msg);
    }


    public void ExecuteItemUse()
    {
        if (curItems == null) return;

        if (PlayerSM.CurrentState != p_States[pState.ItemReady])
            return;

        PlayerSM.ChangeState(p_States[pState.ItemUse]);

        curItems.ItemUse();
    }


    /// <summary>
    /// 아이템 사용동작이 끝남을 알리는 함수
    /// </summary>
    public void ItemUseEnd()
    {
        if(PlayerSM.CurrentState == p_States[pState.ItemUse])
        {
            PlayerSM.ChangeState(p_States[pState.Idle]);
            MoveStateCheck();
            Debug.Log(GetState()+"Test");
        }
    }

    /// <summary>
    /// 아이템을 지급받는 함수
    /// </summary>
    //public void GetItem()
    //{

    //    Items items = ItemSystem.Inst.GiveItem(this, ItemSystem.Inst.RandomItemSelect());
    //    if( items == null) return;  
    //    if(curItems == null)
    //    {
    //        curItems = items;
    //    }
    //    else
    //    {
    //        items.ReturnItem();
    //    }
    //}
    public void GetItem()
    {
        Items items = ItemSystem.Inst.GiveItem(
            this,
            ItemSystem.Inst.RandomItemSelect()
        );

        if (items == null)
            return;

        if (curItems == null)
        {
            curItems = items;

            GetItem msg = new GetItem(
                BackEndMatchManager.GetInstance().GetMySessionId(),
                items.myCode
            );

            BackEndMatchManager.GetInstance()
                .SendDataToInGame<GetItem>(msg);
        }
        else
        {
            items.ReturnItem();
        }
    }

    // 다른 플레이어 아이템 생성
    public void GetItem(ItemCode itemCode)
    {
        Logger.Log($"Item Test : ItemCode-{itemCode}");
        Items originItem = ItemSystem.Inst.GetItemByCode(itemCode);

        if (originItem == null)
            return;

        // 그 플레이어가 새 아이템을 받았다면 이전 아이템은 이미 끝난 것이다. 내 화면에만 남아 있으면
        // (예: 아직 날아가는 중인 폭탄) 새 아이템을 주지 못해 이후의 준비·사용이 모두 무시되므로, 남은 것을 먼저 반납한다
        if (curItems != null)
        {
            Items oldItem = curItems;
            bool wasItemReady = PlayerSM.CurrentState == p_States[pState.ItemReady];
            oldItem.ReturnItem();
            curItems = null;
            if (wasItemReady) MoveStateCheck();
        }

        Items items = ItemSystem.Inst.GiveItem(this, originItem);

        if (items == null)
            return;

        if (curItems == null)
        {
            curItems = items;
        }
        else
        {
            items.ReturnItem();
        }
    }

    /// <summary>
    /// 가지고 있는 아이템을 버리는 함수. 버린 아이템은 바로 사라지고, 다른 클라이언트에도 알린다
    /// </summary>
    public void DiscardItem()
    {
        if (curItems == null) return;
        // 이미 사용한 아이템(사용 동작 중, 지속 효과 중)은 버릴 수 없다
        if (curItems.IsItemUsed) return;
        if (PlayerSM.CurrentState == p_States[pState.ItemUse]) return;
        if (PlayerSM.CurrentState == p_States[pState.Down]) return;
        if (PlayerSM.CurrentState == p_States[pState.Recovery]) return;
        if (IsStunned) return;

        ExecuteDiscardItem();

        ItemDrop msg = new ItemDrop(BackEndMatchManager.GetInstance().GetMySessionId(), transform.position);
        BackEndMatchManager.GetInstance().SendDataToInGame<ItemDrop>(msg);
    }

    /// <summary>
    /// 쓰지 않은 아이템을 풀로 돌려보내고 칸을 비운다. 다른 클라이언트의 버리기 알림(WorldManager)에서는 이것만 실행한다
    /// </summary>
    public void ExecuteDiscardItem()
    {
        if (curItems == null) return;
        if (curItems.IsItemUsed) return;

        bool wasItemReady = PlayerSM.CurrentState == p_States[pState.ItemReady];
        Items oldItem = curItems;
        oldItem.ReturnItem();
        curItems = null;

        if (wasItemReady)
        {
            // 밀려나는 중에는 MoveStateCheck가 상태를 바꾸지 않으므로, 아이템 없이 준비 상태로 남지 않게 먼저 Idle로 바꾼다
            PlayerSM.ChangeState(p_States[pState.Idle]);
            MoveStateCheck();
        }
    }

    // 아이템이 없을 때 자동 지급까지 걸리는 시간(초)
    [SerializeField] float itemGiveInterval = 10.0f;
    float itemGiveTimer = 0.0f;

    /// <summary>
    /// 다음 아이템이 지급될 때까지의 진행 (0~1). 아이템을 가지고 있거나 쓴 아이템의 효과가 남아 있으면 0
    /// </summary>
    public float ItemGiveRatio => itemGiveInterval > 0.0f ? Mathf.Clamp01(itemGiveTimer / itemGiveInterval) : 0.0f;

    /// <summary>
    /// 인게임 중 아이템이 없는 상태로 itemGiveInterval 초가 지나면 무작위 아이템을 지급하는 함수
    /// 사용자의 캐릭터에서만 호출한다 (지급 결과는 GetItem 메시지로 다른 클라이언트에 전달된다)
    /// </summary>
    void AutoGiveItem()
    {
        UpdateItemGiveTimer();
        if (itemGiveTimer < itemGiveInterval)
            return;

        itemGiveTimer = 0.0f;
        GetItem();
    }

    // 인게임 중 아이템이 없는 동안의 시간을 잰다
    void UpdateItemGiveTimer()
    {
        if (Gamemanager.Inst.GetGameState() != Gamemanager.GameState.InGame
            || curItems != null)
        {
            itemGiveTimer = 0.0f;
            return;
        }
        itemGiveTimer += Time.deltaTime;
    }


    #endregion

    #region 판정관련
    [SerializeField] float RecoveryTime = 2.0f;



    /// <summary>
    /// Damage 수치만큼 데미지를 받는 함수
    /// </summary>
    /// <param name="Damage"></param>
    public void GetDamaged(float Damage)
    {
        Debug.Log("Damaged");
        // 맞으면 잡고 있던 캐릭터를 놓친다
        ReleaseCharacter(this);
        if(isShield)
        {
            CurShield -= Damage;
            // 방어량이 0이 되면 방어막이 깨지고 쓰러진다 (남은 피해는 HP로 넘기지 않는다)
            if (CurShield <= 0.0f)
            {
                ShieldCrashed();
            }
        }
        else
        {
            CurHP -= Damage;
            if (CurHP <= 0.0f) KnockOut();
        }

    }

    // 다른 클라이언트에 마지막으로 알린 체력. 처음에는 모두 최대 체력으로 알고 있다
    float sentHp = -1.0f;
    float hpSendTimer = 0.0f;
    const float hpSendInterval = 0.1f;

    /// <summary>
    /// 체력이 바뀌었으면 다른 클라이언트에 알린다(PlayerHpMessage). 사용자의 캐릭터에서만 호출한다.
    /// 체력을 바꾸는 곳이 여러 곳이고 지속 피해는 매 프레임 바뀌므로, 값을 비교해 hpSendInterval마다 한 번까지만 보낸다
    /// </summary>
    void SendHpIfChanged()
    {
        if (sentHp < 0.0f) sentHp = MaxHP;
        hpSendTimer += Time.deltaTime;
        if (hpSendTimer < hpSendInterval || Mathf.Approximately(sentHp, CurHP)) return;

        hpSendTimer = 0.0f;
        sentHp = CurHP;
        BackEndMatchManager.GetInstance().SendDataToInGame<PlayerHpMessage>(
            new PlayerHpMessage(MySession, sentHp));
    }

    // 체력이 0이 되어 기절했는지. 일어날 때 체력을 채운다
    bool isKnockedOut = false;

    /// <summary>
    /// 체력이 0이 되면 쓰러진다(기획서: 체력 0이면 일정 시간 기절). 쓰러짐은 방어막이 깨질 때와 같고 다른 클라이언트에도 알린다
    /// </summary>
    void KnockOut()
    {
        if (isKnockedOut) return;
        isKnockedOut = true;
        // 이미 쓰러져 있으면 지금 쓰러짐이 끝날 때 함께 회복한다
        if (PlayerSM.CurrentState != p_States[pState.Down]) DownAction();
    }

    /// <summary>
    /// 체력이 0이 되어 쓰러졌다면 일어나면서 체력을 가득 채운다 (Character_Recovery)
    /// </summary>
    public void RecoverFromKnockOut()
    {
        if (!isKnockedOut) return;
        isKnockedOut = false;
        SetHp(MaxHP, true);
    }
    
    /// <summary>
    /// duringTime 동안 총합 Damage 수치만큼 데미지를 받는 함수
    /// </summary>
    /// <param name="Damage"></param>
    /// <param name="time"></param>
    public void GetDotDamaged(float Damage,float time)
    {
        StartCoroutine(DotDamaged(Damage,time));

    }

    /// <summary>
    /// Value 수치만큼 실드량을 회복하는 함수
    /// </summary>
    /// <param name="Value"></param>
    public void GetShield(float Value)
    {
        if (Value < 0) return;
        isShield = true;
        CurShield = Value > MaxShield ? MaxShield : Value;  
    }

    // 탈진: 달리다가 스태미나가 0이 되면 exhaustTime초 동안 달리기, 아이템 사용, 블록 잡기를 못 하고 느리게 걷는다
    // (기획서: 스태미나 0이면 일정 시간 탈진하고 행동을 취할 수 없다). 시간과 속도 비율은 임시값
    [SerializeField] float exhaustTime = 3.0f;
    [SerializeField, Range(0.1f, 1.0f)] float exhaustSpeedRate = 0.6f;
    float exhaustEndTime = 0.0f;
    bool isExhaustMotion = false;
    public bool IsExhausted => Time.time < exhaustEndTime;

    // 탈진 중에 쓸 수 있는 아이템은 스태미나 드링크뿐이다 (마시면 탈진이 바로 풀린다)
    bool IsItemBlockedByExhaustion => IsExhausted && curItems != null && curItems.myCode != ItemCode.StaminaDrink;

    // 스태미나가 줄어드는 달리기. 달리기 키만 누르고 서 있거나 밀려나는 동안에는 줄지 않는다
    bool IsSprinting => IsRunActive && isMoving && !IsMoveLocked && !isForceMoving;

    /// <summary>
    /// 스태미나를 달리면 줄이고 그 밖에는 채운다. 입력을 아는 사용자의 캐릭터에서만 계산한다
    /// </summary>
    public IEnumerator StaminaWork()
    {

        // 항상 동작하게 하기
        while(true)
        {
            if (isOwner)
            {
                // 캐릭터를 잡고 있는 동안에도 달릴 때처럼 줄어든다
                if (IsSprinting || IsHoldingCharacter)
                {
                    CurSP -= Time.deltaTime * SPConsumption;
                    if (CurSP <= 0.0f) StartExhaustion();
                }
                else
                {
                    CurSP += Time.deltaTime * SPRecovery;
                }

                if (IsExhausted)
                {
                    PlayDizzy();
                    isExhaustMotion = true;
                }
                else if (isExhaustMotion)
                {
                    isExhaustMotion = false;
                    if (!IsStunned) StopDizzy();
                }
            }
            yield return null;
        }
    }

    void StartExhaustion()
    {
        exhaustEndTime = Time.time + exhaustTime;
        if (isGrab || isGrabAligning) DeGrab();
        ReleaseCharacter(this);
        // 준비한 아이템은 내려놓는다 (다른 클라이언트에도 알림)
        if (PlayerSM.CurrentState == p_States[pState.ItemReady] && IsItemBlockedByExhaustion) ItemReady();
    }

    /// <summary>
    /// 탈진을 바로 끝낸다 (스태미나 드링크)
    /// </summary>
    public void EndExhaustion()
    {
        exhaustEndTime = 0.0f;
    }

    /// <summary>
    /// 상태이상을 받는 함수
    /// </summary>
    /// <param name="code">상태이상 종류</param>
    /// <param name="time">상태이상 지속시간</param>
    /// <param name="Power">상태이상 강도</param>
    public void GetCrowdControl(StatusCode code, float time, float Power=0)
    {

        switch (code)
        {
            case StatusCode.Normal:
                break;
            // 강도 = 느려지는 정도
            case StatusCode.Slow:
                GetSlow(time,Power);
                break;
            // 강도 = 가림 정도(0~1)
            case StatusCode.Blind:
                GetBlind(time, Power);
                break;
            case StatusCode.Bind:
                GetBind(time);
                break;
            case StatusCode.Stun:
                GetStun(time);
                break;
            case StatusCode.AirBone:
                break;
            case StatusCode.Reverse:
                KeyReverse(time);
                break;
            default:
                break;
        }
    }

    Coroutine blindRoutine = null;

    /// <summary>
    /// time초 동안 화면을 가리는 함수. 사용자 본인의 캐릭터에서만 화면을 가린다
    /// </summary>
    /// <param name="time">가림 지속시간</param>
    /// <param name="power">가림 정도(0~1). 0 이하이면 1로 처리한다</param>
    public void GetBlind(float time, float power = 1.0f)
    {
        if (Gamemanager.Inst.currentPlayer != this) return;

        // 이미 가려진 상태면 새 시간으로 다시 시작한다
        if (blindRoutine != null)
        {
            StopCoroutine(blindRoutine);
        }
        blindRoutine = StartCoroutine(Blind(time, power));
    }

    IEnumerator Blind(float time, float power)
    {
        BlindOverlayUI overlay = BlindOverlayUI.Inst;
        if (overlay == null)
        {
            Debug.LogWarning("BlindOverlayUI가 씬에 없어 시야 가림을 표시하지 못했습니다.");
            blindRoutine = null;
            yield break;
        }

        overlay.Show(power > 0.0f ? power : 1.0f);

        float duringTime = 0;
        while (duringTime < time)
        {
            duringTime += Time.deltaTime;
            yield return null;
        }

        overlay.Hide();
        blindRoutine = null;
    }

    public void GetStun(float time)
    {
        ReleaseCharacter(this);
        StartCoroutine(Stun(time));
    }

    IEnumerator Stun(float time)
    {
        float duringTime = 0.0f;
        isAbleMove = false;
        moveLockEndTime = Mathf.Max(moveLockEndTime, Time.time + time);
        float myEndTime = Time.time + time;
        stunEndTime = Mathf.Max(stunEndTime, myEndTime);

        AudioManager.Inst.PlayCharacterSound("CharacterStunned", transform.position);

        // 별 이펙트: 프리팹 안 EF_Stun을 기절이 끝날 때까지 재생한다 (한 번 재생이 끝나면 다시 튼다)
        PlayStunEffect();
        while (duringTime < time)
        {
            duringTime += Time.deltaTime;
            PlayStunEffect();
            PlayDizzy();
            yield return null;
        }
        // 기절이 겹쳐 더 늦게 끝나는 기절이 남아 있으면 그쪽이 끝낼 때까지 둔다
        if (stunEndTime <= myEndTime)
        {
            StopStunEffect();
            StopDizzy();
        }
        isAbleMove = true;
    }

    // 다른 플레이어가 기절한 모습(별, 소리)만 보여 준다. 이동 잠금은 그 플레이어의 클라이언트가 한다
    float remoteStunEndTime = 0.0f;
    IEnumerator ShowRemoteStun(float time)
    {
        float myEndTime = Time.time + time;
        remoteStunEndTime = Mathf.Max(remoteStunEndTime, myEndTime);
        AudioManager.Inst.PlayCharacterSound("CharacterStunned", transform.position);
        while (Time.time < myEndTime)
        {
            PlayStunEffect();
            PlayDizzy();
            yield return null;
        }
        if (remoteStunEndTime <= myEndTime)
        {
            StopStunEffect();
            StopDizzy();
        }
    }

    void PlayStunEffect()
    {
        foreach (ParticleSystem particle in stunParticles)
        {
            if (particle != null && !particle.isPlaying)
            {
                particle.Play(false);
            }
        }
    }

    void StopStunEffect()
    {
        foreach (ParticleSystem particle in stunParticles)
        {
            if (particle != null)
            {
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    float keyReverseEndTime = 0.0f;
    Coroutine keyReverseRoutine = null;

    public void KeyReverse(float time)
    {
        // 반전 중에 다시 걸리면 더 늦게 끝나는 쪽까지 이어진다
        keyReverseEndTime = Mathf.Max(keyReverseEndTime, Time.time + time);
        if (keyReverseRoutine == null) keyReverseRoutine = StartCoroutine(GetKeyReverse());
        PlayCurseEffect(time);
    }
    
    IEnumerator GetKeyReverse()
    {
        isKeyReverse = true;

        while (Time.time < keyReverseEndTime)
        {
            yield return null;
        }

        isKeyReverse = false;
        keyReverseRoutine = null;
    }

    float curseEffectEndTime = 0.0f;
    Coroutine curseEffectRoutine = null;
    const float curseTintFadeTime = 0.3f;
    static readonly Color curseTintMultiply = new Color(0.42f, 0.31f, 0.63f);
    static readonly Color curseTintAdd = new Color(0.05f, 0.025f, 0.12f);
    // 깜빡일 때 오가는 연한 보라색과 한 번 깜빡이는 시간
    static readonly Color curseTintLightMultiply = new Color(0.59f, 0.49f, 0.81f);
    static readonly Color curseTintLightAdd = new Color(0.15f, 0.10f, 0.29f);
    const float curseTintBlinkTime = 0.8f;

    /// <summary>
    /// time초 동안 저주에 걸린 이펙트를 보인다. 키 반전과 달리 다른 플레이어의 캐릭터에서도 재생한다
    /// </summary>
    public void PlayCurseEffect(float time)
    {
        curseEffectEndTime = Mathf.Max(curseEffectEndTime, Time.time + time);
        if (curseEffectRoutine == null) curseEffectRoutine = StartCoroutine(CurseEffect());
    }

    IEnumerator CurseEffect()
    {
        // 이펙트가 풀에 등록되지 않았으면 이펙트 없이 진행한다
        GameObject ReverseEffectObj = EffectManager.Inst.effectPool != null
            ? EffectManager.Inst.effectPool.GetEffectObject(EffectCode.E_CurseScroll, transform, false)
            : null;
        if (ReverseEffectObj != null)
        {
            ReverseEffectObj.transform.localPosition = Vector3.zero;
            ReverseEffectObj.SetActive(true);
        }

        // 저주에 걸린 동안 캐릭터를 보라색으로 물들인다
        CharacterTint tint = new CharacterTint(gameObject);
        float tintRate = 0.0f;
        float blinkTime = 0.0f;
        // 경기가 끝나면 결과 연출에 남지 않게 바로 푼다
        while (Time.time < curseEffectEndTime
            && Gamemanager.Inst.GetGameState() != Gamemanager.GameState.Over
            && Gamemanager.Inst.GetGameState() != Gamemanager.GameState.Result)
        {
            float target = Mathf.Clamp01((curseEffectEndTime - Time.time) / curseTintFadeTime);
            tintRate = Mathf.MoveTowards(tintRate, target, Time.deltaTime / curseTintFadeTime);
            blinkTime += Time.deltaTime;
            float light = 0.5f - 0.5f * Mathf.Cos(blinkTime / curseTintBlinkTime * 2.0f * Mathf.PI);
            tint.Apply(Color.Lerp(curseTintMultiply, curseTintLightMultiply, light), Color.Lerp(curseTintAdd, curseTintLightAdd, light), tintRate);
            yield return null;
        }
        tint.Clear();

        curseEffectRoutine = null;
        if (ReverseEffectObj != null)
        {
            EffectManager.Inst.effectPool.ReturnObject(ReverseEffectObj);
        }
    }

    // 미끄러질 때 넘어지는 모션을 느리게 재생한다 (배속)
    const float slideMotionSpeed = 0.55f;

    /// <summary>
    /// 미끄러지는 동안만 모션을 느리게 한다. 도중에 끊겨도(폭탄에 밀려남) 다음 프레임에 원래 속도로 돌아온다
    /// </summary>
    void UpdateSlideMotion()
    {
        if (myAnim == null || myAnim.runtimeAnimatorController == null) return;
        float speed = myAnim.GetBool("IsSlide") ? slideMotionSpeed : 1.0f;
        if (myAnim.speed != speed) myAnim.speed = speed;
    }

    GameObject runDust;
    ParticleSystem[] runDustParticles;

    /// <summary>
    /// 땅에서 달리거나 바나나에 미끄러지는 동안 발밑에 먼지를 낸다. 파티클이 이동 거리에 따라 나오므로 켜고 끄기만 한다.
    /// 달리며 블록을 밀 때는 모션이 걷기(Walking)이므로 IsRunning이 아니라 IsRunActive로 판단한다
    /// </summary>
    void UpdateRunDust()
    {
        if (myAnim == null || myAnim.runtimeAnimatorController == null) return;
        bool isEmitting = (myAnim.GetBool("IsMoving") && IsRunActive && !isJump) || myAnim.GetBool("IsSlide");

        if (runDust == null)
        {
            if (!isEmitting || EffectManager.Inst.effectPool == null) return;
            runDust = EffectManager.Inst.effectPool.GetEffectObject(EffectCode.E_CharacterRun, transform);
            if (runDust == null) return;
            runDust.transform.localPosition = Vector3.zero;
            runDustParticles = runDust.GetComponentsInChildren<ParticleSystem>(true);
        }

        foreach (ParticleSystem particle in runDustParticles)
        {
            ParticleSystem.EmissionModule emission = particle.emission;
            if (emission.enabled != isEmitting) emission.enabled = isEmitting;
        }
    }

    /// <summary>
    /// 쓰러진다. 쓰러짐은 맞은 플레이어 본인의 클라이언트에서만 생기므로(아이템 효과는 본인 클라이언트에서만 적용),
    /// 본인 캐릭터면 다른 클라이언트에 알려 그쪽 화면에서도 같이 쓰러지게 한다(PlayerDownedMessage)
    /// </summary>
    public void DownAction()
    {
        ExecuteDownAction();

        if (!isOwner) return;
        PlayerDownedMessage msg = new PlayerDownedMessage(
            MySession,
            transform.position.x, transform.position.y, transform.position.z);
        BackEndMatchManager.GetInstance().SendDataToInGame<PlayerDownedMessage>(msg);
    }

    /// <summary>
    /// 쓰러짐 상태로 바꾼다. 다른 클라이언트의 쓰러짐 알림(WorldManager)에서는 이것만 실행한다
    /// </summary>
    public void ExecuteDownAction()
    {
        // 아이템 준비 중에 쓰러지면 준비가 풀리므로 손에 든 아이템을 숨긴다
        bool wasItemReady = PlayerSM.CurrentState == p_States[pState.ItemReady];

        // 쓰러지면 잡고 있던 블록을 놓는다
        if (isGrab || isGrabAligning) DeGrab();
        BreakCharacterGrab();

        // 공중에서 쓰러지면 점프를 끝낸 것으로 친다. 남겨 두면 착지할 때 Jump 상태가 아니라 JumpEnd가 불리지 않고,
        // isJump 때문에 일어난 뒤 MoveStateCheck가 아무것도 하지 않아 Recovery 상태에 계속 머문다
        if (isJump)
        {
            isJump = false;
            if (myAnim != null && myAnim.runtimeAnimatorController != null) myAnim.SetBool("IsJump", false);
        }

        PlayerSM.ChangeState(p_States[pState.Down]);

        if (wasItemReady)
        {
            HideReadyItem();
        }
    }

    public void GetSlow(float time,float Power)
    {
        StartCoroutine(Slow(time,Power));
    }

    public IEnumerator Slow(float time, float Power)
    {
        float duringTime = 0;

        float tempRate = BaseSpeedRate;

        BaseSpeedRate = Power;
        while (duringTime < time)
        {
            duringTime += Time.deltaTime;
            yield return null;
        }

        BaseSpeedRate = tempRate;
    }

    public void GetBind(float time)
    {
        StartCoroutine(Bind(time));
    }

    IEnumerator Bind(float time)
    {

        float curTime = 0;
        // 지속시간 플레이어 컨트롤러 전역변수화
        if (isBind == true) yield break;
        isAbleMove = false;
        moveLockEndTime = Mathf.Max(moveLockEndTime, Time.time + time);
        while (curTime < time)
        {
            curTime+= Time.deltaTime;

            yield return null;
        }
        isAbleMove = true;
    }
   
    public void CharacterRecovery()
    {
        StartCoroutine(HpRecovery());
    }

    IEnumerator DotDamaged(float Damage,float time,UnityAction e = null)
    {
        float duringTime = 0;
        while (duringTime < time)
        {
            duringTime += Time.deltaTime;
            GetDamaged(Damage * Time.deltaTime / time);
            yield return null;
        }
        e?.Invoke();
    }

    IEnumerator HpRecovery()
    {
        float Times = 0.0f;
        myAnim.SetTrigger("Recovery");
        while (Times < RecoveryTime)
        {
            Times += Time.deltaTime;
            SetHp(MaxHP * Times / RecoveryTime, true);
            yield return null;
        }
        PlayerSM.ChangeState(p_States[pState.Idle]);
    }

    /// <summary>
    /// 플레이어의 공격 명령
    /// </summary>
    public void PlayerAttack()
    {
        HitScan.Inst.HitScans(AttackPoint.gameObject, 0.2f, ScanTarget.Player, ScanType.Cube);

    }

    /// <summary>
    /// 패킷에서 전달받은 공격명령
    /// </summary>
    /// <param name="Pos"></param>
    public void Attack(Vector3 Pos)
    {

    }


    // 플레이어의 크기를 입력받은 사이즈로 변경, 변경완료후 입력 받은 명령이 있다면 처리
    public void PlayerSizeChange(float ChangeRate, UnityAction e = null)
    {
        // 
        gameObject.transform.localScale = Vector3.one * ChangeRate * 0.8f;

        e?.Invoke();
    }


    // 소인화: 크기와 이동 속도가 shrinkRate배가 된다 (기획서: 크기/이속/힘/시야 x 0.5). 카메라도 캐릭터를 따라 작아진다
    const float shrinkRate = 0.5f;
    // 한 번에 확 줄지 않고 몇 번에 나눠, 단계마다 몸이 젤리처럼 울리며 작아진다
    const int shrinkSteps = 3;
    const float shrinkStepTime = 0.12f;     // 한 단계가 줄어드는 시간
    const float shrinkStepHold = 0.16f;     // 다음 단계 전까지 울리는 시간
    static readonly float[] shrinkWobbles = { 0.24f, 0.21f, 0.18f };    // 단계별 울림의 세기
    const float growWobble = -0.2f;         // 돌아올 때는 위로 먼저 늘어난다
    const float wobbleFrequency = 7.0f;     // 1초에 울리는 횟수
    const float wobbleDamping = 7.0f;       // 클수록 빨리 잦아든다
    const float wobbleSideRate = 0.65f;     // 세로로 눌릴 때 가로로 퍼지는 비율
    const float wobbleTime = 0.6f;          // 이만큼 지나면 거의 멈춰 있어 끝낸다
    const float growTime = 0.2f;            // 원래 크기로 돌아오는 시간
    const string shrinkHitPath = "EffectPrefabs/ShrinkHit";         // 줄어들 때마다 터지는 이펙트
    const string shrinkStatusPath = "EffectPrefabs/ShrinkStatus";   // 작아진 동안 발밑에 있는 이펙트
    float shrinkEndTime = 0.0f;
    Coroutine shrinkRoutine = null;
    Vector3 normalScale = Vector3.one;
    bool IsShrunk => Time.time < shrinkEndTime;

    /// <summary>
    /// 평소 크기에 대한 지금 크기의 비율 (소인화 중이면 1보다 작다)
    /// </summary>
    public float SizeRate => shrinkRoutine != null ? transform.localScale.x / normalScale.x : 1.0f;

    /// <summary>
    /// time초 동안 작아진다. 이미 작아져 있으면 더 늦게 끝나는 쪽까지 이어진다
    /// </summary>
    public void GetShrink(float time)
    {
        // 작아지면 잡고 있던 블록을 놓는다
        if (isOwner && (isGrab || isGrabAligning)) DeGrab();
        shrinkEndTime = Mathf.Max(shrinkEndTime, Time.time + time);
        AudioManager.Inst.PlayItemSound("Scroll_Smaller", transform.position);
        if (shrinkRoutine != null) return;
        normalScale = transform.localScale;
        shrinkRoutine = StartCoroutine(Shrink());
    }

    IEnumerator Shrink()
    {
        ParticleSystem status = PlayShrinkEffect(shrinkStatusPath, transform.position, transform);
        float rate = 1.0f;
        // 돌아오는 도중에 또 맞으면 그 크기에서 다시 작아진다
        while (IsShrunk || rate < 1.0f)
        {
            float startRate = rate;
            for (int step = 1; step <= shrinkSteps && IsShrunk; step++)
            {
                float from = rate;
                float to = Mathf.Lerp(startRate, shrinkRate, (float)step / shrinkSteps);
                ParticleSystem hit = PlayShrinkEffect(shrinkHitPath, transform.position + Vector3.up * 0.5f * normalScale.y * from, null);
                if (hit != null) hit.transform.localScale = normalScale * from;
                WobbleModel(shrinkWobbles[step - 1]);
                for (float t = 0.0f; t < shrinkStepTime; t += Time.deltaTime)
                {
                    rate = Mathf.Lerp(from, to, Mathf.SmoothStep(0.0f, 1.0f, t / shrinkStepTime));
                    transform.localScale = normalScale * rate;
                    yield return null;
                }
                rate = to;
                transform.localScale = normalScale * rate;
                if (step < shrinkSteps) yield return new WaitForSeconds(shrinkStepHold);
            }
            while (IsShrunk) yield return null;

            AudioManager.Inst.PlayItemSound("Scroll_Grow", transform.position);
            WobbleModel(growWobble);
            while (rate < 1.0f && !IsShrunk)
            {
                rate = Mathf.MoveTowards(rate, 1.0f, Time.deltaTime * (1.0f - shrinkRate) / growTime);
                transform.localScale = normalScale * rate;
                yield return null;
            }
        }
        transform.localScale = normalScale;
        shrinkRoutine = null;
        // 남은 파티클이 사라지면 프리팹 설정(Stop Action)으로 스스로 없어진다
        if (status != null) status.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // 울림을 시작한 시각(x)과 세기(y). 울리는 중에 또 시작하면 겹쳐서 이어진다
    readonly List<Vector2> wobbles = new List<Vector2>();

    /// <summary>
    /// 모델을 눌렀다 튕기듯 울린다. power가 양수면 납작해지는 쪽, 음수면 위로 늘어나는 쪽부터 움직인다.
    /// 카메라와 충돌체가 흔들리지 않도록 모델(발밑이 원점)의 크기만 바꾼다
    /// </summary>
    void WobbleModel(float power)
    {
        if (myAnim == null) return;
        wobbles.Add(new Vector2(Time.time, power));
        if (wobbles.Count == 1) StartCoroutine(Wobble(myAnim.transform));
    }

    IEnumerator Wobble(Transform model)
    {
        Vector3 scale = model.localScale;
        while (true)
        {
            wobbles.RemoveAll(w => Time.time - w.x >= wobbleTime);
            if (wobbles.Count == 0) break;

            float press = 0.0f;
            foreach (Vector2 wobble in wobbles)
            {
                float t = Time.time - wobble.x;
                press += wobble.y * Mathf.Exp(-wobbleDamping * t) * Mathf.Sin(2.0f * Mathf.PI * wobbleFrequency * t);
            }
            float side = 1.0f + press * wobbleSideRate;
            model.localScale = Vector3.Scale(scale, new Vector3(side, 1.0f - press, side));
            yield return null;
        }
        model.localScale = scale;
    }

    ParticleSystem PlayShrinkEffect(string path, Vector3 position, Transform parent)
    {
        GameObject prefab = Resources.Load<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError($"소인화 이펙트를 찾을 수 없습니다: Resources/{path}");
            return null;
        }
        return Instantiate(prefab, position, Quaternion.identity, parent).GetComponent<ParticleSystem>();
    }

    // 해머 공격시 발동
    public void HammerSmash(float Time)
    {
        Collider[] colliders = Physics.OverlapSphere(transform.position, 0.3f, groundMask);

        foreach (Collider collider in colliders)
        {
            PlayerController player = collider.GetComponent<PlayerController>();
            if (player != null)
            {
                player.GetCrowdControl(StatusCode.Stun, Time);
            }
        }
        myAnim.SetTrigger("HammerSmash");

    }

    // 실드가 파괴 될 경우 발동하는 함수 = 기본값 true
    public void ShieldCrashed(bool isCrash = true)
    {
        // 실드 종료 & 스턴
        isShield = false;

        // 지속시간 종료로 인한 소멸시
        if (!isCrash)
        {
            CurShield = 0.0f;
        }

        DownAction();
    }


    private void OnCollisionEnter(Collision collision)
    {
        //Debug.Log($"{collision.gameObject.layer} , {groundMask.value}");
        Debug.Log(collision.gameObject.name);
        // ground 레이어이거나, 블록·다른 캐릭터 등 무엇이든 윗면에 내려선 경우(접촉면이 위를 향함) 착지로 본다.
        // ground 레이어만 보면 블록 위에 착지했을 때 Jump 상태가 끝나지 않는다
        if ( (1 << collision.gameObject.layer) == groundMask || IsLandingContact(collision))
        {
            Debug.Log("Ground");
            if(PlayerSM.CurrentState == p_States[pState.Jump])
            {
                JumpEnd();
                MoveStateCheck();
                EffectManager.Inst.PlayOnce(EffectCode.E_CharacterJump, transform.position);
                AudioManager.Inst.PlayCharacterSound("CharacterLand", transform.position);
            }
        }
    }



    // 접촉점 중 하나라도 바닥처럼 위를 향하는지 (벽·천장 접촉은 착지가 아니다)
    bool IsLandingContact(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y > 0.5f) return true;
        }
        return false;
    }

    private void OnCollisionExit(Collision collision)
    {
        //
        //if (PlayerSM.CurrentState == p_States[pState.Jump])
        //{
        //    if (collision.gameObject.layer == groundMask)
        //    {
        //        //PlayerSM.ChangeState(p_States[pState.Jump]);
        //        isJump = true;
        //    }
        //}

    }

    private void OnCollisionStay(Collision collision)
    {
        
        if (PlayerSM.CurrentState == p_States[pState.Jump])
        {

        }
    }

    #endregion

    #region 데이터인출&수정

    public Team GetEnemyTeam()
    {
        return (Team)((int)myTeam * -1);
    }
    // isSet True = 해당값으로 설정 , False = 해당값만큼 증가
    public void SetHp(float Value,bool isSet = false)
    {
        if (Value > MaxHP)
        {
            CurHP = MaxHP;
            return;
        }

        CurHP = isSet ? Value : CurHP + Value ;
        
    }

    public void SetState(pState state)
    {
        State = state;
    }

    public pState GetState()
    {
        return State;
    }

    public bool GetIsSliding()
    {
        return isSliding;
    }


    #endregion

    #region 승패동작

    // 승패 모션 재생 중. 이때 뛰어도 점프 모션으로 덮지 않는다
    bool isResultMotion = false;

    public void WinAction()
    {
        isResultMotion = true;
        myAnim.SetTrigger("Win");
    }

    public void LoseAction()
    {
        isResultMotion = true;
        myAnim.SetTrigger("Lose");
    }

    public void ActionAllStop()
    {
        grabPoint.curGrabBlock.DeGrab(this);
        myAnim.enabled = false;
        this.enabled = false;
    }

    #endregion



}
