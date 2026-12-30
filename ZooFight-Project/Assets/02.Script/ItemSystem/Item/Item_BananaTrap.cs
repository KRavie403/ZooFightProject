using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 아이템명 : 바나나
/// Value 1 밀려나는 속도
/// Value 2 함정 유지시간
/// Value 3 밀려나는 거리
/// Value 4 투사체 속도 
/// Value 5 투척 사거리
/// </summary>

public class Item_BananaTrap : Items , IHitScanner
{
    public Item_BananaTrap(PlayerController player) : base(player) 
    {
        
    }

    //
    [SerializeField]
    GameObject NonActiveObj;
    [SerializeField]
    GameObject ActivedObj;


    const float spinSpeed = 540.0f;     // 날아가며 도는 속도 (도/초)
    const float bounceTime = 0.25f;     // 떨어져서 튀는 시간
    const float bounceHeight = 0.15f;
    // 던지기 전 모델의 자리와 각도
    Vector3 modelPosition;
    Quaternion modelRotation;
    Vector3 peelPosition;
    bool isSpinning = false;

    EffectCode myEffectCode = EffectCode.E_BananaTrap;

    [SerializeField]

    public HitScanner myHitScanner;

    #region 히트스캔 코드
    bool isHit = false;
    public Component[] myTarget;

    Component IHitScanner.myComp => this as Component;

    Component[] IHitScanner.myTargets
    {
        get => myTarget;
    }

    void IHitScanner.AddTarget(Component[] target)
    {
        myTarget = target;
    }

    void IHitScanner.Hit()
    {
        //foreach (Component target in myTarget)
        //{
        //    target.GetComponent<IHitScanTarget>().Hit(this as Component);
        //}
        isHit = true;
    }

    #endregion

    // 혼란 가중으로 인한 재작성중

    protected override void Awake()
    {
        base.Awake();

        //신규코드
        myCode = ItemCode.BananaTrap;

        //기존코드
        // 히트스캐너 생성
        if(GetComponent<HitScanner>() != null )
        {
            myHitScanner = GetComponent<HitScanner>();
            myHitScanner.enabled = false;
        }
        else
        {
            // 미실행 상태로 생성
            myHitScanner = transform.AddComponent<HitScanner>();
            myHitScanner.enabled = false;
        }

        myCode = ItemCode.BananaTrap;

        
    }

    protected override void Start()
    {
        base.Start();

        
        Transform[] objs = GetComponentsInChildren<Transform>();
        foreach( Transform obj in objs )
        {
            if( obj.gameObject.name == "NonActiveObj")
            {
                NonActiveObj = obj.gameObject;
            }
            if( obj.gameObject.name == "ActivedObj")
            {
                ActivedObj = obj.gameObject;
            }
        }

        // 씬의 ItemBase 템플릿처럼 사용자가 없는 오브젝트는 건너뛴다 (사용 시 Initate에서 팀이 설정된다)
        if (myPlayer != null)
        {
            myHitScanner.SetMyTeam(myPlayer.myTeam);
        }

    }

    protected override void Update()
    {
        base.Update();


    }

    protected override void OnEnable()
    {
        base.OnEnable();
        
    }


    public override void Initate(List<float> Values, PlayerController player)
    {
        base.Initate(Values, player);

        // 풀에서 재사용될 때 이전 명중 정보 초기화
        isHit = false;
        myTarget = null;

        myHitScanner.Initiate(this, myPlayer.GetEnemyTeam());

    }



    public override void ItemUse()
    {
        base.ItemUse();

        // 아이템 발동시작시 필요한 동작

        // 코루틴의 동작을 본체로 가져오기
        isItemUse = true;
    }

    public override void ItemHitAction()
    {
        base.ItemHitAction();

    }


