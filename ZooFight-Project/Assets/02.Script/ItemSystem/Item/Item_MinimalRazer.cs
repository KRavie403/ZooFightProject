using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 소형화 광선
/// Value 1 효과 지속 시간
/// Value 2 사출시간
/// Value 3 레이저 반경
/// Value 4 사출속도
/// Value 5 레이저 사거리
/// 광선에 닿은 적은 Value1초 동안 작아진다 (PlayerController.GetShrink). 광선은 벽과 블록에 막힌다
/// </summary>

public class Item_MinimalRazer : Items
{
    public Item_MinimalRazer(PlayerController player) : base(player)
    {

    }

    // 총구에서 뻗는 광선. 쏘는 동안만 켠다
    [SerializeField] LineRenderer beam;

    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();

        AudioManager.Inst.PlayItemSound("MinimalRazer(1)", transform.position);

        HashSet<PlayerController> hitTargets = new HashSet<PlayerController>();
        float duringTime = 0;
        // 쏘던 플레이어가 쓰러지거나 나가면 광선도 멈춘다
        while (duringTime < Value2 && myPlayer != null && !myPlayer.IsDown)
        {
            duringTime += Time.deltaTime;

            Vector3 forward = myPlayer.transform.forward;
            float length = GetClearDistance(ShootOrigin, forward, Mathf.Min(Value5, duringTime * Value4));
            foreach (PlayerController target in ScanEnemiesAhead(length, Value3))
            {
                if (hitTargets.Add(target)) ((IHitScanTarget)target).Hit(this);
            }
            ShowBeam(ShootOrigin + forward * length);
            yield return null;
        }

        ReturnItem();
    }

    void ShowBeam(Vector3 end)
    {
        if (beam == null) return;
        beam.enabled = true;
        beam.SetPosition(0, beam.transform.position);
        beam.SetPosition(1, end);
    }

    public override void ItemEnd()
    {
        if (beam != null) beam.enabled = false;
        base.ItemEnd();
    }

    protected override void PlayUseMotion()
    {
        myPlayer.PlayShoot();
    }
}
