using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 방어포션
/// Value 1 방어막량
/// Value 2 지속시간
/// Value 3
/// 
/// </summary>


public class Item_GuardDrink : Items
{
    public Item_GuardDrink(PlayerController player) : base(player)
    {

    }


    EffectPlayer myEffect;

    protected override void Update()
    {
        base.Update();
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void Awake()
    {
        base.Awake();
    }

    public override void Initate(List<float> Values, PlayerController player)
    {
        base.Initate(Values, player);
        if(Values.Count >= 2)
        {
            Value1 = Values[0];
            Value2 = Values[1];
        }
        myPlayer = player;
    }

    public void ItemSetUp()
    {

    }
    public override void ItemUse()
    {
        base.ItemUse();

        // 시작 동작 이관
        isItemUse = true;
    }

    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();
        float duringTime = 0;

        // 캐릭터 실드 주입
        myPlayer.GetShield(Value1);

        // 마시는 모션 출력 (PowerDrink와 같음)
        myPlayer.PlayDrink();

        // 마시는 동작이 끝나면 다시 움직일 수 있게 사용 상태를 끝낸다 (PowerDrink와 같음)
        myPlayer.ItemUseEnd();

        // 실드 이펙트 생성. 이펙트가 풀에 없으면 이펙트 없이 진행한다
        GameObject myEffectObj = EffectManager.Inst.effectPool != null
            ? EffectManager.Inst.effectPool.GetEffectObject(effectCode)
            : null;
        myEffect = myEffectObj != null ? myEffectObj.GetComponent<EffectPlayer>() : null;
        if (myEffect != null)
        {
            // 실드가 유지되는 동안 반복 재생한다
            myEffect.EffectPlayAll(myPlayer.transform, 0, true);
        }

        // 실드 사운드 출력

        while (duringTime < Value2)
        {
            duringTime += Time.deltaTime;



            // 실드가 중간에 파괴되면 종료 (쓰러짐은 PlayerController.ShieldCrashed가 처리한다)
            if(!myPlayer.isShield)
            {
                duringTime += Value2;
            }


            yield return null;
        }

        ReturnItem();

    }

    // 실드와 이펙트는 여기서 정리한다. 지속시간이 끝나기 전에 반납되어도(다음 아이템 지급) 캐릭터에 남지 않게 한다
    public override void ItemEnd()
    {
        // 실드를 조용히 해제한다 (쓰러지지 않음). 이미 깨졌으면 바뀌는 것이 없다
        if (myPlayer != null)
        {
            myPlayer.CurShield = 0.0f;
            myPlayer.isShield = false;
        }

        if (myEffect != null)
        {
            myEffect.EffectEndAll();
            EffectManager.Inst.effectPool.ReturnObject(myEffect.gameObject);
        }
        myEffect = null;
        base.ItemEnd();
    }


    public void StartShield()
    {
    }
    public void EndShield()
    {

    }
    



}
