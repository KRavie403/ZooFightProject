using System.Collections;
using System.Collections.Generic;
using UnityEngine;


/// <summary>
/// 아이템명 : 저주 스크롤
/// Value 1 지속시간
/// 
/// </summary>


public class Item_CurseScroll : Items
{
    public Item_CurseScroll(PlayerController player) : base(player)
    {

    }


    public EffectPlayer effectPlayer;

    Team TargetTeam = 0;

    List<PlayerController> myTargets = new List<PlayerController>();

    protected override void Awake()
    {
        base.Awake();
        myCode = ItemCode.CurseScroll;
    }

    // Start is called before the first frame update
    protected override void Start()
    {
        base.Start();
    }

    // Update is called once per frame
    protected override void Update()
    {
        base.Update();
    }

    public override void ItemHitAction()
    {
        base.ItemHitAction();

    }

    public override void Initate(List<float> Values, PlayerController player)
    {
        base.Initate(Values, player);
    }

    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();

        float duringTime = 0.0f;

        // 대상 캐릭터 확정 및 키 반전
        // 각 클라이언트가 아이템 동작을 똑같이 재생하므로, 이 클라이언트의 플레이어가
        // 사용자의 적 팀일 때만 그 플레이어에게 키 반전을 건다 (반전 해제는 PlayerController가 처리)
        PlayerController localPlayer = Gamemanager.Inst.currentPlayer;
        if (localPlayer != null
            && localPlayer != myPlayer
            && localPlayer.myTeam == myPlayer.GetEnemyTeam())
        {
            localPlayer.KeyReverse(Value1);
        }

        // 저주 이펙트 출력 대기
        //CuresEffectSetting();
        // 저주 사운드 재생 대기
        //CurseSoundSetting();

        myPlayer.ItemUseEnd();


        while (duringTime < Value1)
        {
            duringTime += Time.deltaTime;


            yield return null;

        }

        // 아이템 반환
        ReturnItem();
    }

    public void CuresTargetSetting()
    {
        if(myPlayer.myTeam != Team.NotSetting)
        {
            TargetTeam = (Team)((int)myPlayer.myTeam * -1);
            // 타겟팀의 팀원들 인출해오기

        }
    }

    public void CuresEffectSetting()
    {
        for (int i = 0; i < myTargets.Count; i++)
        {
            // 추후 이펙트 매니저를 통해서 발동할수있도록 수정예정
            effectPlayer.EffectPlay(0, myTargets[i].transform);
        }
    }

    public void CurseSoundSetting()
    {
        // 사운드버전 제작 필요
        for (int i = 0; i < myTargets.Count; i++)
        {
            // 추후 사운드 매니저를 통해서 발동할수있도록 수정예정

        }
    }


    // 두루마리는 같은 주문 모션을 쓴다
    protected override void PlayUseMotion()
    {
        myPlayer.PlayCast();
    }
}
