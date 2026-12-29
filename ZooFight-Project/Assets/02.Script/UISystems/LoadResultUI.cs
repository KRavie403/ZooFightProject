using System.Collections.Generic;
using BackEnd;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BackEnd.Tcp;

public class LoadResultUI : MonoBehaviour
{
    private static LoadResultUI inst;

    // Eff-카메라 조정
    [SerializeField] private Camera EFFCamera;
    [SerializeField] private float _winFOV = 50f;
    [SerializeField] private float _loseFOV = 111f;

    public GameObject eff1;
    public GameObject eff2;
    // 이전의 파티클 테두리. 결과 창과 겹쳐 지저분해 끄고, ResultIntro의 가장자리 연기로 대신한다
    [SerializeField] private bool showBorderEffect = false;

    // 결과 이미지
    public Image text;
    public Image t1;
    public Image t2;
    public Image[] t1Img;
    public Image[] t2Img;

    public Sprite[] textSprite;
    public Sprite[] redSprite;
    public Sprite[] blueSprite;

    public TMP_Text[] t1UserName;
    public TMP_Text[] t2UserName;

    private void Awake()
    {
        if (inst != null)
        {
            Destroy(inst);
        }
        inst = this;
    }

    public static LoadResultUI GetInstance()
    {
        if (inst == null)
        {
            Logger.LogError("LoadResultUI 인스턴스가 존재하지 않습니다.");
            return null;
        }

        return inst;
    }

    private void Start()
    {
        eff1.SetActive(false);
        eff2.SetActive(false);
    }

    public void LoadResultBGM()
    {
        AudioManager.Inst.PlayBackgroundMusic("GameResultScene");
    }


    public void LoadResultImg()
    {
        Logger.Log("playerTeam: LoadResultImg 실행");

        var sessionId = BackEndMatchManager.GetInstance().GetMySessionId();
        var team = BackEndMatchManager.GetInstance().GetTeamInfo(sessionId);
        Team playerTeam = BackEndMatchManager.GetInstance().ConvertTeamNumberToEnum(team);

        Team winningTeam = Gamemanager.Inst.VictoryTeam;                   // 승리팀 정보 가져오기
 
        Logger.Log($"playerTeam:: playerTeam: {playerTeam}");
        Logger.Log($"playerTeam:: winningTeam: {winningTeam}");

        // 승리
        if (winningTeam == playerTeam)
        {
            text.sprite = textSprite[0];
            if (playerTeam == Team.RedTeam)
            {
                t1.sprite = redSprite[0];
                t2.sprite = blueSprite[2];
                
                t1Img[0].color = new Color(0.549f, 0.086f, 0.122f, 1f);
                t1Img[1].color = new Color(0.427f, 0.067f, 0.094f, 1f);
                t1Img[2].color = new Color(0.361f, 0.059f, 0.078f, 1f);

                t2Img[0].color = new Color(0.059f, 0.118f, 0.294f, 1f);
                t2Img[1].color = new Color(0.075f, 0.141f, 0.349f, 1f);
                t2Img[2].color = new Color(0.176f, 0.251f, 0.463f, 1f);
            }
            else if (playerTeam == Team.BlueTeam)
            {
                t1.sprite = blueSprite[0];
                t2.sprite = redSprite[2];

                t1Img[0].color = new Color(0.176f, 0.251f, 0.463f, 1f);
                t1Img[1].color = new Color(0.075f, 0.141f, 0.349f, 1f);
                t1Img[2].color = new Color(0.059f, 0.118f, 0.294f, 1f);

                t2Img[0].color = new Color(0.361f, 0.059f, 0.078f, 1f);
                t2Img[1].color = new Color(0.427f, 0.067f, 0.094f, 1f);
                t2Img[2].color = new Color(0.549f, 0.086f, 0.122f, 1f);
            }
        }
        // 무승부
        else if (winningTeam == Team.NotSetting)
        {
            text.sprite = textSprite[1];
            t1.sprite = blueSprite[1];
            t2.sprite = redSprite[1];

            t1Img[0].color = new Color(0.176f, 0.251f, 0.463f, 1f);
            t1Img[1].color = new Color(0.067f, 0.157f, 0.427f, 1f);
            t1Img[2].color = new Color(0.059f, 0.137f, 0.361f, 1f);

            t2Img[0].color = new Color(0.361f, 0.059f, 0.078f, 1f);
            t2Img[1].color = new Color(0.427f, 0.067f, 0.094f, 1f);
            t2Img[2].color = new Color(0.549f, 0.086f, 0.122f, 1f);
        }
        // 패배
        else  
        {
            text.sprite = textSprite[2];
            if (playerTeam == Team.RedTeam)
            {
                t1.sprite = blueSprite[0];
                t2.sprite = redSprite[2];

                t1Img[0].color = new Color(0.176f, 0.251f, 0.463f, 1f);
                t1Img[1].color = new Color(0.075f, 0.141f, 0.349f, 1f);
                t1Img[2].color = new Color(0.059f, 0.118f, 0.294f, 1f);

                t2Img[0].color = new Color(0.361f, 0.059f, 0.078f, 1f);
                t2Img[1].color = new Color(0.427f, 0.067f, 0.094f, 1f);
                t2Img[2].color = new Color(0.549f, 0.086f, 0.122f, 1f);
            }
            else if (playerTeam == Team.BlueTeam)
            {
                t1.sprite = redSprite[0];
                t2.sprite = blueSprite[2];

                t1Img[0].color = new Color(0.549f, 0.086f, 0.122f, 1f);
                t1Img[1].color = new Color(0.427f, 0.067f, 0.094f, 1f);
                t1Img[2].color = new Color(0.361f, 0.059f, 0.078f, 1f);

                t2Img[0].color = new Color(0.059f, 0.118f, 0.294f, 1f);
                t2Img[1].color = new Color(0.075f, 0.141f, 0.349f, 1f);
                t2Img[2].color = new Color(0.176f, 0.251f, 0.463f, 1f);
            }
        }
    }

