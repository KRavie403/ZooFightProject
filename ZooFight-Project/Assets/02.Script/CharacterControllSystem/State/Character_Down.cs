using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Character_Down : BaseState
{
    public Character_Down(PlayerController player, StateMachine stateMachine) : base(player, stateMachine)
    {

    }


    public override void Initate()
    {

        base.Initate();
        //ableFuncs.Add(PlayerController.pFunc.PlayersMove, player.CurAxisMove);

    }

    // 일어나기 시작하는 시각
    float endTime;

    public override void Enter(BaseState BeforeState)
    {
        base.Enter(BeforeState);
        player.SetState(PlayerController.pState.Down);

        // 쓰러진 동안 멈추고, 이동·점프·아이템 준비/사용을 막는다
        player.AxisX = 0;
        player.AxisY = 0;
        player.myAnim.SetBool("IsMoving", false);
        player.myAnim.SetBool("IsRunning", false);
        player.LockActions(player.DownTime + player.WakeUpTime);
        endTime = Time.time + player.DownTime;

        // 뒤로 넘어져 누운 모션
        player.PlayDownMotion();
    }

    public override void Exit()
    {
        base.Exit();

    }

    public override void LogicUpdate()
    {

        base.LogicUpdate();

        // 시간이 지나면 일어난다
        if (Time.time >= endTime)
        {
            stateMachine.ChangeState(player.p_States[PlayerController.pState.Recovery]);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

    }

    IEnumerator DownStateAction()
    {
        float time = 0;
        while (true)
        {
            time += Time.deltaTime;

            yield return null;
        }
    }

}
