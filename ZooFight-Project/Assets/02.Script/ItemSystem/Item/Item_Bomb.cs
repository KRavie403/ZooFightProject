using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 폭탄
/// Value 1 데미지
/// Value 2 폭탄 유지 시간
/// Value 3 폭발범위
/// Value 4 폭탄 속도
/// Value 5 사거리
/// 캐릭터만 밀려남 블럭은 밀려나지않음
/// <param name="Value1">데미지</param>
/// </summary>
public class Item_Bomb : Items ,IHitScanner
{
    public Item_Bomb(PlayerController player) : base(player)
    {

    }


    [SerializeField]
    EffectPlayer myEffect;
    [SerializeField]
    GameObject NonActiveObj;
    [SerializeField]
    GameObject ActivedObj;

    public HitScanner myHitScanner;
    
    bool isGroundCrash = false;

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

    protected override void Awake()
    {
        base.Awake();
        myCode = ItemCode.Bomb;

        //GetComponent<Rigidbody>().useGravity = false;
    }

    protected override void Start()
    {
        base.Start(); 

    }

    protected override void Update()
    {
        base.Update();

    }

    public override void Initate(List<float> Values, PlayerController player)
    {
        base.Initate(Values, player);

        // 풀에서 재사용될 때 이전 명중 정보 초기화
        isHit = false;
        myTarget = null;

        // 손에 든 동안에는 물리로 움직이지 않게 한다. 중력 없는 일반 Rigidbody라
        // 캐릭터 몸과 겹쳐 밀려나면 그 속도로 계속 흘러가 손에서 멀어졌다(손에 든 폭탄이 보이지 않음)
        SetHeldPhysics(true);
    }

    // 손에 든 동안만 Kinematic으로 둔다. 던진 뒤에는 프리팹 값(Kinematic 아님)으로 되돌린다
    void SetHeldPhysics(bool held)
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null) return;
        if (!body.isKinematic)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.isKinematic = held;
    }

    public void BombSetting(Vector3 pos)
    {
        //ItemAction = BombActive(pos);
        ItemAction = ItemActions();
    }




    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();
        transform.SetParent(null);
        SetHeldPhysics(false);


        bool isMoveEnd = false;

        //transform.localPosition = Vector3.zero;
        // 특정 경로로 이동 시작
        BattleSystems.Inst.routeMaker.RouteKeys[RouteTypes.Arc].
            GetComponent<IRoute>().RouteStart(transform, dir, Value5, Value4, () =>
            {
                // 날아가는 동안 반납되었으면(다음 아이템 지급, 연결 끊김) 아무것도 하지 않는다
                if (!isItemUse) return;
                //NonActiveObj.SetActive(false);
                //ActivedObj.SetActive(true);
                //myHitScanner.Initiate(this, myPlayer.GetEnemyTeam());
                isMoveEnd = true;
                SnapToGround();
                // 중력 없는 일반 Rigidbody라 그대로 두면 부딪힌 속도로 계속 미끄러진다
                SetHeldPhysics(true);
                // 던지기가 끝났으므로 다른 던지는 아이템처럼 새 아이템을 받을 수 있게 칸을 비운다
                ReleaseSlot();
            });
        AudioManager.Inst.PlayCharacterSound("CharacterThrow", transform.position);

        float duringTime = 0;

        // 던진 뒤 Value2초가 지나거나 적이 가까이(0.5) 오면 터진다
        while (true)
        {
            duringTime += Time.deltaTime;

            if (isMoveEnd)
            {
                ScanHitTarget(0.5f);
                if (isHit || duringTime >= Value2)
                {
                    Explode();
                    break;
                }
            }

            yield return null;
        }

        //myHitScanner.SetScanActive(false);

        // 사용이 끝나면 오브젝트 반환
        Debug.Log($"{this} ActiveEnd");
        ReturnItem();
    }

    /// <summary>
    /// 터진다. 반경 Value3 안의 적 모두에게 Hit을 호출한다 (피해와 밀려남은 PlayerController.Hit)
    /// </summary>
    void Explode()
    {
        BombExplosionEffect();
        BombExplosionSound();
        foreach (PlayerController target in ScanEnemies(Value3))
        {
            ((IHitScanTarget)target).Hit(this);
        }
    }

    // 폭발 이펙트 반환까지의 시간(파티클 재생 시간 1초 + 여유)
    const float explosionEffectReturnTime = 2.0f;

    public void BombExplosionEffect()
    {
        // 폭발 위치에서 이펙트를 꺼내 활성화한다. 프리팹의 파티클이 playOnAwake라 활성화와 함께 재생되고,
        // 폭탄 오브젝트가 반환되어도 이펙트는 남도록 폭탄의 자식으로 두지 않는다
        if (EffectManager.Inst.effectPool == null) return;

        GameObject effectObj = EffectManager.Inst.effectPool.GetEffectObject(
            EffectCode.E_Bomb_Explose, transform.position, Quaternion.identity, explosionEffectReturnTime);
        myEffect = effectObj != null ? effectObj.GetComponent<EffectPlayer>() : null;
    }

    public void BombExplosionSound() 
    {
        AudioManager.Inst.PlayItemSound("Bomb", transform.position);
    }

    private void OnCollisionEnter(Collision collision)
    {
        Debug.Log("GroundCollision");
        if(collision.gameObject.layer == LayerMask.GetMask("Ground"))
        {
            Collider[] carshed = Physics.OverlapSphere(transform.position, Value3);
            
            foreach(Collider collider in carshed)
            {
                Debug.Log(collider.gameObject.name);
                Targets.Add(collider.gameObject);
            } 
        }
    }


    // 대상을 넉백시키는 함수 - Transform , 밀려날 거리 , 속도 입력받기
    public void PushOut(Transform[] transform , float Dist , float Speed)
    {

        StartCoroutine(PushedOut(transform, Dist, Speed));
    }

    public IEnumerator PushedOut(Transform[] transform , float Dist , float Speed)
    {
        float duringTime = 0;

        while (duringTime < Dist / Speed) 
        { 
            duringTime += Time.deltaTime;



            yield return null;
        }

    }




    // 던지는 아이템은 같은 던지기 모션을 쓴다
    protected override void PlayUseMotion()
    {
        myPlayer.PlayThrow();
    }
}