    public void LoadUserName(MatchGameResult matchGameResult)
    {
        Logger.Log("LoadUserName 실행");

        if (Gamemanager.Inst.VictoryTeam == Team.NotSetting)
        {
            // 무승부 화면은 t1이 블루팀, t2가 레드팀이다 (LoadResultImg)
            SetUserNames(t1UserName, GetTeamSessions(matchGameResult.m_draws, Team.BlueTeam));
            SetUserNames(t2UserName, GetTeamSessions(matchGameResult.m_draws, Team.RedTeam));
        }
        else
        {
            SetUserNames(t1UserName, matchGameResult.m_winners);
            SetUserNames(t2UserName, matchGameResult.m_losers);
        }
    }

    private List<SessionId> GetTeamSessions(List<SessionId> sessions, Team team)
    {
        var matchInstance = BackEndMatchManager.GetInstance();
        List<SessionId> result = new List<SessionId>();
        if (sessions == null) return result;

        foreach (SessionId session in sessions)
        {
            if (matchInstance.ConvertTeamNumberToEnum(matchInstance.GetTeamInfo(session)) == team) result.Add(session);
        }
        return result;
    }

    // 팀 인원이 이름 칸보다 적으면 남는 칸은 비운다
    private void SetUserNames(TMP_Text[] nameTexts, List<SessionId> sessions)
    {
        for (int i = 0; i < nameTexts.Length; i++)
        {
            bool hasUser = sessions != null && i < sessions.Count;
            nameTexts[i].text = hasUser ? BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessions[i]) : "";
        }
    }

    public void LoadEff()
    {
        Logger.Log("LoadEff 실행");
        if (!showBorderEffect) return;
        eff1.SetActive(true);
        eff2.SetActive(true);

        // EFF 카메라
        //EFFCamera = GetComponent<Camera>();   // 다른 씬에서 실행하면 null
        // 차안
        if (EFFCamera == null)
        {
            // "MyCamera"라는 태그를 가진 GameObject에서 Camera 컴포넌트를 찾음
            GameObject cameraGameObject = GameObject.FindGameObjectWithTag("EffCamera");
            if (cameraGameObject != null)
            {
                EFFCamera = GetComponent<Camera>();
            }
            else
            {
                Debug.LogError("카메라를 찾을 수 없습니다.");
            }
        }

        // Field of View 값을 변경
        //Team playerTeam = Gamemanager.Inst.currentPlayer.myTeam;      // 플레이어의 팀 정보 가져오기
        //Team winningTeam = Gamemanager.Inst.VictoryTeam;                  // 승리팀 정보 가져오기


        var sessionId = BackEndMatchManager.GetInstance().GetMySessionId();
        var team = BackEndMatchManager.GetInstance().GetTeamInfo(sessionId);
        Team playerTeam = BackEndMatchManager.GetInstance().ConvertTeamNumberToEnum(team);
        Team winningTeam = Gamemanager.Inst.VictoryTeam;                   // 승리팀 정보 가져오기


        // 승리
        if (winningTeam == playerTeam)
        {

            // 승리
            if (winningTeam == playerTeam)
            {
                EFFCamera.fieldOfView = _winFOV;
            }
            // 무승부
            else if (winningTeam == Team.NotSetting)
            {
                EFFCamera.fieldOfView = _winFOV;
            }
            // 패배
            else
            {
                EFFCamera.fieldOfView = _loseFOV;
            }
        }
    }

    private void CanvasGroupOn(CanvasGroup cg)
    {
        cg.alpha = 1;
        cg.interactable = true;
        cg.blocksRaycasts = true;
    }
    private void CanvasGroupOff(CanvasGroup cg)
    {
        cg.alpha = 0;
        cg.interactable = false;
        cg.blocksRaycasts = false;
    }

    //myHitScanner.Team FindPlayerTeam()
    //{
    //    // 플레이어의 팀 정보 가져오기
    //    foreach (var player in Gamemanager.Inst.GetTeam(HitScanner.Team.RedTeam).Values)
    //    {
    //        if (player.gameObject == Gamemanager.Inst.currentPlayer.gameObject)
    //        {
    //            return myHitScanner.Team.RedTeam;
    //        }
    //    }
    //    return myHitScanner.Team.BlueTeam;
    //}

}
