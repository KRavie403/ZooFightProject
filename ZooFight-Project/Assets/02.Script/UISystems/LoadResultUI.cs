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

    // 이름 줄에 플레이한 캐릭터 얼굴과 역할(지시자, 수행자)을 함께 보여 줄지
    [SerializeField] private bool showPortrait = true;
    [SerializeField] private bool showRole = true;

    // 승패 그림(WIN, LOSE, DRAW)의 높이
    const float titleHeight = 230.0f;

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

        // 그림마다 비율이 다르므로 칸에 맞춰 늘리지 않고 원래 비율로 그린다
        text.preserveAspect = true;
        text.rectTransform.sizeDelta = new Vector2(text.rectTransform.sizeDelta.x, titleHeight);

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
            SetUserNames(t1UserName, t1Img, GetTeamSessions(matchGameResult.m_draws, Team.BlueTeam));
            SetUserNames(t2UserName, t2Img, GetTeamSessions(matchGameResult.m_draws, Team.RedTeam));
        }
        else
        {
            SetUserNames(t1UserName, t1Img, matchGameResult.m_winners);
            SetUserNames(t2UserName, t2Img, matchGameResult.m_losers);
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
    private void SetUserNames(TMP_Text[] nameTexts, Image[] rows, List<SessionId> sessions)
    {
        for (int i = 0; i < nameTexts.Length; i++)
        {
            bool hasUser = sessions != null && i < sessions.Count;
            nameTexts[i].text = hasUser ? BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessions[i]) : "";
            if (hasUser)
            {
                StyleRow(rows[i], nameTexts[i], sessions[i]);
            }
            else
            {
                Color color = rows[i].color;
                color.a = emptyRowAlpha;
                rows[i].color = color;
            }
        }
    }

    #region 이름 줄
    static readonly Color myColor = new Color32(255, 208, 92, 255);
    static readonly Color performerColor = new Color32(255, 255, 255, 40);
    static readonly Color commanderColor = new Color32(255, 255, 255, 225);
    static readonly Color commanderTextColor = new Color32(28, 34, 58, 255);
    const float emptyRowAlpha = 0.35f;
    const float portraitSize = 104.0f;
    const string commanderBadgePath = "Commander/CommanderBadge";
    const float commanderBadgeSize = 42.0f;
    static readonly Vector2 commanderBadgePosition = new Vector2(113.0f, 19.0f);
    const float nameLeft = 36.0f;
    const float nameLeftWithPortrait = 148.0f;
    const float nameWidth = 340.0f;

    // 이름을 왼쪽에 맞추고 얼굴과 역할을 붙인다. 내 줄은 이름과 왼쪽 띠를 노란색으로 표시한다
    void StyleRow(Image row, TMP_Text nameText, SessionId session)
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        bool isMe = session == match.GetMySessionId();
        bool isCommander = match.IsCommander(session);

        float left = showPortrait ? nameLeftWithPortrait : nameLeft;
        nameText.alignment = TextAlignmentOptions.Left;
        nameText.rectTransform.sizeDelta = new Vector2(nameWidth, nameText.rectTransform.sizeDelta.y);
        nameText.rectTransform.anchoredPosition = new Vector2(left + nameWidth * nameText.rectTransform.pivot.x, 0.0f);

        if (isMe)
        {
            nameText.color = myColor;
            Image mark = CreateImage("MyMark", row.transform);
            mark.color = myColor;
            RectTransform rect = mark.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.up;
            rect.pivot = new Vector2(0.0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(8.0f, 0.0f);
        }
        // 지시자는 캐릭터 없이 플레이하지만, 매칭 전에 고른 캐릭터를 보여 주고 확성기를 붙여 구분한다
        if (showPortrait)
        {
            AddPortrait(row.transform, nameText.text);
            if (isCommander) AddCommanderBadge(row.transform);
        }
        // 역할을 나누지 않은 경기(싱글 테스트 등)에는 역할을 적지 않는다
        if (showRole && match.HasCommander()) AddRole(row.transform, isCommander);
    }

    void AddPortrait(Transform row, string playerName)
    {
        Sprite portrait = GameSceneManager.GetInstance().GetPortrait(playerName);
        if (portrait == null) return;
        // 얼굴은 줄 바닥에 세우고, 줄 밖으로 나간 부분은 잘라 낸다
        RectTransform window = new GameObject("PortraitWindow", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        window.SetParent(row, false);
        Stretch(window);
        Image image = CreateImage("Portrait", window);
        image.sprite = portrait;
        image.preserveAspect = true;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(18.0f, -26.0f);
        rect.sizeDelta = Vector2.one * portraitSize;
    }

    // 눈을 가리지 않게 입 높이에 확성기를 붙인다. 이름은 확성기 자리만큼 띄워 둔다(nameLeftWithPortrait)
    void AddCommanderBadge(Transform row)
    {
        Sprite sprite = Resources.Load<Sprite>(commanderBadgePath);
        if (sprite == null) return;
        Image badge = CreateImage("CommanderBadge", row);
        badge.sprite = sprite;
        badge.preserveAspect = true;
        RectTransform rect = badge.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.one * 0.5f;
        rect.anchoredPosition = commanderBadgePosition;
        rect.sizeDelta = Vector2.one * commanderBadgeSize;
    }

    void AddRole(Transform row, bool isCommander)
    {
        Image chip = CreateImage("Role", row);
        UIShapes.SetRounded(chip, 10, isCommander ? commanderColor : performerColor);
        RectTransform rect = chip.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1.0f, 0.5f);
        rect.anchoredPosition = new Vector2(-24.0f, 0.0f);
        rect.sizeDelta = new Vector2(112.0f, 42.0f);

        // 이름 글자를 복제한다. 켜질 때 크기와 색을 되돌리는 StyledText는 뺀다
        TMP_Text label = Instantiate(t1UserName[0], chip.transform);
        if (label.TryGetComponent(out StyledText style)) DestroyImmediate(style);
        Stretch(label.rectTransform);
        label.text = isCommander ? "지시자" : "수행자";
        label.fontSize = 26.0f;
        label.color = isCommander ? commanderTextColor : Color.white;
        label.alignment = TextAlignmentOptions.Center;
    }

    static Image CreateImage(string objectName, Transform parent)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }
    #endregion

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
