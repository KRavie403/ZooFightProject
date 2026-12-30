using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 먹물폭탄
/// Value 1 시야 방해 정도
/// Value 2 효과 지속 시간
/// Value 3 효과 적용 범위
/// Value 4 폭탄 속도
/// Value 5 사거리
/// </summary>

public class Item_InkBomb : Items , IHitScanner
{
    public Item_InkBomb(PlayerController player) : base(player)
    {

    }

    [SerializeField]
    EffectPlayer myEffect;
    [SerializeField]
    GameObject NonActiveObj;
    [SerializeField]
    GameObject ActivedObj;

    public HitScanner HitScanner;

    // 바닥 얼룩이 다 사라질 때까지 이펙트를 풀에 돌려주지 않는다
    const float floorInkTime = 3.6f;

    bool isGroundCrash = false;

    bool isItemActive = false;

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
        // 프리팹에 myCode가 저장되어 있지 않으므로 직접 지정한다
        myCode = ItemCode.InkBomb;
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
    }

    /// <summary>
    /// 사용하면 폭탄처럼 아치 경로(사거리 Value5, 속도 Value4)로 날아가고,
    /// 바닥에 닿자마자 그 자리에서 반경 Value3 안의 적 한 명에게 Hit을 호출한 뒤 반납된다.
    /// 맞은 쪽 처리(Value2초 동안 시야 가림)는 PlayerController.Hit에서 하며, 맞은 사람의 클라이언트에서만 적용된다(A안).
    /// </summary>
    protected override IEnumerator ItemActions()
    {
        // 사용 입력까지 대기 (대기 중 dir은 캐릭터 전방으로 갱신된다)
        yield return base.ItemActions();

        transform.SetParent(null);

        bool isMoveEnd = false;
        BattleSystems.Inst.routeMaker.RouteKeys[RouteTypes.Arc].
            GetComponent<IRoute>().RouteStart(transform, dir, Value5, Value4, () =>
            {
                // 날아가는 동안 반납되었으면(다음 아이템 지급, 연결 끊김) 아무것도 하지 않는다
                if (!isItemUse) return;
                isMoveEnd = true;
                if (myPlayer != null) myPlayer.ItemUseEnd();
            });
        AudioManager.Inst.PlayCharacterSound("CharacterThrow", transform.position);

        // 착지까지 대기
        while (!isMoveEnd)
        {
            yield return null;
        }

        // 바닥에 닿은 모습을 한 프레임 보이고 구르지 않고 바로 터진다
        SnapToGround();
        yield return null;
        MoveOriginToGround();

        EffectManager.Inst.PlayOnce(EffectCode.E_InkBomb, transform.position, floorInkTime);
        ScanHitTarget(Value3);
        if (isHit && myTarget != null && myTarget.Length > 0 && myTarget[0] != null)
        {
            myTarget[0].GetComponent<IHitScanTarget>()?.Hit(this);
        }

        ReturnItem();
    }

    void BombEffectSetting()
    {

    }
    void BombSoundSetting()
    {

    }




    protected override float ThrowRange => Value3;
    protected override bool IsExplodingAtWall => true;

    // 던지는 아이템은 같은 던지기 모션을 쓴다
    protected override void PlayUseMotion()
    {
        myPlayer.PlayThrow();
    }
}
