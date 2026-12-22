using BackEnd;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class VictoryDecision : MonoBehaviour
{
    [SerializeField] private Team DecisionTeam = Team.NotSetting;

    [Header("Victory / Lose Effect")]
    [SerializeField] private GameObject victoryEffect;
    [SerializeField] private GameObject loseEffect;

    private Coroutine movingNextSceneCoroutine;

    // 게임 종료 알림 이벤트 (단순 Action)
    public static event System.Action<Team> OnGameVictory;

    // 씬에 활성화된 골대 목록. 호스트의 GameEnd로 승리 연출을 재생할 때 사용한다
    static readonly List<VictoryDecision> activeDecisions = new List<VictoryDecision>();

    private void OnEnable() { activeDecisions.Add(this); }
    private void OnDisable() { activeDecisions.Remove(this); }

    /// <summary>
    /// 호스트가 보낸 GameEnd로 승리 팀을 받았을 때, 이 클라이언트에서 아직 골 판정이 나지 않았으면 승리 연출만 실행한다.
    /// 종료 알림(OnGameVictory)은 보내지 않는다.
    /// </summary>
    public static void ApplyRemoteVictory(Team winnerTeam)
    {
        if (Gamemanager.Inst.IsGameEnd) return;
        if (winnerTeam != Team.RedTeam && winnerTeam != Team.BlueTeam) return;

        // 같은 팀 골대 중 이펙트가 연결된 것을 우선 사용
        VictoryDecision target = null;
        foreach (var decision in activeDecisions)
        {
            if (decision == null || decision.DecisionTeam != winnerTeam) continue;
            if (target == null || (target.victoryEffect == null && decision.victoryEffect != null))
            {
                target = decision;
            }
        }
        if (target == null) return;

        target.HandleVictory(winnerTeam, false);
    }

    private void Start() 
    { 
        if (victoryEffect != null) 
            victoryEffect.SetActive(false); 
        if (loseEffect != null) 
            loseEffect.SetActive(false); 
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Gamemanager.Inst.IsGameEnd) return;
        if (DecisionTeam == Team.NotSetting) return;

        BlockObject block = other.GetComponent<BlockObject>();
        if (block == null) return;
        if (block.myTeam == Team.NotSetting) return;

        if (block.myTeam == DecisionTeam)
        {
            HandleVictory(block.myTeam, true);
        }
    }

    // notifyGameEnd: 이 클라이언트의 골 판정이면 true(WorldManager에 종료 알림), 호스트 GameEnd로 재생하면 false
    private void HandleVictory(Team winnerTeam, bool notifyGameEnd)
    {
        // 게임 종료 정보 저장
        Gamemanager.Inst.IsGameEnd = true;

        Gamemanager.Inst.VictoryTeam = winnerTeam;

        // 승리/패배 이펙트 가시화
        ShowResultEffect(winnerTeam);

        // 연출 실행
        WinnerTeamAction(winnerTeam);
        LoseTeamAction(winnerTeam);

        ClientInputManager.Inst.SetGameOver(true);

        // WorldManager에 알림
        if (notifyGameEnd)
        {
            OnGameVictory?.Invoke(winnerTeam);
        }
    }

    private void ShowResultEffect(Team winnerTeam)
    {
        Logger.Log($"winnerTeam: {winnerTeam}");

        if (victoryEffect != null)
            victoryEffect.SetActive(false);

        if (loseEffect != null)
            loseEffect.SetActive(false);

        // 내 팀: 캐릭터가 있으면 캐릭터의 팀, 캐릭터가 없는 지시자는 매치의 팀 정보
        // 둘 다 없으면 팀을 알 수 없으므로 이펙트를 생략 (NRE로 종료 알림이 막히지 않게)
        Team myTeam;
        if (Gamemanager.Inst.currentPlayer != null)
        {
            myTeam = Gamemanager.Inst.currentPlayer.myTeam;
        }
        else
        {
            BackEndMatchManager match = BackEndMatchManager.GetInstance();
            if (match == null || match.AmICommander() == false) return;
            myTeam = match.ConvertTeamNumberToEnum(match.GetTeamInfo(match.GetMySessionId()));
        }
        Logger.Log($"myTeam: {myTeam}");

        if (myTeam == Team.NotSetting)
            return;

        if (myTeam == winnerTeam)
        {
            Logger.Log($"result Team: {winnerTeam}-{myTeam}");

            if (victoryEffect != null)
            {
                victoryEffect.SetActive(true);
            }
            else
            {
                Logger.LogError("victoryEffect가 NULL입니다.");
            }
        }
        else
        {
            if (loseEffect != null)
            {
                loseEffect.SetActive(true);
            }
        }
    }



    private void WinnerTeamAction(Team winnerTeam)
    {
        //Gamemanager.Inst.GetTeam(WinnerTeam);
        if (winnerTeam == Team.NotSetting) return;
        if (Gamemanager.Inst.currentPlayer != null)
        {
            Gamemanager.Inst.currentPlayer.WinAction();
        }
        //서버 업로드시 사용할 부분
        for (int i = 0; i < Gamemanager.Inst.GetTeamId(winnerTeam).Count; i++)
        {
            // 승리 애니메이션 동작
            //if (Gamemanager.Inst.)
            //Gamemanager.Inst.GetTeam(winnerTeam)
            //    [Gamemanager.Inst.GetWinnerTeamId()[i]].WinAction();
        }
    }

    private void LoseTeamAction(Team winnerTeam)
    {
        //Gamemanager.Inst.GetEnemyTeam(WinnerTeam);
        if (winnerTeam == Team.NotSetting) return;
        //Gamemanager.Inst.currentPlayer.LoseAction();

        // 서버 업로드시 사용할부분
        for (int i = 0; i < Gamemanager.Inst.GetTeamId((Team)((int)winnerTeam * -1)).Count; i++)
        {
            // 승리 애니메이션 동작
            //Gamemanager.Inst.GetEnemyTeam(winnerTeam)
            //    [Gamemanager.Inst.GetLoserTeamId()[i]].LoseAction();
        }
    }

}




