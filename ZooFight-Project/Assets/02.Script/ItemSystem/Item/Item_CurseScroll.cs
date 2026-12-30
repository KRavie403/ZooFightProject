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

    // 손에서 나는 저주 이펙트. 파티클이 Play On Awake라 켜 두면 준비만 해도 재생되므로 사용할 때만 켠다
    [SerializeField] GameObject curseEffect;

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
        if (curseEffect != null) curseEffect.SetActive(false);
    }

    // 손에 든 위치가 정해진 뒤에 세운다
    public override void UpdateHeldPose(Vector3 carryPoint, Quaternion bodyRotation, float carryWeight, bool isUpright)
    {
        base.UpdateHeldPose(carryPoint, bodyRotation, carryWeight, isUpright);
        // 이펙트에 바닥 원이 있으므로 두루마리를 쥔 각도와 관계없이 똑바로 세운다
        if (curseEffect != null && curseEffect.activeSelf && myPlayer != null)
        {
            curseEffect.transform.rotation = myPlayer.transform.rotation;
        }
    }

    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();
        if (curseEffect != null) curseEffect.SetActive(true);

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

        // 저주 이펙트는 모든 클라이언트에서 적 팀 전원에게 보인다 (메시지 없이 각자 재생한다)
        foreach (PlayerController player in FindObjectsOfType<PlayerController>())
        {
            if (player != myPlayer && player.myTeam == myPlayer.GetEnemyTeam()) player.PlayCurseEffect(Value1);
        }

        // 저주 사운드 재생 대기
        //CurseSoundSetting();

        myPlayer.ItemUseEnd();


        // 두루마리는 주문 모션이 끝나면 손에서 사라지고, 효과가 끝날 때까지 아이템 칸은 그대로 차지한다
        while (duringTime < Value1)
        {
            duringTime += Time.deltaTime;
            HideModelAfterMotion();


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
