using System.Collections;
using UnityEngine;

/// <summary>
/// 아이템명 : 스테미너드링크
/// Value 1 추가로 회복하는 스테미너 총량
/// Value 2 회복시간
/// 마시면 탈진이 바로 풀리고, Value2초 동안 스테미너가 초당 Value1/Value2 만큼 더 회복된다
/// </summary>

public class Item_StaminaDrink : Items
{

    public Item_StaminaDrink(PlayerController player) : base(player)
    {

    }

    EffectPlayer myEffect = null;
    GameObject myEffectObj = null;

    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();

        myPlayer.EndExhaustion();

        // 마시는 모션 출력 후 바로 움직일 수 있게 사용 상태를 끝낸다 (PowerDrink와 같음)
        myPlayer.PlayDrink();
        myPlayer.ItemUseEnd();

        // 이펙트가 풀에 없으면 이펙트 없이 진행한다
        myEffectObj = EffectManager.Inst.effectPool != null
            ? EffectManager.Inst.effectPool.GetEffectObject(effectCode)
            : null;
        myEffect = myEffectObj != null ? myEffectObj.GetComponent<EffectPlayer>() : null;
        if (myEffect != null)
        {
            myEffect.EffectPlayAll(myPlayer.BuffEffectPoint, 0, true);
        }

        float duringTime = 0;
        while (duringTime < Value2)
        {
            duringTime += Time.deltaTime;
            myPlayer.CurSP += Time.deltaTime * (Value1 / Value2);
            yield return null;
        }

        ReturnItem();
    }

    // 이펙트는 여기서 되돌린다. 지속시간이 끝나기 전에 반납되어도 캐릭터에 남지 않게 한다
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
        base.ItemEnd();
    }
}
