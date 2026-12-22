using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Protocol;

/// <summary>
/// 아이템명 : 뿅망치
/// Value 1 데미지 -  미사용 가능성 O
/// Value 2 스턴 시간
/// Value 3 발동 범위 - 타격지점주위 범위
/// Value 4 
/// Value 5 사거리 - 휘두를수 있는 범위
/// </summary>

public class Item_ToyHammer : Items , IHitScanner
{
    public Item_ToyHammer(PlayerController player) : base(player)
    {

    }


    [SerializeField]
    EffectPlayer myEffect;
    [SerializeField]
    SoundSpeaker mySound;

    public enum HammerAction
    {
        Smash = 0, hit , disappear
    }

    #region 히트스캔 코드

    // HitScan.ScanSphere는 플레이어를 찾으면 스캔 주체의 IHitScanner.AddTarget을 호출한다
    // 구현이 없으면 그 자리에서 NRE가 나서 타격과 반납이 모두 멈추므로, 다른 아이템(InkBomb 등)과 같이 결과만 받아 둔다
    // 실제 타격 대상은 ScanHitTarget의 반환값으로 정한다
    Component[] myTarget;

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
    }

    #endregion
    

    protected override void Awake()
    {
        base.Awake();
        // 다른 아이템과 같이 아이템 코드를 직접 지정한다 (프리팹에 myCode가 저장되어 있지 않다)
        myCode = ItemCode.ToyHammer;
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
        impactConfirmed = false;
        base.ItemUse();
    }

    // 다른 플레이어의 망치: 휘두른 플레이어 클라이언트의 내리찍기 확인(HammerImpactMessage)을 받았는지
    bool impactConfirmed = false;
    // 확인을 이 시간(초)까지 기다린다. 휘두른 플레이어의 연결이 끊긴 경우 등에 대비한다
    const float impactConfirmTimeout = 2.0f;

    /// <summary>
    /// 휘두른 플레이어가 쓰러지지 않고 내리찍었다는 확인 (WorldManager가 HammerImpactMessage를 받으면 부른다)
    /// </summary>
    public void ConfirmImpact()
    {
        impactConfirmed = true;
    }

    // 망치를 내리찍는 모션
    protected override void PlayUseMotion()
    {
        myPlayer.PlaySmash();
    }
    public override void Initate(List<float> Values, PlayerController player)
    {
        base.Initate(Values, player);
    }

    /// <summary>
    /// 사용하면 캐릭터 앞쪽 Value5 거리 지점에서 반경 Value3 안의 적 한 명을 타격한다.
    /// 맞은 쪽 처리(피해 Value1, 기절 Value2)는 PlayerController.Hit에서 한다.
    /// 상대 클라이언트에서도 ImmediateUseItem으로 같이 실행되며, 효과는 맞은 사람의 클라이언트에서만 적용된다(A안).
    /// </summary>
    protected override IEnumerator ItemActions()
    {
        // 사용 입력까지 대기 (대기 중 dir은 캐릭터 전방으로 갱신된다)
        yield return base.ItemActions();

        // 휘두르는 모션(PlayUseMotion)에서 망치가 바닥을 내리찍을 때까지 손에 든 채 기다린다
        yield return new WaitForSeconds(PlayerController.SmashImpactDelay);

        // 내리찍기 전에 쓰러지면 타격하지 않는다.
        // 쓰러짐은 휘두른 플레이어 본인의 클라이언트가 가장 먼저 알므로, 그 클라이언트가 판정 여부를 정한다:
        // 본인 망치면 쓰러지지 않았을 때 HammerImpactMessage를 보내고, 다른 플레이어의 망치면 그 확인을 받았을 때만 타격한다
        // (쓰러짐 알림이 늦게 와도 맞지 않는다). 피해는 지금처럼 맞은 플레이어 본인의 클라이언트에서 적용된다
        bool strike = false;
        if (myPlayer != null && Gamemanager.Inst.currentPlayer == myPlayer)
        {
            strike = !myPlayer.IsDown;
            if (strike)
            {
                HammerImpactMessage msg = new HammerImpactMessage(BackEndMatchManager.GetInstance().GetMySessionId());
                BackEndMatchManager.GetInstance().SendDataToInGame<HammerImpactMessage>(msg);
            }
        }
        else if (myPlayer != null)
        {
            float waitTime = 0.0f;
            while (!impactConfirmed && myPlayer != null && !myPlayer.IsDown && waitTime < impactConfirmTimeout)
            {
                waitTime += Time.deltaTime;
                yield return null;
            }
            strike = impactConfirmed && myPlayer != null;
        }

        if (strike)
        {
            Vector3 forward = dir.sqrMagnitude > 0.0f ? dir : myPlayer.transform.forward;
            forward.y = 0.0f;

            // 타격 지점으로 옮긴 뒤 범위 판정
            transform.position = myPlayer.transform.position + forward.normalized * Value5;
            PlayerController target = ScanHitTarget(Value3);
            if (target != null)
            {
                HammerEffectPlay(HammerAction.hit);
                target.GetComponent<IHitScanTarget>()?.Hit(this);
            }
            else
            {
                HammerEffectPlay(HammerAction.Smash);
            }
        }

        // 한 번 휘두르면 사용 종료
        ReturnItem();
    }



    public void HammerSetting(Vector3 pos)
    {
        ItemAction = HammerActive(pos);
    }

    public IEnumerator HammerActive(Vector3 pos)
    {
        // 방향 설정
        Vector3 dir = Vector3.Normalize(pos - myPlayer.transform.position);

        // 해머 이펙트 출력대기
        HammerEffectSetting();
        // 해머 사운드 재생대기
        HammerSoundSetting();

        //myPlayer.
        // 해머 휘두르기
        while (!isItemUseEnd)
        {

            // 타격 감지시 이펙트 사운드 출력 & 타격대상 스턴

            
            yield return null;
        }
    }

    public void HammerEffectSetting()
    {

    }

    public void HammerSoundSetting()
    {

    }

    public void HammerEffectPlay(HammerAction action)
    {
        switch (action)
        {
            case HammerAction.Smash:
                // 빗나가면 내리친 자리에 먼지만 난다
                EffectManager.Inst.PlayOnce(EffectCode.E_CharacterJump, transform.position);
                break;
            case HammerAction.hit:
                // 맞으면 별이 튄다
                EffectManager.Inst.PlayOnce(EffectCode.E_CharacterDamaged, transform.position);
                AudioManager.Inst.PlayItemSound("ToyHammer(1)", transform.position);
                break;
            case HammerAction.disappear:
                break;
            default:
                break;
        }
    }

    public void HammerSoundPlay(HammerAction action)
    {
        switch (action)
        {
            case HammerAction.Smash:
                break;
            case HammerAction.hit:
                break;
            case HammerAction.disappear:
                break;
            default:
                break;
        }
    }










}
