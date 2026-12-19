using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public abstract class BaseState
{

    protected PlayerController player;
    protected StateMachine stateMachine;

    public BaseState(PlayerController player,StateMachine stateMachine)
    {
        this.player = player;
        this.stateMachine = stateMachine;

    }

    public delegate void ableFunc();
    public Dictionary<PlayerController.pFunc, ableFunc> ableFuncs = new();

    public virtual void Initate()
    {
        // Idle은 매 프레임 Exit되므로 여기서 로그를 남기지 않는다 (KI-068)
        act = () => { };

    }

    public virtual void Enter(BaseState BeforeState)
    {
        // 매 프레임 같은 상태로 다시 들어오므로 로그를 남기지 않는다. 상태 전환 로그는 StateMachine.ChangeState에 있다 (KI-068)
    }

    public UnityAction act;

    public virtual void Exit()
    {
        //Debug.Log($"{stateMachine.CurrentState} Exit Start");

    }

    public virtual void LogicUpdate()
    {
    }

    public virtual void PhysicsUpdate()
    {
        
    }

}
