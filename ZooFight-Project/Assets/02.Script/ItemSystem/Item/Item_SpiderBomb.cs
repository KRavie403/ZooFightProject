using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 거미줄 폭탄
/// Value 1 (사용 안 함)
/// Value 2 블럭 고정 시간
/// Value 3 폭발 범위
/// Value 4 폭탄 속도
/// Value 5 폭탄 사거리
/// </summary>

public class Item_SpiderBomb : Items
{
    public Item_SpiderBomb(PlayerController player) : base(player)
    {

    }

    EffectPlayer myEffect;

    // 고정된 블록 위에 얹히는 거미줄 재질
    [SerializeField] Material blockWebMaterial;

    protected override void Awake()
    {
        base.Awake();
        // 아이템 코드를 직접 지정한다
        myCode = ItemCode.SpiderBomb;

    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void Update()
    {
        base.Update();
    }

    /// <summary>
    /// 사용하면 폭탄처럼 아치 경로(사거리 Value5, 속도 Value4)로 날아가고,
    /// 착지 지점 반경 Value3 안의 모든 블럭을 Value2초 동안 고정한 뒤 반납된다.
    /// 고정된 블럭은 사용자의 상대 팀만 잡을 수 없다.
    /// 상대 클라이언트에서도 ImmediateUseItem으로 같이 실행되어, 각 클라이언트가 자기 화면의 착지 지점 기준으로 고정한다.
    /// </summary>
    protected override IEnumerator ItemActions()
    {
        // 사용 입력까지 대기 (대기 중 dir은 캐릭터 전방으로 갱신된다)
        yield return base.ItemActions();

        if (myPlayer == null)
        {
            ReturnItem();
            yield break;
        }

        Team lockTeam = myPlayer.GetEnemyTeam();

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

        SnapToGround();
        yield return RollOnGround();

        // 터지는 이펙트. 거미줄은 LockBlocksInRange에서 BlockWeb이 만든다
        EffectManager.Inst.PlayOnce(EffectCode.E_SpiderBomb, transform.position);
        LockBlocksInRange(lockTeam);

        ReturnItem();
    }

    /// <summary>
    /// 현재 위치에서 반경 Value3 안의 블럭을 Value2초 동안 고정하는 함수
    /// </summary>
    void LockBlocksInRange(Team lockTeam)
    {
        HashSet<BlockObject> locked = new HashSet<BlockObject>();
        foreach (Collider col in Physics.OverlapSphere(transform.position, Value3))
        {
            BlockObject block = col.GetComponentInParent<BlockObject>();
            if (block == null || !locked.Add(block)) continue;

            block.LockBlock(Value2, lockTeam);
        }
        if (blockWebMaterial != null) BlockWeb.Create(transform.position, Value3, Value2, locked, blockWebMaterial);
        Debug.Log($"{gameObject.name} lock {locked.Count} blocks for {lockTeam}");
    }

    public override void Initate(List<float> Values, PlayerController player)
    {
        base.Initate(Values, player);

    }

    public override void ItemUse()
    {
        base.ItemUse();

        isItemUse = true;
    }



    protected override float ThrowRange => Value3;
    protected override bool IsRolling => true;

    // 던지는 아이템은 같은 던지기 모션을 쓴다
    protected override void PlayUseMotion()
    {
        myPlayer.PlayThrow();
    }
}
