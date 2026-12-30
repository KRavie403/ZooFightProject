using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 휘핑기
/// Value 1 밀려나는 속도
/// Value 2 바람을 내는 시간
/// Value 3 바람의 반경
/// Value 4 바람의 길이
/// 앞에 있는 캐릭터를 팀 구분 없이 바람으로 날려 보내고(한 번 쓸 때 한 번씩), 블록은 바람을 내는 동안 조금씩 민다
/// </summary>

public class Item_WhippingMachine : Items
{
    public Item_WhippingMachine(PlayerController player) : base(player)
    {

    }

    // 총구에서 나오는 바람 이펙트. 바람을 내는 동안만 켠다
    [SerializeField] GameObject wind;

    /// <summary>
    /// 맞은 캐릭터가 밀려나는 지점까지의 거리 (바람 끝보다 조금 더 멀리)
    /// </summary>
    public float PushDistance => Value4 + 1.0f;

    // 블록이 바람에 밀리는 속도. 걸어서 미는 속도(0.6)보다 조금 느리다
    const float blockPushSpeed = 0.5f;
    // 쓰는 사람이 반동으로 뒤로 밀리는 속도. 한 번 쓰면 0.25쯤 물러난다
    const float recoilSpeed = 0.25f;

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
            foreach (PlayerController target in ScanEnemiesAhead(Value4, Value3, true))
            {
                if (hitTargets.Add(target)) ((IHitScanTarget)target).Hit(this);
            }
            // 블록과 자기 위치는 쓴 사람의 클라이언트가 정해서 보낸다 (걸어서 밀기와 같음)
            if (myPlayer == Gamemanager.Inst.currentPlayer && !Gamemanager.Inst.IsGameEnd)
            {
                PushBlocksAhead(Value4, Value3, blockPushSpeed * Time.deltaTime);
                myPlayer.Recoil(recoilSpeed * Time.deltaTime);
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
