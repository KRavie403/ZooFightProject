using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 휘핑기
/// Value 1 밀려나는 속도
/// Value 2 바람을 내는 시간
/// Value 3 바람의 반경
/// Value 4 바람의 길이
/// 앞에 있는 적을 바람으로 날려 보낸다. 한 번 쓸 때 적마다 한 번만 맞고, 블록은 밀리지 않는다
/// </summary>

public class Item_WhippingMachine : Items
{
    public Item_WhippingMachine(PlayerController player) : base(player)
    {

    }

    // 총구에서 나오는 바람 이펙트. 바람을 내는 동안만 켠다
    [SerializeField] GameObject wind;

    /// <summary>
    /// 맞은 적이 밀려나는 지점까지의 거리 (바람 끝보다 조금 더 멀리)
    /// </summary>
    public float PushDistance => Value4 + 1.0f;

    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();

        if (wind != null) wind.SetActive(true);
        AudioManager.Inst.PlayItemSound("Whipping Gun", transform.position);

        HashSet<PlayerController> hitTargets = new HashSet<PlayerController>();
        float duringTime = 0;
        // 쓰던 플레이어가 쓰러지거나 나가면 바람도 멈춘다
        while (duringTime < Value2 && myPlayer != null && !myPlayer.IsDown)
        {
            duringTime += Time.deltaTime;
            foreach (PlayerController target in ScanEnemiesAhead(Value4, Value3))
            {
                if (hitTargets.Add(target)) ((IHitScanTarget)target).Hit(this);
            }
            yield return null;
        }

        ReturnItem();
    }

    public override void ItemEnd()
    {
        if (wind != null) wind.SetActive(false);
        base.ItemEnd();
    }

    protected override void PlayUseMotion()
    {
        myPlayer.PlayShoot();
    }
}