    protected override IEnumerator ItemActions()
    {
        // 정보갱신 돌리기
        yield return base.ItemActions();
        transform.SetParent(null);

        bool isMoveEnd = false;

        //transform.localPosition = Vector3.zero;
        // 특정 경로로 이동 시작
        BattleSystems.Inst.routeMaker.RouteKeys[RouteTypes.Arc].
            GetComponent<IRoute>().RouteStart(transform, dir, Value5, Value4, () =>
            {
                // 날아가는 동안 반납되었으면(다음 아이템 지급, 연결 끊김) 아무것도 하지 않는다
                if (!isItemUse) return;
                NonActiveObj.SetActive(false);
                ActivedObj.SetActive(true);
                if (myPlayer != null) myHitScanner.Initiate(this, myPlayer.GetEnemyTeam());
                isMoveEnd = true;
                SnapToGround();
                // 던지기가 끝났으므로 다른 던지는 아이템처럼 새 아이템을 받을 수 있게 칸을 비운다
                ReleaseSlot();
            });
        AudioManager.Inst.PlayCharacterSound("CharacterThrow", transform.position);
        //myPlayer.SetState()
        // 날아가는 동안 던진 방향으로 빙글빙글 돈다
        Transform model = NonActiveObj.transform;
        modelPosition = model.localPosition;
        modelRotation = model.localRotation;
        peelPosition = ActivedObj.transform.localPosition;
        isSpinning = true;
        Vector3 spinAxis = Vector3.Cross(Vector3.up, dir).normalized;
        MeshRenderer modelMesh = NonActiveObj.GetComponentInChildren<MeshRenderer>();
        float duringTime = 0;
        myHitScanner.SetScanActive(true);

        // 바나나 지속시간동안 동작
        while (duringTime < Value2)
        {
            // 던지는동안 지속시간 감소 X

            if (!isMoveEnd)
            {
                if (modelMesh != null) model.RotateAround(modelMesh.bounds.center, spinAxis, spinSpeed * Time.deltaTime);
                yield return null;
                continue;
            }
            duringTime += Time.deltaTime;
            // 바닥에 떨어지면 껍질이 살짝 튀었다가 놓인다
            float bounce = Mathf.Clamp01(duringTime / bounceTime);
            ActivedObj.transform.localPosition = peelPosition + Vector3.up * (bounceHeight * 4.0f * bounce * (1.0f - bounce));
            // 유지시간 체크

            Logger.Log($"test3: banana trap on");

            ScanHitTarget(0.5f);

            if(isHit)
            {
                // 밟힌 자리에서 한 번 재생한다 (밟기 전에는 덫의 위치가 드러나지 않게 이펙트를 내지 않는다)
                EffectManager.Inst.PlayOnce(EffectCode.E_BananaTrap, transform.position);
                AudioManager.Inst.PlayItemSound("BananaTrap", transform.position);
                myTarget[0].GetComponent<IHitScanTarget>().Hit(this);
            Logger.Log($"test3: banana trap hit");
                break;
            }
            Logger.Log($"test3: banana trap end");

            yield return null;
        }
        Debug.Log($"{this} ActiveEnd");

        // 사용이 끝나면 오브젝트 반환
        ReturnItem();

    }

    public override void ItemEnd()
    {
        base.ItemEnd();

        // 날아가다 반납돼도 다음에 들 때 모델이 돌아가 있거나 떠 있지 않게 한다
        if (isSpinning)
        {
            NonActiveObj.transform.localPosition = modelPosition;
            NonActiveObj.transform.localRotation = modelRotation;
            ActivedObj.transform.localPosition = peelPosition;
            isSpinning = false;
        }
        NonActiveObj.SetActive (true);
        ActivedObj.SetActive (false);

    }



    private void OnCollisionEnter(Collision collision)
    {

        //HitScan.Inst.HitScans(this.gameObject, 0.1,PlayerController as Component ,ScanType.Sphere);



        //PlayerController player = collision.gameObject.GetComponent<PlayerController>();
        //if(player != null)
        //{

        //    Targets.Add(player.gameObject);

        //}
    }


    // 바나나는 밟아야 걸리므로 놓일 자리만 작게 보여 준다
    protected override float ThrowRange => 0.3f;

    // 바닥에 닿을 때까지 떨어진다
    protected override bool IsFalling => true;

    // 던지는 아이템은 같은 던지기 모션을 쓴다
    protected override void PlayUseMotion()
    {
        myPlayer.PlayThrow();
    }
}
