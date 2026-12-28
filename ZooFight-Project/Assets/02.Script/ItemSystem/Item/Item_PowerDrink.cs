using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 파워 드링크
/// Value 1 이동 속도 증가량 퍼센트
/// Value 2 동작 시간
/// 
/// </summary>


public class Item_PowerDrink : Items
{
    public Item_PowerDrink(PlayerController player) : base(player)
    {

    }

    EffectPlayer myEffect = null;
    GameObject myEffectObj = null;

    protected override void Awake()
    {
        base.Awake();

    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void Update()
    {
        base.Update();
    }

    public override void ItemUse()
    {
        base.ItemUse();


    }

    // 속도를 올린 상태인지 (끝날 때 되돌린다)
    bool isSpeedUp = false;

    protected override IEnumerator ItemActions()
    {

        yield return base.ItemActions();

        float duringTime = 0;

        myPlayer.BaseSpeedRate = myPlayer.BaseSpeedRate * (100 + Value1) / 100;
        isSpeedUp = true;

        // 이펙트 출력

        // 마시는 모션 출력 (상체만 마시고 걸을 수 있다. 마시는 동안 달리기 불가)
        myPlayer.PlayDrink();

        myPlayer.ItemUseEnd();

        // 이펙트가 풀에 없으면 이펙트 없이 진행한다
        myEffectObj = EffectManager.Inst.effectPool != null
            ? EffectManager.Inst.effectPool.GetEffectObject(effectCode)
            : null;
        //myEffect = EffectManager.Inst.effectPool.GetEffectObject<EffectPlayer>(EffectCode.E_IncreseStatus, myPlayer.BuffEffectPoint, true);
        myEffect = myEffectObj != null ? myEffectObj.GetComponent<EffectPlayer>() : null;

        if (myEffect != null)
        {
            myEffect.EffectPlayAll(myPlayer.BuffEffectPoint, 0, true);
        }
        // 지속시간 체크
        while (duringTime < Value2)
        {
            duringTime += Time.deltaTime;


            // UI 추가할시 남은값전달은 여기서

            yield return null;

        }

        ReturnItem();
    }

    // 속도와 이펙트는 여기서 되돌린다. 지속시간이 끝나기 전에 반납되어도(다음 아이템 지급) 캐릭터에 남지 않게 한다
    public override void ItemEnd()
    {
        if (myEffect != null)
        {
            myEffect.EffectEndAll();
        }
        if (myEffectObj != null)
        {
            EffectManager.Inst.effectPool.ReturnObject(myEffectObj);
        }
        myEffect = null;
        myEffectObj = null;

        if (isSpeedUp && myPlayer != null) myPlayer.BaseSpeedRate = 1.0f;
        isSpeedUp = false;
        base.ItemEnd();
    }


}
