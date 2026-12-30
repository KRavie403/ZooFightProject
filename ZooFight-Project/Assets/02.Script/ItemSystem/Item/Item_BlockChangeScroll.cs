using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 블럭교환스크롤
/// Value 1 
/// Value 2 이펙트 지속시간
/// Value 3 ???
/// </summary>

public class Item_BlockChangeScroll : Items
{
    public Item_BlockChangeScroll(PlayerController player) : base(player)
    {

    }

    [SerializeField]
    EffectPlayer myEffect;
    bool isEffectPlay = false;
    EffectCode myEffectCode = EffectCode.E_BlockChangeScroll;

    [SerializeField]
    SoundSpeaker mySound;
    bool isSoundPlay = false;   


    //public GameObject myBlockObj;
    public BlockObject myBlock;
    //public GameObject enemyBlockObj;
    public BlockObject enemyBlock;



    protected override void Awake()
    {
        base.Awake();

        myEffectCode = EffectCode.E_BlockChangeScroll;
        myCode = ItemCode.BlockChangeScroll;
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



        // 코루틴의 동작을 본체로 가져오기
        isItemUse = true;

    }
    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();

        Debug.Log(EffectCode.E_BlockChangeScroll.ToString());
        // 정지 상태의 이펙트를 인출해오기 (반납은 ReturnItem에서 한다). 풀에 없으면 이펙트 없이 진행한다
        GameObject effectObj = EffectManager.Inst.effectPool != null
            ? EffectManager.Inst.effectPool.GetEffectObject(EffectCode.E_BlockChangeScroll, null, false)
            : null;
        myEffect = effectObj != null ? effectObj.GetComponent<EffectPlayer>() : null;

        float duringTime = 0;
        // 아군 , 상대편 블럭정보 가져오기
        if (myPlayer.myTeam == Team.RedTeam)
        {
            myBlock = Gamemanager.Inst.RedTeamBlock;
            enemyBlock = Gamemanager.Inst.BlueTeamBlock;
        }
        else if (myPlayer.myTeam == Team.BlueTeam)
        {
            myBlock = Gamemanager.Inst.BlueTeamBlock;
            enemyBlock = Gamemanager.Inst.RedTeamBlock;
        }

        // 팀 블록이 없으면 바꿀 것이 없으므로 끝낸다 (그대로 진행하면 NRE로 ItemUse 상태에 갇힌다)
        if (myBlock == null || enemyBlock == null)
        {
            myPlayer.ItemUseEnd();
            ReturnItem();
            yield break;
        }

        // 잡혀있는 상태 해제
        myBlock.isChangeActive = true;
        enemyBlock.isChangeActive = true;
        myBlock.ForceDeGrab();
        enemyBlock.ForceDeGrab();
        // 상자가 떠오르며 사라졌다가 바뀐 색으로 나타나는 연출. 지금 색으로 시작하도록 팀을 바꾸기 전에 부른다
        BlockSwapMotion.Play(myBlock);
        BlockSwapMotion.Play(enemyBlock);
        // 블럭 교환
        myBlock.ChangeBlockTeam();
        enemyBlock.ChangeBlockTeam();


        // 블럭교환 이펙트 출력준비
        ChangeEffect();
        // 블럭교환 사운드 (내 팀 블록 위치 기준)
        AudioManager.Inst.PlayItemSound("Scroll_BlockSwitch", myBlock.transform.position);

        myBlock.isChangeActive = false;
        enemyBlock.isChangeActive = false;

        myPlayer.ItemUseEnd();

        // 블럭교환 실행
        // 두루마리는 주문 모션이 끝나면 손에서 사라지고, 이펙트가 끝날 때까지 아이템 칸은 그대로 차지한다
        while (duringTime < Value2)
        {
            duringTime += Time.deltaTime;
            HideModelAfterMotion();


            if (isItemUse)
            {
                yield return null;
            }
            else
            {
                yield return base.ItemActions();
            }

        }

        Debug.Log($"{this} ActiveEnd");
        // 아이템 반환
        ReturnItem();
    }

    public override void ReturnItem()
    {
        myBlock = null;
        enemyBlock = null;

        // 교체 예정 
        //myEffect.gameObject.SetActive(false);
        //myEffect.transform.SetParent(transform, false);

        if (myEffect != null) ObjectPoolingManager.instance.ReturnObject(myEffect.gameObject);

        // 교체 코드
        myEffect = null;

        base.ReturnItem();
    }

    public void ChangeEffect()
    {
        if (myEffect == null) return;
        myEffect.gameObject.SetActive(true);

        // 기본이 최상위노드로 인출되게 변경 예정이라 삭제 예정

        myEffect.EffectPlayAll(0, 0, myBlock.transform);
        myEffect.EffectPlayAll(1, 0, enemyBlock.transform);
        
    }

    public IEnumerator ScrollActive()
    {
        float duringTime = 0;
        // 아군 , 상대편 블럭정보 가져오기
        if(myPlayer.myTeam == Team.RedTeam)
        {
            myBlock = Gamemanager.Inst.RedTeamBlock;
            enemyBlock = Gamemanager.Inst.BlueTeamBlock;
        }
        else if (myPlayer.myTeam == Team.BlueTeam)
        {
            myBlock = Gamemanager.Inst.BlueTeamBlock;
            enemyBlock = Gamemanager.Inst.RedTeamBlock;
        }


        // 블럭교환 이펙트 출력준비

        // 블럭교환 사운드 출력준비


        // 블럭교환 실행
        while (duringTime < Value2)
        {
            duringTime += Time.deltaTime;

            yield return null;
        }

    }



    // 두루마리는 같은 주문 모션을 쓴다
    protected override void PlayUseMotion()
    {
        myPlayer.PlayCast();
    }
}