//using System.Collections;
//using System.Collections.Generic;
//using Unity.VisualScripting;
//using UnityEngine;
//using UnityEngine.SceneManagement;

//public class VictoryDecision : MonoBehaviour
//{
//    [SerializeField]
//    Team DecisionTeam = Team.NotSetting;

//    BlockObject enterBlock;

//    private Coroutine movingNextSceneCoroutine;

//    private void Update()
//    {
//        if (Gamemanager.Inst.IsGameEnd) return;
//        if (DecisionTeam == Team.NotSetting) return;
//        if (enterBlock != null)
//        {
//            if (enterBlock.myTeam == Team.NotSetting) return;

//            if (enterBlock.myTeam == DecisionTeam) 
//            {
//                // 승리팀 정보 & 게임 종료 정보 저장
//                Gamemanager.Inst.IsGameEnd = true;
//                Gamemanager.Inst.VictoryTeam = enterBlock.myTeam;

//                // 승리 & 패배 애니메이션 등등 출력
//                WinnerTeamAction(Gamemanager.Inst.VictoryTeam);
//                LoseTeamAction(Gamemanager.Inst.VictoryTeam);

//                // 씬 전환 실행
//                //if (movingNextSceneCoroutine != null)
//                //{
//                //    StopCoroutine(movingNextSceneCoroutine);
//                //}
//                movingNextSceneCoroutine = StartCoroutine(MovingNextScene());
//            }
//        }
//    }


//    private void OnTriggerEnter(Collider other)
//    {
//        if(other.GetComponent<BlockObject>() != null)
//        {
//            enterBlock = other.GetComponent<BlockObject>();
//        }

//    }
//    private void OnTriggerExit(Collider other)
//    {
//        if(other.GetComponent <BlockObject>() != null)
//        {
//            if(other.GetComponent<BlockObject>() == enterBlock)
//            {
//                enterBlock = null;
//            }
//        }
//    }
//    private void OnTriggerStay(Collider other)
//    {
//        if(other.GetComponent<BlockObject>() != null)
//        {
//            if(enterBlock == null)
//            {
//                enterBlock = other.GetComponent<BlockObject>();
//            }
//        }
//    }

//    public void WinnerTeamAction(Team WinnerTeam)
//    {
//        //Gamemanager.Inst.GetTeam(WinnerTeam);
//        if (WinnerTeam == Team.NotSetting) return;
//        Gamemanager.Inst.currentPlayer.WinAction();
//        // 서버 업로드시 사용할 부분
//        //for (int i = 0; i < Gamemanager.Inst.GetTeamId(WinnerTeam).Count; i++)
//        //{
//        //    // 승리 애니메이션 동작
//        //    //if (Gamemanager.Inst.)
//        //    Gamemanager.Inst.GetTeam(WinnerTeam)
//        //        [Gamemanager.Inst.GetWinnerTeamId()[i]].WinAction();
//        //}

//    }
//    public void LoseTeamAction(Team WinnerTeam)
//    {
//        //Gamemanager.Inst.GetEnemyTeam(WinnerTeam);
//        if (WinnerTeam == Team.NotSetting) return;
//        Gamemanager.Inst.currentPlayer.LoseAction();

//        // 서버 업로드시 사용할부분
//        //for (int i = 0; i < Gamemanager.Inst.GetTeamId((myHitScanner.Team)((int)WinnerTeam*-1)).Count; i++)
//        //{
//        //    // 승리 애니메이션 동작
//        //    Gamemanager.Inst.GetEnemyTeam(WinnerTeam)
//        //        [Gamemanager.Inst.GetLoserTeamId()[i]].LoseAction();
//        //}
//    }

//    IEnumerator MovingNextScene()
//    {
//        Debug.Log("MovingNextScene");

//        yield return new WaitForSeconds(1.0f);
//        SceneManager.LoadScene(3);

//        //  씬 로드 후 코루틴 참조를 초기화
//        movingNextSceneCoroutine = null;
//    }

//}
