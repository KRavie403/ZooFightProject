using BackEnd;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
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
            myTeam = GetPlayerTeam(Gamemanager.Inst.currentPlayer);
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
                PlaceUIBehindEffect(victoryEffect);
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
                PlaceUIBehindEffect(loseEffect);
                loseEffect.SetActive(true);
            }
        }
    }



    // 테두리 이펙트는 Eff Camera가 그리는 파티클이라, 모든 카메라 뒤에 그려지는 Overlay 캔버스(타이머, 프로필, 미니맵)에 가린다.
    // 결과가 나오면 UI 캔버스를 같은 카메라로 옮기고 이펙트보다 낮은 순서로 두어 이펙트가 앞에 보이게 한다
    private static void PlaceUIBehindEffect(GameObject effect)
    {
        Canvas effectCanvas = effect.GetComponentInParent<Canvas>(true);
        Camera effectCamera = effectCanvas != null ? effectCanvas.worldCamera : null;
        // 지시자 카메라에는 Eff Camera가 쌓여 있지 않다. 이때 옮기면 UI가 사라지므로 그대로 둔다
        if (effectCamera == null || IsStackedOnScreen(effectCamera) == false) return;

        GameSceneManager scene = GameSceneManager.GetInstance();
        if (scene == null || scene.gameResultBlur == null) return;
        Canvas uiCanvas = scene.gameResultBlur.GetComponentInParent<Canvas>(true);
        if (uiCanvas == null || uiCanvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) return;
        uiCanvas = uiCanvas.rootCanvas;

        effectCamera.cullingMask |= LayerMask.GetMask("UI");
        uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        uiCanvas.worldCamera = effectCamera;
        uiCanvas.planeDistance = effectCanvas.planeDistance + 5.0f;
        uiCanvas.sortingOrder = 0;   // 이펙트 파티클은 1 이상
    }

    // 지금 화면을 그리는 카메라의 스택에 들어 있는지
    private static bool IsStackedOnScreen(Camera overlay)
    {
        foreach (Camera cam in Camera.allCameras)
        {
            if (cam.targetTexture != null) continue;
            if (cam.TryGetComponent(out UniversalAdditionalCameraData data) && data.renderType == CameraRenderType.Base
                && data.cameraStack != null && data.cameraStack.Contains(overlay)) return true;
        }
        return false;
    }

    private void WinnerTeamAction(Team winnerTeam)
    {
        if (winnerTeam == Team.NotSetting) return;
        foreach (PlayerController player in FindObjectsOfType<PlayerController>())
        {
            if (GetPlayerTeam(player) == winnerTeam) player.WinAction();
        }
    }

    private void LoseTeamAction(Team winnerTeam)
    {
        if (winnerTeam == Team.NotSetting) return;
        Team loserTeam = (Team)((int)winnerTeam * -1);
        foreach (PlayerController player in FindObjectsOfType<PlayerController>())
        {
            if (GetPlayerTeam(player) == loserTeam) player.LoseAction();
        }
    }

    // 캐릭터의 팀. 매치에서는 PlayerController.myTeam이 설정되지 않고 프리팹 값(RedTeam)으로 남으므로 세션의 팀 정보를 쓴다.
    // 싱글 테스트(더미 포함)는 매치 팀 정보가 없으므로 myTeam을 쓴다
    private static Team GetPlayerTeam(PlayerController controller)
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        Player player = controller.GetComponent<Player>();
        if (match != null && match.IsOfflineMode == false && match.gameRecords != null
            && player != null && match.gameRecords.ContainsKey(player.GetIndex()))
        {
            return match.ConvertTeamNumberToEnum(match.GetTeamInfo(player.GetIndex()));
        }
        return controller.myTeam;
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
