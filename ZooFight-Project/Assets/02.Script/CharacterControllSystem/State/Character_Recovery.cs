using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public class Character_Recovery : BaseState
{
    public Character_Recovery(PlayerController player, StateMachine stateMachine) : base(player, stateMachine)
    {

    }


    public override void Initate()
    {

        base.Initate();
        //ableFuncs.Add(PlayerController.pFunc.PlayersMove, player.CurAxisMove);
        player.SetState(PlayerController.pState.Recovery);

    }

    public override void Enter(BaseState BeforeState)
    {
        base.Enter(BeforeState);
        if(BeforeState == player.p_States[PlayerController.pState.Down])
        {

        }
        player.SetState(PlayerController.pState.Recovery);
        endTime = Time.time + player.WakeUpTime;

        // 일어나는 모션
        player.PlayWakeUpMotion();
        player.RecoverFromKnockOut();
    }

    // 다시 움직일 수 있게 되는 시각
    float endTime;

    public override void Exit()
    {
        base.Exit();

    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();
        // 다 일어나면 입력에 따라 Idle/Move로 돌아간다
        if (Time.time >= endTime)
        {
            player.MoveStateCheck();
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

    }
}
