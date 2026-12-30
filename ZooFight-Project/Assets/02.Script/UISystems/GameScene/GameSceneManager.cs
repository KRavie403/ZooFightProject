using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Protocol;
using BackEnd.Tcp;
using BackEnd;
using Cysharp.Threading.Tasks;
using UnityEngine.EventSystems;
using System;

public class GameSceneManager : MonoBehaviour
{
    static private GameSceneManager instance;

    public int curUser = 0;

    private SessionId index = 0;
    private string nickName = string.Empty;
    private int modelNum = 0;
    private int characterNum = 0;
    private bool isMe = false;
    private bool _isGameStart = false;


    // UI
    //public GameObject[] overlayImage;
    public GameObject matchingImage;
    public Image[] characterImages = new Image[6];                      // 캐릭터 프로필 이미지
    public Sprite[] modelImages = new Sprite[6];                           // 모델 이미지
    public Image[] characterStatImages = new Image[2];                // 게임 시작 후 상태 프로필 이미지
    public TMP_Text[] nameObjects = new TMP_Text[6];                // 유저 닉네임 텍스트
    public GameObject[] characterStats = new GameObject[2];     // 캐릭터 상태 
    public Image[] characterStatHpImages = new Image[2];           // 상태 창의 체력 바
    public Image[] characterStatSpImages = new Image[2];           // 상태 창의 스태미나 바
    public Image[] characterStatItemImages = new Image[2];         // 상태 창의 아이템 칸
    const string StatItemBackgroundName = "SkillBackgroundImage";  // 아이템 칸의 남색 바탕 (상태 창마다 아이템 칸과 나란히 있다)
    static readonly Color itemGaugeColor = new Color(0.42f, 0.5f, 0.86f, 1.0f);
    readonly Image[] statItemGauges = new Image[2];
    [SerializeField] private ItemInfo[] itemInfos;                      // 아이템 아이콘 (에셋 이름 = ItemCode 이름)
    public GameObject minimapUI;                                                // 미니맵

    //public GameObject hpObject;
    public GameObject startCountObject;
    public GameObject gameTimerObject;
    public GameObject gameResultObject;
    public GameObject gameResultBlur;
    public GameObject reconnectBoardObject;

    private ResultIntro resultIntro;

    //[SerializeField] private Sprite[] _textSprite = new Sprite[2];
    [SerializeField] private int _character = 0;         // 유저 캐릭터 종류

    private readonly Dictionary<ItemCode, Sprite> itemIcons = new Dictionary<ItemCode, Sprite>();
    private StartCountUI startCountUI;
    private TMP_Text gameTimerText;
    private TMP_Text reconnectBoardText;
    const string HostOfflineMsg = "호스트와의 연결이 끊어졌습니다.\n연결 대기중";
    const string DisconnectMsg = "서버와의 연결이 끊어졌습니다.\n메인 메뉴로 돌아갑니다.";
    const string PlayerReconnectMsg = "{0} 플레이어 재접속중...";
    const string PlayerExitMsg = "{0}님이 나갔습니다";


    private void Awake()
    {
        if (instance != null)
        {
            Destroy(instance);
        }
        instance = this;

        if (matchingImage == null)
        {
            matchingImage = GameObject.Find("MatchingImages");
        }
        if (minimapUI == null)
        {
            minimapUI = GameObject.Find("MinimapUI");
        }
        if (characterStats[0] == null)
        {
            characterStats[0] = GameObject.Find("User0Stat");
        }
        if (characterStats[1] == null)
        {
            characterStats[1] = GameObject.Find("User1Stat");
        }

        foreach (ItemInfo info in itemInfos)
        {
            // ItemCode에 없는 아이템(아직 구현되지 않은 아이템)의 아이콘은 쓰지 않는다
            if (info != null && Enum.TryParse(info.name, out ItemCode code)) itemIcons[code] = info.icon;
        }

        gameTimerText = gameTimerObject.GetComponentInChildren<TMP_Text>();
        gameTimerObject.SetActive(true);
        startCountUI = gameObject.AddComponent<StartCountUI>();
        startCountUI.Init(startCountObject, gameTimerObject, characterStats[0].transform.parent.gameObject);
        reconnectBoardText = reconnectBoardObject.GetComponentInChildren<TMP_Text>();
        gameObject.AddComponent<TeamLeaveUI>();

        Logger.Log($"인게임 UI 설정 완료");

        //GetUser(curUser);
    }

