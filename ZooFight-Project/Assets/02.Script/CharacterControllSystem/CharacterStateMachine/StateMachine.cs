using System.Collections;
using System.Collections.Generic;
using UnityEngine;



public class StateMachine 
{
    
    public BaseState CurrentState { get; protected set; }
    public BaseState BeforeState { get; protected set; }

    public void Initalize(BaseState startState)
    {
        CurrentState = startState;
        BeforeState = startState;
        startState.Enter(startState);
    }

    public void ChangeState(BaseState newState)
    {
        //Debug.Log($"{CurrentState} Exit Start");
        BeforeState = CurrentState;
        CurrentState.Exit();

        CurrentState = newState;
        newState.Enter(BeforeState);

        // Idle/Move는 매 프레임 같은 상태로 다시 전환하므로, 실제로 상태가 바뀔 때만 남긴다 (KI-068, KI-069)
        if (BeforeState != CurrentState)
        {
            Logger.Log($"{BeforeState} Exit , {CurrentState} Enter");
        }
    }
    



}