    public static GameSceneManager GetInstance()
    {
        if (instance == null)
        {
            Logger.LogError("GameSceneManager 인스턴스가 존재하지 않습니다.");
            return null;
        }

        return instance;
    }

    private void Start()
    {
        ToggleImagesAsync().Forget();

    }

    public void GetUser(int curUser, int modelNum)
    {
        Logger.Log($"GetUser");
        // 유저 번호 불러오기
        //UpdateCharacterUI(curUser);
        // 유저 모델 번호 불러오기
        _character = modelNum;
    }

    // 매칭 화면의 이름. 한 줄로 크게 보여 주고, 길면 카드 안에 들어가게 줄인 뒤 그래도 넘치면 말줄임표로 자른다
    const float ProfileNameSize = 48.0f;
    const float ProfileNameMinSize = 28.0f;
    const float ProfileNameWidth = 230.0f;

    static void FitProfileName(TMP_Text nameText)
    {
        nameText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ProfileNameWidth);
        nameText.enableWordWrapping = false;
        nameText.overflowMode = TextOverflowModes.Ellipsis;
        nameText.fontSizeMin = ProfileNameMinSize;
        nameText.fontSizeMax = ProfileNameSize;
        nameText.enableAutoSizing = true;
    }

    public void SetPlayerProfile(int playerNum, string nickName, int modelNum)
    {
        nameObjects[playerNum - 1].text = nickName;
        FitProfileName(nameObjects[playerNum - 1]);

        int spriteIndex = (playerNum % 2 == 0) ? modelNum + 3 : modelNum;
        characterImages[playerNum - 1].sprite = modelImages[spriteIndex];
        
        Logger.Log($"!!playerNum: {playerNum} name: {nickName} modelNum: {modelNum} cI: {playerNum-1} spIndex: {spriteIndex}");
    }


    /// <summary>
    /// 상태 창에 같은 팀 수행자들(최대 상태 창 수만큼)의 캐릭터를 순서대로 보여 주고, 남는 창은 숨긴다
    /// 수행자 화면은 내 캐릭터가 첫 번째, 지시자 화면은 캐릭터가 없는 자신을 빼고 보여 준다. 미니맵은 모두 쓴다
    /// </summary>
    public void SetTeamStatUI(List<int> performerModelNums)
    {
        if (minimapUI != null) minimapUI.SetActive(true);
        for (int i = 0; i < characterStats.Length; i++)
        {
            if (characterStats[i] == null) continue;
            bool show = performerModelNums != null && i < performerModelNums.Count;
            characterStats[i].SetActive(show);
            if (show && i < characterStatImages.Length && characterStatImages[i] != null)
            {
                int model = performerModelNums[i];
                if (model >= 0 && model < modelImages.Length)
                {
                    characterStatImages[i].sprite = modelImages[model];
                }
            }
        }
    }

    /// <summary>
    /// 결과 창에 넣을 플레이어의 초상화. 모르는 이름이면 null을 반환한다
    /// </summary>
    public Sprite GetPortrait(string playerName)
    {
        for (int i = 0; i < nameObjects.Length; i++)
        {
            if (nameObjects[i] == null || nameObjects[i].text != playerName) continue;
            // 매칭 화면은 팀마다 바라보는 쪽이 다른 그림을 쓴다. 결과 창은 한쪽 그림으로 맞춘다
            int index = System.Array.IndexOf(modelImages, characterImages[i].sprite);
            return index < 0 ? characterImages[i].sprite : modelImages[index % (modelImages.Length / 2)];
        }
        return null;
    }

    /// <summary>
    /// 상태 창의 체력 바를 남은 체력 비율(0~1)만큼 채운다
    /// </summary>
    public void SetStatHp(int statIndex, float ratio)
    {
        if (statIndex < 0 || statIndex >= characterStatHpImages.Length) return;
        if (characterStatHpImages[statIndex] != null) characterStatHpImages[statIndex].fillAmount = ratio;
    }

    /// <summary>
    /// 상태 창의 스태미나 바를 남은 스태미나 비율(0~1)만큼 채운다
    /// </summary>
    public void SetStatSp(int statIndex, float ratio)
    {
        if (statIndex < 0 || statIndex >= characterStatSpImages.Length) return;
        if (characterStatSpImages[statIndex] != null) characterStatSpImages[statIndex].fillAmount = ratio;
    }

    /// <summary>
    /// 상태 창의 아이템 칸에 아이템 아이콘을 보여 준다. 아이템이 없으면(null) 다음 아이템까지의 진행(0~1)을 보여 준다
    /// </summary>
    public void SetStatItem(int statIndex, ItemCode? itemCode, float chargeRatio)
    {
        if (statIndex < 0 || statIndex >= characterStatItemImages.Length) return;
        Image slot = characterStatItemImages[statIndex];
        if (slot == null) return;

        Sprite icon = null;
        if (itemCode.HasValue) itemIcons.TryGetValue(itemCode.Value, out icon);
        slot.sprite = icon;
        slot.enabled = icon != null;

        // 빈 칸에는 다음 아이템까지의 진행을 채워 보여 준다
        Image gauge = GetItemGauge(statIndex, slot);
        if (gauge == null) return;
        gauge.enabled = icon == null;
        gauge.fillAmount = chargeRatio;
    }

    // 아이템 칸의 남색 바탕 위, 아이콘 아래에 채움 이미지를 만든다 (상태 창마다 처음 한 번)
    Image GetItemGauge(int statIndex, Image slot)
    {
        if (statItemGauges[statIndex] != null) return statItemGauges[statIndex];
        Transform background = slot.transform.parent.Find(StatItemBackgroundName);
        if (background == null) return null;

        Image gauge = new GameObject("ItemGauge", typeof(RectTransform)).AddComponent<Image>();
        gauge.transform.SetParent(background, false);
        gauge.gameObject.layer = background.gameObject.layer;
        gauge.rectTransform.anchorMin = Vector2.zero;
        gauge.rectTransform.anchorMax = Vector2.one;
        gauge.rectTransform.sizeDelta = Vector2.zero;
        // 스프라이트가 없으면 채우기가 동작하지 않는다
        Texture2D white = Texture2D.whiteTexture;
        gauge.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f));
        gauge.color = itemGaugeColor;
        gauge.raycastTarget = false;
        gauge.type = Image.Type.Filled;
        gauge.fillMethod = Image.FillMethod.Vertical;
        gauge.fillOrigin = (int)Image.OriginVertical.Bottom;
        statItemGauges[statIndex] = gauge;
        return gauge;
    }

    // 매칭 대기가 끝난 뒤 맵 생성을 더 기다리는 최대 시간(초). 맵을 불러오지 못해도 게임이 멈추지 않게 한다
    const float MapReadyTimeout = 20.0f;

    /// <summary>
    /// 이 클라이언트의 맵 블록이 모두 생성될 때까지 기다린다 (이미 끝났으면 바로 돌아온다)
    /// </summary>
    private async UniTask WaitMapReadyAsync(System.Threading.CancellationToken token)
    {
        float startTime = Time.realtimeSinceStartup;
        while (BlockManager.instance != null && !BlockManager.instance.IsMapReady)
        {
            if (Time.realtimeSinceStartup - startTime >= MapReadyTimeout)
            {
                Logger.LogWarning($"맵 생성이 {MapReadyTimeout}초 안에 끝나지 않아 기다리지 않고 진행함");
                return;
            }
            await UniTask.Yield(token);
        }
    }

    private async UniTask ToggleImagesAsync()
    {
        if (BackEndMatchManager.GetInstance().IsOfflineMode)
        {
            StartOfflineGameImmediately();
            return;
        }

        matchingImage.SetActive(true);

        // 기다리는 동안 씬을 나가면 여기서 끝낸다
        System.Threading.CancellationToken token = this.GetCancellationTokenOnDestroy();
        await UniTask.Delay(TimeSpan.FromSeconds(10), DelayType.Realtime, cancellationToken: token);
        // 블록이 다 생기기 전에 시작 카운트가 돌지 않게 한다
        await WaitMapReadyAsync(token);

        matchingImage.SetActive(false);

        if (BackEndMatchManager.GetInstance().IsHost())
        {
            Logger.Log("host 뭐가 문제지");
            StartCoroutine(WorldManager.Inst.StartCount());
        }
    }

    // 개발용 싱글 테스트: 매칭 대기 이미지(10초)와 시작 카운트다운(10초)을 건너뛴다
    // WorldManager.StartCount의 마지막 단계(카운트 0, 게임 시작 메시지, 타이머)만 같은 순서로 보낸다
    private void StartOfflineGameImmediately()
    {
        matchingImage.SetActive(false);

        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        match.SendDataToInGame<StartCountMessage>(new StartCountMessage(0));
        match.SendDataToInGame<GameStartMessage>(new GameStartMessage());
        StartCoroutine(WorldManager.Inst.GameTimer());
    }

    /// <summary>
    /// 카운트 메시지(9~0)를 받으면 숫자를, isEnable이 false면(게임 시작, 재접속) 시작 화면을 보여 준다.
    /// 호스트는 0을 보내고 1초 뒤에 게임을 시작하므로 받은 수에 1을 더해, 움직일 수 있게 되는 순간에 "시작!"이 나오게 한다
    /// </summary>
    public void SetStartCount(int time, bool isEnable = true)
    {
        Logger.Log($"시작하는 시간까지: {time}초");
        if (!isEnable)
        {
            startCountUI.ShowStart();
            return;
        }

        if (time == 0) ClientInputManager.Inst.SetisSessionStart(true);
        startCountUI.ShowCount(time + 1);
    }

    public void SetGameTimer(float time, bool isEnable = true)
    {
                
        Logger.Log($"남은 시간: {time}초");
        gameTimerObject.SetActive(isEnable);

        if (!isEnable) return;

        int minutes = Mathf.FloorToInt(time / 60);
        int seconds = Mathf.FloorToInt(time % 60);

        // 0초일 경우 강제로 0 처리
        if(Mathf.Approximately(time, 12f))
        {
            AudioManager.Inst.PlayBackgroundMusic("Hurry-Up");
        }
        if (Mathf.Approximately(time, 0f) || time <= 0f)
        {
            minutes = 0;
            seconds = 0;
            gameTimerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);

            int result = 3;     // draw = 3

            GameTimeOverMessage gameTimeOverMessage = new GameTimeOverMessage(result);
            BackEndMatchManager.GetInstance().SendDataToInGame<GameTimeOverMessage>(gameTimeOverMessage);

        }
        else if (time == 3)
        {
            // 촉박한 BGM 처리
            // AudioManager.Inst.PlayBasicEffect(0);
            gameTimerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
        }
        else
        {
            gameTimerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);

        }
    }

    public void SetHostWaitBoard()
    {
        reconnectBoardText.text = HostOfflineMsg;
        reconnectBoardObject.SetActive(true);
        // 5초 후 재접속 메시지 닫음
        ReconnectBoardClose().Forget();
    }

    /// <summary>
    /// 내 연결이 끊겼음을 알린다. 곧 메인 메뉴로 나가므로 닫지 않는다
    /// </summary>
    public void SetDisconnectBoard()
    {
        reconnectBoardText.text = DisconnectMsg;
        reconnectBoardObject.SetActive(true);
    }

    public void ShowResultBase()
    {
        Logger.Log("playerTeam: ShowResultBase 실행");
        gameResultObject.SetActive(true);

        // 결과 화면은 ESC로만 나간다. 열려 있던 메뉴를 닫고 마우스를 숨긴다
        MenuUI.CloseForResult();
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        // 순위 패널이 바로 나오지 않고 탈출구와 내 캐릭터를 먼저 보여 준다
        if (resultIntro == null) resultIntro = gameObject.AddComponent<ResultIntro>();
        resultIntro.Play(gameResultObject, gameResultBlur);
    }

    /// <summary>
    /// 결과 연출 중이면 순위 패널까지 건너뛰고 true를 반환한다
    /// </summary>
    public bool SkipResultIntro()
    {
        return resultIntro != null && resultIntro.Skip();
    }

    private void OnDestroy()
    {
        // 결과 화면에서 숨긴 마우스를 메인 메뉴에서 다시 쓸 수 있게 한다
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void SetExitBoard(string playerName)
    {
        reconnectBoardObject.SetActive(true);
        reconnectBoardText.text = string.Format(PlayerExitMsg, playerName);
    }

    public void SetReconnectBoard(string playerName)
    {
        reconnectBoardText.text = string.Format(PlayerReconnectMsg, playerName);
        // 5초 후 재접속 메시지 닫음
        ReconnectBoardClose().Forget();
    }

    private async UniTaskVoid ReconnectBoardClose()
    {
        await UniTask.Delay(5000); // 5초 대기
        reconnectBoardObject.SetActive(false);
    }
}