using BackEnd.Tcp;
using Protocol;
using DataScripts;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using TMPro;
using BackEnd;

public class WorldManager : MonoBehaviour
{
    static public WorldManager Inst;

    public PlayerController player;


    const int START_COUNT = 10;
    const int GAME_TIMER = 90;    //1200

    private SessionId myPlayerIndex = SessionId.None;

    #region 플레이어
    public GameObject playerPool;
    public GameObject[] playerPrefeb;
    public int numOfPlayer = 0;
    //public GameObject particle;               // (수정)
    private const int MAXPLAYER = 6;
    public int alivePlayer { get; set; }
    //private Dictionary<SessionId, PlayerController> players;
    private Dictionary<SessionId, Player> players;  // (수정필요)
    private Dictionary<int, string> playersList;
    private Dictionary<int, int> playersModelNum;
    // 세션별로 실제 생성한 캐릭터 모델 번호. 상대가 보낸 모델 번호와 다르면 캐릭터를 교체한다
    private Dictionary<SessionId, int> spawnedModelNum;
    private int myModelNum = 0;
    // 캐릭터를 대신 생성할 기본 모델 번호 (playerPrefeb[0], BasicPlayer)
    private const int fallbackModelNum = 0;
    private Dictionary<SessionId, int> playerSessionId;
    private HashSet<SessionId> commanderSessions;
    private List<SessionId> statSessions = new List<SessionId>();     // 상태 창에 보여 주는 세션 (창 순서)
    public GameObject startPointObject;
    private List<Vector4> statringPoints;
    #endregion

    #region 결과값
    private List<int> escapeRecord;
    private int result = 0;         // 0: None, 1: Win, 2: Lose, 3: Draw
    private int winnerTeam;     // 0: Red, 1: Blue
    private int endTime;

    private Stack<SessionId> gameRecord;
    public delegate void PlayerDie(SessionId index);
    public PlayerDie dieEvent;

    #endregion

    void Awake()
    {
        Inst = this;
    }
    void Start()
    {
        InitializeGame();
        var matchInstance = BackEndMatchManager.GetInstance();
        if (matchInstance == null)
        {
            return;
        }
        if (matchInstance.isReconnectProcess)
        {
            GameSceneManager.GetInstance().SetStartCount(0, false);
            //GameSceneManager.GetInstance().SetReconnectBoard(BackEndServerManager.GetInstance().myNickName);
        }
    }

    /*
	 * 플레이어 설정
	 * 게임 상태 함수 설정
	 */
    public bool InitializeGame()
    {
        if (!playerPool)
        {
            Debug.Log("Player Pool Not Exist!");
            return false;
        }
        Debug.Log("게임 초기화 진행");
        gameRecord = new Stack<SessionId>();
        Gamemanager.OnGameOver += OnGameOver;
        Gamemanager.OnGameResult += OnGameResult;
        myPlayerIndex = SessionId.None;
        Gamemanager.Inst.IsGameEnd = false;
        Gamemanager.Inst.IsGameEndSent = false;
        isMatchEndRequested = false;
        //Gamemanager.Inst.IsGameStart = true;
        SetPlayerAttribute();
        OnGameStart();
        return true;
    }

    public void SetPlayerAttribute()
    {
        // 시작점
        statringPoints = new List<Vector4>();

        int num = startPointObject.transform.childCount;
        for (int i = 0; i < num; ++i)
        {
            var child = startPointObject.transform.GetChild(i);
            Vector4 point = child.transform.position;
            point.w = child.transform.rotation.eulerAngles.y;
            statringPoints.Add(point);
        }

        //dieEvent += PlayerDieEvent;
    }

    private void PlayerEndEvent(SessionId index) // 캐릭터 죽음 이벤트를 종료 이벤트로 바꿔야하나? <<
    {
        alivePlayer -= 1;
        //players[index].gameObject.SetActive(false);

        //파티클
        //var expObject = Instantiate(particle, players[index].GetPosition(), Quaternion.identity);
        //Destroy(expObject, 5);

        //InGameUiManager.GetInstance().SetScoreBoard(alivePlayer);
        gameRecord.Push(index);

        //Debug.Log(string.Format("Player Die : " + players[index].GetNickName()));

        // 호스트가 아니면 바로 리턴
        if (!BackEndMatchManager.GetInstance().IsHost())
        {
            return;
        }

        if (BackEndMatchManager.GetInstance().nowModeType == MatchModeType.TeamOnTeam)
        {
            //if (alivePlayer == 2)
            //{
            //    int remainTeamNumber = -1;
            //    SessionId remainSession = SessionId.None;
            //    foreach (var player in players)
            //    {
            //        if (player.Value.GetIsLive() == false)
            //        {
            //            continue;
            //        }
            //        if (remainTeamNumber == -1)
            //        {
            //            remainTeamNumber = BackEndMatchManager.GetInstance().GetTeamInfo(player.Key);
            //            remainSession = player.Key;
            //        }
            //        else if (remainTeamNumber == BackEndMatchManager.GetInstance().GetTeamInfo(player.Key))
            //        {
            //            //남은 플레이어들이 같은편이면 그대로 게임종료 메시지를 보냄
            //            gameRecord.Push(remainSession);
            //            gameRecord.Push(player.Key);
            //            SendGameEndOrder();
            //            return;
            //        }
            //    }
            //}
        }
        // 1명 이하로 플레이어가 남으면 바로 종료 체크
        if (alivePlayer <= 1)
        {
            SendGameEndOrder();
        }
    }

    /// <summary>
    /// 게임 종료 조건
    ///  1) 팀 블록이 먼저 탈출한 경우
    ///  2) 탈출구에 더 가까운 경우
    /// </summary>
    /// 
    private void OnEnable()
    {
        VictoryDecision.OnGameVictory += HandleGameVictory;
    }

    private void OnDisable()
    {
        VictoryDecision.OnGameVictory -= HandleGameVictory;
    }

    private void HandleGameVictory(Team winnerTeam)
    {
        Logger.Log($"게임 승리 팀: {winnerTeam}");

        // 서버에 게임 종료 전송
        SendGameEndOrder();
    }

    private void SendGameEndOrder()
    {
        // 게임 종료 메시지는 호스트만 보낸다. 비호스트는 호스트의 GameEnd를 받아 종료한다
        if (BackEndMatchManager.GetInstance().IsHost() == false) return;
        if (Gamemanager.Inst.IsGameEndSent) return;
        Gamemanager.Inst.IsGameEndSent = true;

        // 게임 종료 전환 메시지는 호스트에서만 보냄
        Logger.Log("Make GameResult & Send Game End Order");
        List<SessionId> sessions = BackEndMatchManager.GetInstance().sessionIdList;

        Logger.Log($"!!GameResult: {result}");

        foreach (SessionId session in sessions)
        {
            //if(BackEndMatchManager.GetInstance().GetTeamInfo(session) ==)
            gameRecord.Push(session);
        }
        GameEndMessage message = new GameEndMessage(gameRecord);
        // 호스트가 판정한 승리 팀을 함께 보낸다 (시간 종료면 NotSetting = 무승부)
        message.winnerTeam = (int)Gamemanager.Inst.VictoryTeam;

        //GameEndMessage message = new GameEndMessage(result, winnerTeam, endTime, seesionList);
        BackEndMatchManager.GetInstance().SendDataToInGame<GameEndMessage>(message);

    }

    public SessionId GetMyPlayerIndex()
    {
        return myPlayerIndex;
    }

    public void SetPlayerInfo()
    {
        Logger.Log("SetPlayerInfo");
        if (BackEndMatchManager.GetInstance().sessionIdList == null)
        {
            // 현재 세션ID 리스트가 존재하지 않으면, 0.5초 후 다시 실행
            Invoke("SetPlayerInfo", 0.5f);
            return;
        }
        Logger.Log("세션 리스트 존재");
        var gamers = BackEndMatchManager.GetInstance().sessionIdList;
        int size = gamers.Count;
        if (size <= 0)
        {
            Logger.Log("No Player Exist!");
            return;
        }
        if (size > MAXPLAYER)
        {
            Logger.Log("Player Pool Exceed!");
            return;
        }

        //players = new Dictionary<SessionId, PlayerController>();
        players = new Dictionary<SessionId, Player>();
        playersList = new Dictionary<int, string>();
        playersModelNum = new Dictionary<int, int>();
        spawnedModelNum = new Dictionary<SessionId, int>();
        playerSessionId = new Dictionary<SessionId, int>();
        commanderSessions = new HashSet<SessionId>();
        BackEndMatchManager.GetInstance().SetPlayerSessionList(gamers);

        int index = 0;
        int startPointIndex = 0;
        // 상대의 모델은 아직 모르므로 우선 내 모델로 생성하고, 상대가 보낸 PlayerModelIdMessage로 교체한다
        // 저장된 캐릭터가 아직 플레이할 수 없는 프리팹이면 기본 캐릭터로 생성하고, 상대에게도 기본 모델 번호를 보낸다
        int modelNum = GetPlayableModelNum(BackendGameData.Inst.UserGameData.character);
        myModelNum = modelNum;
        foreach (var sessionId in gamers)
        {
            var teamNumber = BackEndMatchManager.GetInstance().GetTeamInfo(sessionId);


            //임시
            var nick = BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId);
            Logger.Log($"!sessionId: {index} : {sessionId}");
            Logger.Log($"!index: {index}, teamNumber:  {teamNumber}, nickname: {nick}");
            Logger.Log($"!sessionId startingPoint: {statringPoints.Count}");

            if (index >= MAXPLAYER) break;

            // 지시자는 캐릭터 없이 위에서 내려다보는 시점으로 참여한다 (역할은 호스트가 RoleAssignMessage로 정해 보냈다)
            // 플레이어 번호(UI 순서)와 시작 위치 번호는 세션 순서를 그대로 쓰므로 지시자도 번호 하나를 차지한다
            if (BackEndMatchManager.GetInstance().IsCommander(sessionId))
            {
                commanderSessions.Add(sessionId);
                if (BackEndMatchManager.GetInstance().IsMySessionId(sessionId))
                {
                    myPlayerIndex = sessionId;
                }

                index++;
                playersList[index] = BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId);
                playerSessionId[sessionId] = index;
                playersModelNum[index] = modelNum;
                Logger.Log($"!!지시자 playerSessionId[{sessionId}]: index: {index} - nickname: {playersList[index]}");
                continue;
            }

            SpawnPlayer(sessionId, index, modelNum);

            index++;

            playersList[index] = BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId);
            playerSessionId[sessionId] = index;
            playersModelNum[index] = modelNum;
            spawnedModelNum[sessionId] = modelNum;
            Logger.Log($"!!playersModelNum[{index}] = {modelNum}");
            Logger.Log($"!!playerSessionId[{sessionId}]: index: {index} - nickname: {playersList[index]}");
        }

        // 프로필 UI는 우선 생성한 모델로 표시 (상대 모델은 메시지를 받으면 갱신)
        foreach (var pair in playerSessionId)
        {
            UpdatePlayerModelUI(pair.Value, playersModelNum[pair.Value]);
        }

        if (commanderSessions.Contains(myPlayerIndex))
        {
            // 내 캐릭터가 없으므로 위에서 내려다보는 카메라와 블록 지시 입력을 쓴다
            Commander.GetOrCreate().SetCommanderView(true);
        }
        else
        {
            // 내 모델 번호만 다른 클라이언트에 알린다
            SendMyModelId();
        }

        // 필요없으면 지우기
#region players 0,3/1,2,4,5 분리

        //foreach (var sessionId in gamers)
        //{
        //    Logger.Log($"!sessionId: {index} : {sessionId}");
        //    Logger.Log($"!sessionId startingPoint: {statringPoints.Count}");

        //    Logger.Log($"Current index: {index}");
        //    if (index >= MAXPLAYER) break;

        //    Logger.Log($"num: {index + 1} - modelId: {modelNum}");
        //    PlayerModelIdMessage msg = new PlayerModelIdMessage(sessionId, modelNum);
        //    Logger.Log("!!msg-modelId: " + msg.modelId);
        //    BackEndMatchManager.GetInstance().SendDataToInGame<PlayerModelIdMessage>(msg);

        //    if (index == 0 || index == 3)
        //    {
        //        index++;
        //        commanderSessions.Add(sessionId);
        //        players.Add(sessionId, null); // null로 저장
        //        playersList[index] = BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId);
        //        playerSessionId[sessionId] = index;
        //        Logger.Log($"playerSessionId[{sessionId}]: index: {index} - nickname: {playersList[index]}");
        //        continue;
        //    }

        //    GameObject player = Instantiate(playerPrefeb[modelNum], new Vector3(statringPoints[startPointIndex].x, statringPoints[startPointIndex].y, statringPoints[startPointIndex].z), Quaternion.identity, playerPool.transform);
        //    //players.Add(sessionId, player.GetComponent<PlayerController>());
        //    players.Add(sessionId, player.GetComponent<Player>());

        //    if (BackEndMatchManager.GetInstance().IsMySessionId(sessionId))
        //    {
        //        Logger.Log($"!IsMySessionId: {sessionId}");
        //        myPlayerIndex = sessionId;
        //        players[sessionId].Initialize(true, myPlayerIndex, BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId), statringPoints[startPointIndex].w);
        //    }
        //    else
        //    {
        //        Logger.Log($"!JustSessionId: {sessionId}");
        //        players[sessionId].Initialize(false, sessionId, BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId), statringPoints[startPointIndex].w);
        //    }

        //    index++;
        //    startPointIndex++;



        //    playersList[index] = BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId);
        //    playerSessionId[sessionId] = index;
        //    playersModelNum[index] = modelNum;
        //    Logger.Log($"playersModelNum[{index}] = {modelNum}");
        //    Logger.Log($"playerSessionId[{sessionId}]: index: {index} - nickname: {playersList[index]}");
        //}
#endregion // <<<<필요없으면 지우기

        Logger.Log("Num Of Current Player : " + size);

        // 스코어 보드 설정
        alivePlayer = size;
        //InGameUiManager.GetInstance().SetScoreBoard(alivePlayer);
    }

    public void OnGameStart()
    {
        if (BackEndMatchManager.GetInstance() == null)
        {
            // 카운트 다운 : 종료
            //InGameUiManager.GetInstance().SetStartCount(0, false);
            return;
        }
        if (BackEndMatchManager.GetInstance().IsHost())
        {
            Logger.Log("플레이어 세션정보 확인");

            if (BackEndMatchManager.GetInstance().IsSessionListNull())
            {
                Logger.Log("Player Index Not Exist!");
                // 호스트 기준 세션데이터가 없으면 게임을 바로 종료한다.
                List<SessionId> seesionList = BackEndMatchManager.GetInstance().sessionIdList;

                GameEndMessage gameEndMessage = new GameEndMessage(gameRecord);
                //GameEndMessage gameEndMessage = new GameEndMessage(result, winnerTeam, endTime, seesionList);
                BackEndMatchManager.GetInstance().SendDataToInGame<GameEndMessage>(gameEndMessage);
                return;
            }
        }
        SetPlayerInfo();
    }

#region 타이머 설정
    public IEnumerator StartCount()
    {
        StartCountMessage msg = new StartCountMessage(START_COUNT);

        // 카운트 다운
        for (int i = 0; i < START_COUNT + 1; ++i)
        {
            msg.time = START_COUNT - i;
            BackEndMatchManager.GetInstance().SendDataToInGame<StartCountMessage>(msg);
            yield return new WaitForSeconds(1); //1초 단위
        }

        // 게임 시작 메시지를 전송
        GameStartMessage gameStartMessage = new GameStartMessage();
        BackEndMatchManager.GetInstance().SendDataToInGame<GameStartMessage>(gameStartMessage);

        StartCoroutine(GameTimer());
    }

    public IEnumerator GameTimer()
    {

        GameTimerMessage msg = new GameTimerMessage(GAME_TIMER);

        // 카운트 다운
        for (int i = 0; i < GAME_TIMER + 1; ++i)
        {
            if (Gamemanager.Inst.IsGameEnd) yield break;

            msg.time = GAME_TIMER - i;
            endTime = GAME_TIMER - i;
            BackEndMatchManager.GetInstance().SendDataToInGame<GameTimerMessage>(msg);
            yield return new WaitForSeconds(1); //1초 단위
        }

        if (Gamemanager.Inst.IsGameEnd) yield break;

        // 시간 종료 메시지를 전송 (이전에는 GameStartMessage를 보내 게임이 끝나지 않았다)
        GameTimeOverMessage gameTimeOverMessage = new GameTimeOverMessage(0);
        BackEndMatchManager.GetInstance().SendDataToInGame<GameTimeOverMessage>(gameTimeOverMessage);
    }

#endregion


    public void PreInGame()
    {
        foreach (var player in players)
        {
            player.Value.SetMoveVector(Vector3.zero);
        }
    }

    public void OnGameOver()
    {
        Logger.Log("Game End");
        if (BackEndMatchManager.GetInstance() == null)
        {
            Logger.LogError("매치매니저가 null 입니다.");
            return;
        }
        BackEndMatchManager.GetInstance().MatchGameOver(gameRecord);
    }

    // 결과 업로드 요청 여부. 버튼을 여러 번 눌러도 MatchEnd는 한 번만 보낸다
    bool isMatchEndRequested = false;

    public void OnGameEnd()
    {
        if (isMatchEndRequested) return;
        isMatchEndRequested = true;

        Logger.Log("게임 종료 체크");
        BackEndMatchManager.GetInstance().MatchEnd();
    }

    public void OnGameResult()
    {
        Debug.Log("Game Result");

        BackEndMatchManager.GetInstance().LeaveInGameRoom();

        if (Gamemanager.GetInstance().IsLobbyScene())
        {
            Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.MatchLobby);
        }
    }

    public void OnRecieve(MatchRelayEventArgs args)
    {
        if (args.BinaryUserData == null)
        {
            Debug.LogWarning(string.Format("빈 데이터가 브로드캐스팅 되었습니다.\n{0} - {1}", args.From, args.ErrInfo));
            // 데이터가 없으면 그냥 리턴
            return;
        }
        Message msg = DataParser.ReadJsonData<Message>(args.BinaryUserData);
        BasicData bda = DataParser.ReadJsonData<BasicData>(args.BinaryUserData);
        if (msg == null)
        {
            return;
        }
        if (BackEndMatchManager.GetInstance().IsHost() != true && args.From.SessionId == myPlayerIndex)
        {
            return;
        }
        if (players == null)
        {
            Debug.LogError("Players 정보가 존재하지 않습니다.");
            return;
        }
        switch (msg.type)
        {
            case Protocol.Type.PlayerModelId:
                PlayerModelIdMessage modelIdMessage = DataParser.ReadJsonData<PlayerModelIdMessage>(args.BinaryUserData);
                // 자기 세션의 모델만 알릴 수 있다
                if (modelIdMessage.playerSession != args.From.SessionId) break;
                ProcessPlayerData(modelIdMessage);
                break;
            case Protocol.Type.StartCount:
                StartCountMessage startCount = DataParser.ReadJsonData<StartCountMessage>(args.BinaryUserData);
                Logger.Log("wait second : " + (startCount.time));
                GameSceneManager.GetInstance().SetStartCount(startCount.time);
                break;
            case Protocol.Type.GameTimer:
                GameTimerMessage gameTimer = DataParser.ReadJsonData<GameTimerMessage>(args.BinaryUserData);
                GameSceneManager.GetInstance().SetGameTimer(gameTimer.time);
                break;
            case Protocol.Type.GameTimeOver:
                GameTimeOverMessage gameTimeOver = DataParser.ReadJsonData<GameTimeOverMessage>(args.BinaryUserData);
                result = 3;
                Logger.Log("확인: 타임 오버");
                SendGameEndOrder();
                break;
            case Protocol.Type.GameStart:
                GameSceneManager.GetInstance().SetStartCount(0, false);
                Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.InGame);
                // 상대가 캐릭터를 생성하기 전에 보낸 모델 메시지는 버려지므로, 모두 생성을 마친 시작 시점에 한 번 더 보낸다
                SendMyModelId();
                break;
            case Protocol.Type.GameEnd:
                GameEndMessage endMessage = DataParser.ReadJsonData<GameEndMessage>(args.BinaryUserData);
                Logger.Log("확인: 게임 오버");
                // 결과 집계(TeamRecord) 전에 호스트가 정한 승리 팀으로 맞춘다
                Gamemanager.Inst.VictoryTeam = ToVictoryTeam(endMessage.winnerTeam);
                // 이 클라이언트에서 아직 골 판정이 나지 않았으면 승리 연출만 실행
                VictoryDecision.ApplyRemoteVictory(Gamemanager.Inst.VictoryTeam);
                SetGameRecord(endMessage.count, endMessage.sessionList);
                Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Over);
                break;

            case Protocol.Type.Key:
                KeyMessage keyMessage = DataParser.ReadJsonData<KeyMessage>(args.BinaryUserData);
                ProcessKeyEvent(args.From.SessionId, keyMessage);
                break;
            //case Protocol.Type.PlayerMove:
            //    PlayerMoveMessage moveMessage = DataParser.ReadJsonData<PlayerMoveMessage>(args.BinaryUserData);
            //    ProcessPlayerData(moveMessage);
            //    break;
            case Protocol.Type.PlayerAttack:
                PlayerAttackMessage attackMessage = DataParser.ReadJsonData<PlayerAttackMessage>(args.BinaryUserData);
                ProcessPlayerData(attackMessage);
                break;
            case Protocol.Type.PlayerDamaged:
                PlayerDamegedMessage damegedMessage = DataParser.ReadJsonData<PlayerDamegedMessage>(args.BinaryUserData);
                ProcessPlayerData(damegedMessage);
                break;
            case Protocol.Type.PlayerNoMove:
                PlayerNoMoveMessage noMoveMessage = DataParser.ReadJsonData<PlayerNoMoveMessage>(args.BinaryUserData);
                ProcessPlayerData(noMoveMessage);
                break;
            case Protocol.Type.GetItem:
                Logger.Log($"Item Test: 아이템 생성");
                GetItem getItem = DataParser.ReadJsonData<GetItem>(args.BinaryUserData);
                // 자기 세션의 아이템만 알릴 수 있다
                if (getItem.playerSession != args.From.SessionId) break;
                ProcessPlayerData(getItem);
                break;
            case Protocol.Type.ItemReady:
                Logger.Log($"Item Test: 아이템 준비");
                ItemReady itemReady = DataParser.ReadJsonData<ItemReady>(args.BinaryUserData);
                if (itemReady.playerSession != args.From.SessionId) break;
                ProcessPlayerData(itemReady);
                break;
            case Protocol.Type.ImmediateUseItem:
                Logger.Log($"Item Test: 아이템 사용");
                ImmediateUseItem immediateUseItem = DataParser.ReadJsonData<ImmediateUseItem>(args.BinaryUserData);
                if (immediateUseItem.playerSession != args.From.SessionId) break;
                ProcessPlayerData(immediateUseItem);
                break;
            case Protocol.Type.HammerImpact:
                HammerImpactMessage hammerImpactMessage = DataParser.ReadJsonData<HammerImpactMessage>(args.BinaryUserData);
                // 자기 세션의 망치만 알릴 수 있다
                if (hammerImpactMessage.playerSession != args.From.SessionId) break;
                ProcessPlayerData(hammerImpactMessage);
                break;
            case Protocol.Type.BlockOrder:
                BlockOrderMessage blockOrderMessage = DataParser.ReadJsonData<BlockOrderMessage>(args.BinaryUserData);
                // 자기 세션의 지시만 보낼 수 있다
                if (blockOrderMessage.playerSession != args.From.SessionId) break;
                ProcessPlayerData(blockOrderMessage);
                break;
            case Protocol.Type.PlayerDowned:
                PlayerDownedMessage downedMessage = DataParser.ReadJsonData<PlayerDownedMessage>(args.BinaryUserData);
                // 자기 세션의 쓰러짐만 알릴 수 있다
                if (downedMessage.playerSession != args.From.SessionId) break;
                ProcessPlayerData(downedMessage);
                break;
            case Protocol.Type.PlayerHp:
                PlayerHpMessage hpMessage = DataParser.ReadJsonData<PlayerHpMessage>(args.BinaryUserData);
                // 자기 세션의 체력만 알릴 수 있다
                if (hpMessage.playerSession != args.From.SessionId) break;
                ProcessPlayerData(hpMessage);
                break;
            //case DataScripts.Type.BlockData:
            //    BlockData blockDataMessage = DataParser.ReadJsonData<BlockData>(args.BinaryUserData);
            //    break;
            case Protocol.Type.GameSync:
                GameSyncMessage syncMessage = DataParser.ReadJsonData<GameSyncMessage>(args.BinaryUserData);
                ProcessSyncData(syncMessage);
                break;
            case Protocol.Type.BlockMove:
                BlockMoveMessage blockMoveMessage = DataParser.ReadJsonData<BlockMoveMessage>(args.BinaryUserData);
                ProcessBlockPosition(args.From.SessionId, blockMoveMessage.blockId,
                    new Vector3(blockMoveMessage.xPos, blockMoveMessage.yPos, blockMoveMessage.zPos), false);
                break;
            case Protocol.Type.BlockNoMove:
                BlockNoMove blockNoMoveMessage = DataParser.ReadJsonData<BlockNoMove>(args.BinaryUserData);
                ProcessBlockPosition(args.From.SessionId, blockNoMoveMessage.blockId,
                    new Vector3(blockNoMoveMessage.xPos, blockNoMoveMessage.yPos, blockNoMoveMessage.zPos), true);
                break;
            default:
                // 한 메시지를 Protocol.Type과 DataTypes 두 체계로 모두 해석하므로, 한쪽에는 항상 맞는 case가 없다. 로그를 남기지 않는다
                break;
        }
        switch (bda.type)
        {
            case DataScripts.DataTypes.CharacterData:
                CharacterData moveMessage = DataParser.ReadJsonData<CharacterData>(args.BinaryUserData);
                //ProcessPlayerData(moveMessage);
                break;
            case DataScripts.DataTypes.PlayerBasicData:
                C_MovementData data = DataParser.ReadJsonData<C_MovementData>(args.BinaryUserData);
                // 자기 세션의 이동만 알릴 수 있다 (PlayerController가 자기 세션 ID로 보낸다)
                if (data.playerId != args.From.SessionId) break;
                ProcessPlayerData(data);
                break;
            case DataScripts.DataTypes.ItemData:
                ItemData itemMessage = DataParser.ReadJsonData<ItemData>(args.BinaryUserData);
                player.curItems.ItemUse();
                break;
            case DataScripts.DataTypes.BlockData:
                DataScripts.BlockData blockMoveMessage = DataParser.ReadJsonData<DataScripts.BlockData>(args.BinaryUserData);
                break;
            default:
                // 위 Protocol.Type switch의 default와 같은 이유로 로그를 남기지 않는다
                return;
        }
        //switch (bda.type)
        //{
        //    case DataScripts.DataTypes.CharacterData:
        //        CharacterData moveMessage = DataParser.ReadJsonData<CharacterData>(args.BinaryUserData);
        //        ProcessPlayerData(moveMessage);
        //        break;
        //    case DataScripts.DataTypes.ItemData:
        //        break;
        //    case DataScripts.DataTypes.BlockData:
        //        break;
        //    default:
        //        Logger.Log("Unknown datascript type");
        //        return;
        //}
    }

    public void OnRecieveForLocal(KeyMessage keyMessage)
    {
        ProcessKeyEvent(myPlayerIndex, keyMessage);
    }

    public void OnRecieveForLocal(PlayerNoMoveMessage message)
    {
        ProcessPlayerData(message);
    }

    private void ProcessKeyEvent(SessionId index, KeyMessage keyMessage)
    {
        if (BackEndMatchManager.GetInstance().IsHost() == false)
        {
            //호스트만 수행
            return;
        }
        bool isMove = false;
        bool isAttack = false;
        bool isNoMove = false;

        int keyData = keyMessage.keyData;

        Vector3 moveVector = Vector3.zero;
        Vector3 attackPos = Vector3.zero;
        // 모르는 세션이면 처리하지 않는다 (index는 송신자 세션 args.From.SessionId)
        Player keyPlayer = GetPlayer(index);
        if (keyPlayer == null) return;
        Vector3 playerPos = keyPlayer.GetPosition();
        if ((keyData & KeyEventCode.MOVE) == KeyEventCode.MOVE)
        {
            moveVector = new Vector3(keyMessage.x, keyMessage.y, keyMessage.z);
            moveVector = Vector3.Normalize(moveVector);
            isMove = true;
        }
        //if ((keyData & KeyEventCode.ATTACK) == KeyEventCode.ATTACK)
        //{
        //    attackPos = new Vector3(keyMessage.x, keyMessage.y, keyMessage.z);
        //    players[index].Attack(attackPos);
        //    isAttack = true;
        //}

        if ((keyData & KeyEventCode.NO_MOVE) == KeyEventCode.NO_MOVE)
        {
            isNoMove = true;
        }

        if (isMove)
        {
            //players[index].SetMoveVector(moveVector);
            //PlayerMoveMessage msg = new PlayerMoveMessage(index, playerPos, moveVector);
            //BackEndMatchManager.GetInstance().SendDataToInGame<PlayerMoveMessage>(msg);
        }
        if (isNoMove)
        {
            //PlayerNoMoveMessage msg = new PlayerNoMoveMessage(index, playerPos);
            //BackEndMatchManager.GetInstance().SendDataToInGame<PlayerNoMoveMessage>(msg);
        }
        //if (isAttack)
        //{
        //    PlayerAttackMessage msg = new PlayerAttackMessage(index, attackPos);
        //    BackEndMatchManager.GetInstance().SendDataToInGame<PlayerAttackMessage>(msg);
        //}
    }

    private void ProcessPlayerData(C_MovementData data)
    {
        if (data.playerId == BackEndMatchManager.GetInstance().GetMySessionId())
            return;

        PlayerController controller = GetRemoteController(data.playerId);
        if (controller == null)
            return;

        controller.curNetPos = data.curPos;
        controller.curNetRot = data.curRot;

        controller.curNetAxis = new Vector2(
    data.curAxis.x,
    data.curAxis.z);

        // 이동 정보는 초당 수십 번 오므로 로그를 남기지 않는다 (에디터 프레임 저하 원인)

    }

    private void ProcessAttackKeyData(SessionId session, Vector3 pos)
    {
        //players[session].Attack(pos);
        PlayerAttackMessage msg = new PlayerAttackMessage(session, pos);
        BackEndMatchManager.GetInstance().SendDataToInGame<PlayerAttackMessage>(msg);
    }

    private void ProcessPlayerData(PlayerMoveMessage data)
    {
        if (BackEndMatchManager.GetInstance().IsHost() == true)
        {
            //호스트면 리턴
            return;
        }
        Vector3 moveVector = new Vector3(data.xDir, data.yDir, data.zDir);
        //moveVector가 같으면 방향 & 이동량 같으므로 적용 굳이 안함
        if (!moveVector.Equals(players[data.playerSession].moveVector))
        {
            players[data.playerSession].SetPosition(data.xPos, data.yPos, data.zPos);
            players[data.playerSession].SetMoveVector(moveVector);
        }
    }

    //private void ProcessPlayerData(CharacterData data)
    //{
    //    //if (BackEndMatchManager.GetInstance().IsHost() == true)
    //    //{
    //    //    //호스트면 리턴
    //    //    return;
    //    //}
    //    //Vector3 moveVector = new Vector3(data.xDir, data.yDir, data.zDir);
    //    ////moveVector가 같으면 방향 & 이동량 같으므로 적용 굳이 안함
    //    //if (!moveVector.Equals(players[data.playerSession].moveVector))
    //    //{
    //    //    players[data.playerSession].SetPosition(data.xPos, data.yPos, data.zPos);
    //    //    players[data.playerSession].SetMoveVector(moveVector);
    //    //}
    //}
    private void ProcessPlayerData(PlayerNoMoveMessage data)
    {
        // 호스트가 다른 플레이어 대신 보내는 구조라 송신자 일치는 확인하지 않고, 세션 존재만 확인한다
        Player player = GetPlayer(data.playerSession);
        if (player == null) return;

        player.SetPosition(data.xPos, data.yPos, data.zPos);
        player.SetMoveVector(Vector3.zero);
    }


    // 블록 위치 동기화: 블록을 잡은 클라이언트가 보낸 위치를 나머지 클라이언트가 따라간다
    private void ProcessBlockPosition(SessionId from, int blockId, Vector3 pos, bool isStop)
    {
        // 자기 자신이 보낸 메시지는 무시 (호스트는 자기 메시지도 받는다)
        if (from == BackEndMatchManager.GetInstance().GetMySessionId()) return;

        // 다른 클라이언트가 보낸 값이므로 블록 존재 여부를 확인한 뒤 사용
        if (BlockManager.instance == null) return;
        if (!BlockManager.instance.GetBlockDict().TryGetValue(blockId, out GameObject blockObj)) return;
        if (blockObj == null) return;

        BlockObject block = blockObj.GetComponent<BlockObject>();
        if (block == null) return;

        block.ApplyNetworkPosition(pos, isStop);
    }

    private void ProcessPlayerData(PlayerAttackMessage data)
    {
        if (BackEndMatchManager.GetInstance().IsHost() == true)
        {
            //호스트면 리턴
            return;
        }
        // 호스트가 다른 플레이어 대신 보내는 구조라 송신자 일치는 확인하지 않고, 세션 존재만 확인한다
        Player player = GetPlayer(data.playerSession);
        if (player == null) return;

        player.Attack(new Vector3(data.dir_x, data.dir_y, data.dir_z));
    }
    private void ProcessPlayerData(PlayerDamegedMessage data)
    {
        //players[data.playerSession].Damaged();
        //EffectManager.instance.EnableEffect(data.hit_x, data.hit_y, data.hit_z);
    }

    private void SendMyModelId()
    {
        if (myPlayerIndex == SessionId.None) return;
        PlayerModelIdMessage msg = new PlayerModelIdMessage(myPlayerIndex, myModelNum);
        BackEndMatchManager.GetInstance().SendDataToInGame<PlayerModelIdMessage>(msg);
    }

    private void UpdatePlayerModelUI(int index, int modelId)
    {
        GameSceneManager.GetInstance().SetPlayerProfile(index, playersList[index], modelId);
        GameSceneManager.GetInstance().GetUser(index, modelId);
        // 상태 창: 수행자는 나와 같은 팀 동료, 지시자는 같은 팀 수행자들
        statSessions = GetMyTeamPerformers();
        GameSceneManager.GetInstance().SetTeamStatUI(statSessions.ConvertAll(session => playersModelNum[playerSessionId[session]]));
    }

    // 상태 창의 체력 바와 아이템 칸. 아이템은 지급, 사용, 제거되는 곳이 여러 곳이고 캐릭터도 다시 생성될 수 있어, 매 프레임 지금 값을 읽는다
    private void LateUpdate()
    {
        if (statSessions.Count == 0) return;
        GameSceneManager ui = GameSceneManager.GetInstance();
        if (ui == null) return;

        for (int i = 0; i < statSessions.Count; i++)
        {
            PlayerController controller = GetRemoteController(statSessions[i]);
            if (controller == null) continue;

            // 동료의 체력은 그 플레이어의 클라이언트가 바뀔 때마다 보낸 값이다 (PlayerHpMessage)
            ui.SetStatHp(i, controller.MaxHP > 0.0f ? controller.CurHP / controller.MaxHP : 0.0f);

            // 스태미나는 본인 화면에서만 계산하므로 동료의 바는 가득 찬 채로 보인다
            ui.SetStatSp(i, controller.MaxSP > 0.0f ? controller.CurSP / controller.MaxSP : 0.0f);

            Items item = controller.curItems;
            // 이미 쓴 아이템은 효과가 끝날 때까지 curItems에 남아 있으므로 빈 칸으로 보여 준다
            bool hasItem = item != null && !item.IsItemUsed;
            ui.SetStatItem(i, hasItem ? item.myCode : (ItemCode?)null);
        }
    }

    // 내 팀 수행자들 (내가 수행자면 내가 맨 앞, 나머지는 플레이어 번호 순서). 지시자는 캐릭터가 없어 빠진다
    private List<SessionId> GetMyTeamPerformers()
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        int myTeam = match.GetTeamInfo(myPlayerIndex);
        List<KeyValuePair<SessionId, int>> members = new List<KeyValuePair<SessionId, int>>(playerSessionId);
        members.Sort((x, y) => x.Value.CompareTo(y.Value));

        List<SessionId> performers = new List<SessionId>();
        foreach (var member in members)
        {
            if (commanderSessions.Contains(member.Key) || match.GetTeamInfo(member.Key) != myTeam) continue;
            if (member.Key == myPlayerIndex) performers.Insert(0, member.Key);
            else performers.Add(member.Key);
        }
        return performers;
    }

    private void ProcessPlayerData(PlayerModelIdMessage data)
    {
        // 내 캐릭터는 이미 내 모델로 생성했다 (호스트는 자기 메시지도 받는다)
        if (data.playerSession == BackEndMatchManager.GetInstance().GetMySessionId()) return;

        // 다른 클라이언트가 보낸 값이므로 세션과 모델 번호를 확인한다
        if (playerSessionId == null || !playerSessionId.TryGetValue(data.playerSession, out int index)) return;
        // 지시자는 캐릭터가 없다
        if (commanderSessions != null && commanderSessions.Contains(data.playerSession)) return;
        if (data.modelId < 0 || data.modelId >= playerPrefeb.Length || playerPrefeb[data.modelId] == null) return;

        // 이 클라이언트에서 플레이할 수 없는 프리팹이면 기본 캐릭터로 대신 생성한다
        int modelId = GetPlayableModelNum(data.modelId);

        playersModelNum[index] = modelId;
        ReplaceRemotePlayerModel(data.playerSession, modelId);
        UpdatePlayerModelUI(index, modelId);
    }

    /// <summary>
    /// 생성할 캐릭터 모델 번호를 확인하는 함수. 범위를 벗어났거나 플레이에 필요한 구성이 없는 프리팹이면 기본 모델 번호를 돌려준다
    /// (CatPlayer는 Rigidbody, 몸 Collider, grabPoint 연결이 없고, Lizzard(org)는 PlayerController가 없어 생성하면 NRE가 난다)
    /// </summary>
    private int GetPlayableModelNum(int modelNum)
    {
        if (modelNum < 0 || modelNum >= playerPrefeb.Length)
        {
            Debug.LogWarning($"캐릭터 모델 번호 {modelNum}이(가) 범위를 벗어나 기본 캐릭터로 생성합니다");
            return fallbackModelNum;
        }

        string missing = GetMissingPlayerParts(playerPrefeb[modelNum]);
        if (missing != null)
        {
            Debug.LogWarning($"캐릭터 모델 {modelNum}({(playerPrefeb[modelNum] != null ? playerPrefeb[modelNum].name : "null")})에 {missing}이(가) 없어 기본 캐릭터로 생성합니다");
            return fallbackModelNum;
        }

        return modelNum;
    }

    /// <summary>
    /// 플레이어 프리팹에 없는 필수 구성을 돌려주는 함수. 모두 있으면 null
    /// </summary>
    private string GetMissingPlayerParts(GameObject prefab)
    {
        if (prefab == null) return "프리팹";

        PlayerController controller = prefab.GetComponent<PlayerController>();
        if (controller == null) return "PlayerController";
        if (prefab.GetComponent<Player>() == null) return "Player";
        if (prefab.GetComponent<Rigidbody>() == null) return "Rigidbody";
        if (controller.grabPoint == null) return "grabPoint 연결";

        bool hasBodyCollider = false;
        foreach (Collider col in prefab.GetComponentsInChildren<Collider>(true))
        {
            if (!col.isTrigger)
            {
                hasBodyCollider = true;
                break;
            }
        }
        if (!hasBodyCollider) return "몸 Collider";

        return null;
    }

    // 상대 캐릭터를 받은 모델 번호의 프리팹으로 다시 생성한다. players 딕셔너리의 값만 바뀌므로 다른 처리는 그대로 동작한다
    /// <summary>
    /// 캐릭터를 시작 위치(pointIndex)에 생성하는 함수. 내 세션이면 내 캐릭터로 지정한다
    /// </summary>
    private void SpawnPlayer(SessionId sessionId, int pointIndex, int modelNum)
    {
        Vector4 point = statringPoints[pointIndex];
        GameObject player = Instantiate(playerPrefeb[modelNum], new Vector3(point.x, point.y, point.z), Quaternion.identity, playerPool.transform);
        players[sessionId] = player.GetComponent<Player>();
        spawnedModelNum[sessionId] = modelNum;

        if (BackEndMatchManager.GetInstance().IsMySessionId(sessionId))
        {
            Logger.Log($"!IsMySessionId: {sessionId}");

            myPlayerIndex = sessionId;
            players[sessionId].Initialize(true, myPlayerIndex, BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId), point.w);
            // 방금 생성한 내 캐릭터의 컨트롤러를 지정 (FindObjectOfType은 상대 캐릭터를 반환할 수 있다)
            Gamemanager.Inst.currentPlayer = player.GetComponent<PlayerController>();
        }
        else
        {
            Logger.Log($"!JustSessionId: {sessionId}");
            players[sessionId].Initialize(false, sessionId, BackEndMatchManager.GetInstance().GetNickNameBySessionId(sessionId), point.w);
        }
    }

    /// <summary>
    /// 게임 중에 호스트가 다시 보낸 역할(재접속, 탈주로 바뀜)을 반영하는 함수.
    /// 지시자가 된 세션은 캐릭터를 지우고, 수행자가 된 세션은 그 세션의 시작 위치에 캐릭터를 만든다. 내 역할이 바뀌면 시점도 바꾼다
    /// </summary>
    public void ApplyCommanderRoles()
    {
        // 아직 캐릭터를 만들기 전이면 SetPlayerInfo가 받은 역할로 만든다
        if (players == null || playerSessionId == null || commanderSessions == null)
        {
            return;
        }
        if (SyncCommanderSessions())
        {
            foreach (var pair in playerSessionId)
            {
                UpdatePlayerModelUI(pair.Value, playersModelNum[pair.Value]);
            }
        }
    }

    // 바뀐 역할이 있으면 true
    private bool SyncCommanderSessions()
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        bool changed = false;
        bool myRoleChanged = false;

        foreach (SessionId session in new List<SessionId>(playerSessionId.Keys))
        {
            bool shouldCommand = match.IsCommander(session);
            bool isCommanding = commanderSessions.Contains(session);
            if (shouldCommand == isCommanding)
            {
                continue;
            }
            changed = true;
            bool isMine = match.IsMySessionId(session);
            if (isMine) myRoleChanged = true;

            if (shouldCommand)
            {
                // 수행자 → 지시자: 캐릭터를 지운다
                commanderSessions.Add(session);
                if (players.TryGetValue(session, out Player player))
                {
                    players.Remove(session);
                    spawnedModelNum.Remove(session);
                    if (isMine) Gamemanager.Inst.currentPlayer = null;
                    if (player != null) Destroy(player.gameObject);
                }
                Logger.Log($"역할 변경: {session} 수행자 → 지시자");
            }
            else
            {
                // 지시자 → 수행자: 그 세션의 시작 위치(번호는 SetPlayerInfo와 같다)에 캐릭터를 만든다
                commanderSessions.Remove(session);
                int index = playerSessionId[session];
                int modelNum = isMine ? myModelNum : playersModelNum[index];
                SpawnPlayer(session, index - 1, modelNum);
                Logger.Log($"역할 변경: {session} 지시자 → 수행자");
            }
        }

        if (myRoleChanged)
        {
            bool amICommander = commanderSessions.Contains(myPlayerIndex);
            Commander.GetOrCreate().SetCommanderView(amICommander);
            if (amICommander == false)
            {
                // 새로 만든 내 캐릭터의 모델을 다른 클라이언트에 알린다
                SendMyModelId();
            }
        }
        return changed;
    }

    private void ReplaceRemotePlayerModel(SessionId session, int modelId)
    {
        if (spawnedModelNum.TryGetValue(session, out int spawned) && spawned == modelId) return;
        if (!players.TryGetValue(session, out Player oldPlayer) || oldPlayer == null) return;

        Transform oldTr = oldPlayer.transform;
        GameObject newObj = Instantiate(playerPrefeb[modelId], oldTr.position, oldTr.rotation, playerPool.transform);
        Player newPlayer = newObj.GetComponent<Player>();
        if (newPlayer == null)
        {
            Destroy(newObj);
            return;
        }

        newPlayer.Initialize(false, session, BackEndMatchManager.GetInstance().GetNickNameBySessionId(session), oldTr.eulerAngles.y);
        players[session] = newPlayer;
        spawnedModelNum[session] = modelId;

        Destroy(oldPlayer.gameObject);
    }

    /// <summary>
    /// 세션 ID로 플레이어의 PlayerController를 찾는 함수
    /// 모르는 세션이거나 컨트롤러가 없으면 null (릴레이 데이터는 신뢰하지 않는다)
    /// </summary>
    private PlayerController GetRemoteController(SessionId session)
    {
        Player player = GetPlayer(session);
        if (player == null) return null;
        return player.GetComponent<PlayerController>();
    }

    /// <summary>
    /// 수신한 세션 ID로 플레이어를 찾는 함수. 모르는 세션이면 null
    /// </summary>
    private Player GetPlayer(SessionId session)
    {
        if (players == null) return null;
        if (!players.TryGetValue(session, out Player player)) return null;
        return player;
    }

    // 플레이어 아이템 생성
    private void ProcessPlayerData(GetItem data)
    {
        Logger.Log($"Item Test (생성) / dataPlayerID: {data.playerSession}, thisPlayerId:{BackEndMatchManager.GetInstance().GetMySessionId()}");
        if (data.playerSession == BackEndMatchManager.GetInstance().GetMySessionId())
            return;

        Logger.Log($"Item Test / 여기?");
        PlayerController controller = GetRemoteController(data.playerSession);
        if (controller == null)
            return;
        Logger.Log($"Item Test / 아님 여기??");

        controller.GetItem(data.itemCode);
        Logger.Log($"Item Test / {playerSessionId[data.playerSession]} player - ID: {data.playerSession} / 아이템 생성");
    }


    // 플레이어 아이템 준비
    private void ProcessPlayerData(ItemReady data)
    {
        Logger.Log($"Item Test (준비) / dataPlayerID: {data.playerSession}, thisPlayerId:{BackEndMatchManager.GetInstance().GetMySessionId()}");
        if (data.playerSession == BackEndMatchManager.GetInstance().GetMySessionId())
            return;
        PlayerController controller = GetRemoteController(data.playerSession);
        if (controller == null)
            return;

        controller.ExecuteItemReady(data.isReady);

        Logger.Log($"Item Test / {playerSessionId[data.playerSession]} player - ID: {data.playerSession} / 아이템 준비");
    }

    // 플레이어 아이템 사용
    private void ProcessPlayerData(ImmediateUseItem data)
    {
        Logger.Log($"Item Test (사용) / dataPlayerID: {data.playerSession}, thisPlayerId:{BackEndMatchManager.GetInstance().GetMySessionId()}");
        if (data.playerSession == BackEndMatchManager.GetInstance().GetMySessionId())
            return;
        PlayerController controller = GetRemoteController(data.playerSession);
        if (controller == null)
            return;

        controller.ExecuteItemUse();

        Logger.Log($"Item Test / {playerSessionId[data.playerSession]} player - ID: {data.playerSession} / 아이템 사용중");
    }


    // 뿅망치 내리찍기 확인 (휘두른 플레이어 본인의 클라이언트가 보낸다)
    private void ProcessPlayerData(HammerImpactMessage data)
    {
        // 서버는 보낸 클라이언트에게도 다시 보내므로, 자기 망치는 이미 판정했다
        if (data.playerSession == BackEndMatchManager.GetInstance().GetMySessionId())
            return;
        PlayerController controller = GetRemoteController(data.playerSession);
        if (controller == null)
            return;

        // 휘두르는 중인 망치가 없으면 무시한다
        Item_ToyHammer hammer = controller.curItems as Item_ToyHammer;
        if (hammer == null)
            return;

        hammer.ConfirmImpact();
    }

    // 지시자의 블록 지시 (지시자 본인의 클라이언트가 보낸다)
    private void ProcessPlayerData(BlockOrderMessage data)
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        // 내 지시는 보낼 때 이미 표시했다 (호스트는 자기 메시지도 받는다)
        if (data.playerSession == match.GetMySessionId())
            return;
        // 지시자만 지시할 수 있다
        if (commanderSessions == null || !commanderSessions.Contains(data.playerSession))
            return;
        // 같은 팀의 지시만 표시한다
        if (match.GetTeamInfo(data.playerSession) != match.GetTeamInfo(match.GetMySessionId()))
            return;
        // 방향은 x, z 중 한 축으로 한 칸
        if (Mathf.Abs(data.dirX) + Mathf.Abs(data.dirZ) != 1 || Mathf.Abs(data.dirX) > 1 || Mathf.Abs(data.dirZ) > 1)
            return;
        if (BlockManager.instance == null || !BlockManager.instance.GetBlockDict().TryGetValue(data.blockId, out GameObject block) || block == null)
            return;

        Commander.GetOrCreate().ShowOrder(data.playerSession, block, new Vector3(data.dirX, 0, data.dirZ));
    }

    // 플레이어 쓰러짐 (방어막이 깨진 플레이어 본인의 클라이언트가 보낸다)
    private void ProcessPlayerData(PlayerDownedMessage data)
    {
        // 서버는 보낸 클라이언트에게도 다시 보내므로, 자기 쓰러짐은 이미 처리했다
        if (data.playerSession == BackEndMatchManager.GetInstance().GetMySessionId())
            return;
        PlayerController controller = GetRemoteController(data.playerSession);
        if (controller == null)
            return;

        // 쓰러진 위치를 원격 캐릭터의 목표 위치로 두고 따라가게 한다 (이동 동기화와 같은 방식).
        // 쓰러진 동안은 움직이지 않으므로 이동 입력도 0으로 둔다
        controller.curNetPos = new Vector3(data.down_x, data.down_y, data.down_z);
        controller.curNetAxis = Vector2.zero;

        controller.ExecuteDownAction();
    }

    // 플레이어의 현재 체력 (체력이 바뀐 플레이어 본인의 클라이언트가 보낸다). 상태 창의 체력 바에 쓰인다
    private void ProcessPlayerData(PlayerHpMessage data)
    {
        // 서버는 보낸 클라이언트에게도 다시 보내므로, 자기 체력은 이미 반영되어 있다
        if (data.playerSession == BackEndMatchManager.GetInstance().GetMySessionId())
            return;
        PlayerController controller = GetRemoteController(data.playerSession);
        if (controller == null || float.IsNaN(data.hp))
            return;

        // 표시할 값만 바꾼다. 쓰러짐은 PlayerDownedMessage로 따로 온다
        controller.CurHP = data.hp;
    }

    private void ProcessSyncData(GameSyncMessage syncMessage)
    {
        // 플레이어 데이터 동기화
        int index = 0;
        if (players == null)
        {
            Debug.LogError("Player Poll is null!");
            return;
        }
        // 보내는 쪽(GetNowGameState)과 같은 세션 순서로 맞춘다. 개수가 다르면(역할 반영 전) 범위 안만 적용한다
        List<SessionId> sessions = new List<SessionId>(players.Keys);
        sessions.Sort();
        int count = syncMessage.xPos == null || syncMessage.zPos == null ? 0 : Mathf.Min(syncMessage.xPos.Length, syncMessage.zPos.Length);
        foreach (var session in sessions)
        {
            if (index >= count) break;
            Player player = players[session];
            if (player != null)
            {
                var y = player.GetPosition().y;
                player.SetPosition(new Vector3(syncMessage.xPos[index], y, syncMessage.zPos[index]));
            }
            //player.SetHP(syncMessage.hpValue[index]);
            index++;
        }
        BackEndMatchManager.GetInstance().SetHostSession(syncMessage.host);
    }

    // 내 캐릭터가 없으면(지시자) false
    public bool IsMyPlayerMove()
    {
        return players != null && players.TryGetValue(myPlayerIndex, out Player player) && player != null && player.isMove;
    }

    public bool IsMyPlayerRotate()
    {
        return players != null && players.TryGetValue(myPlayerIndex, out Player player) && player != null && player.isRotate;
    }

    // 다른 클라이언트가 보낸 값이므로 정의된 팀 값만 받아들인다
    private Team ToVictoryTeam(int value)
    {
        if (value == (int)Team.RedTeam) return Team.RedTeam;
        if (value == (int)Team.BlueTeam) return Team.BlueTeam;
        return Team.NotSetting;
    }

    private void SetGameRecord(int count, int[] arr)
    {
        gameRecord = new Stack<SessionId>();
        // 스택에 넣어야 하므로 제일 뒤에서 부터 스택에 push
        for (int i = count - 1; i >= 0; --i)
        {
            gameRecord.Push((SessionId)arr[i]);
        }
    }

    public GameSyncMessage GetNowGameState(SessionId hostSession)
    {
        int numOfClient = players.Count;

        float[] xPos = new float[numOfClient];
        float[] zPos = new float[numOfClient];
        float[] hp = new float[numOfClient];
        bool[] online = new bool[numOfClient];
        int index = 0;
        //foreach (var player in players)
        //{
        //    xPos[index] = player.Value.GetPosition().x;
        //    zPos[index] = player.Value.GetPosition().z;
        //    //hp[index] = player.Value.hp;
        //    index++;
        //}
        // 받는 쪽(ProcessSyncData)과 같은 세션 순서로 보낸다
        List<SessionId> sessions = new List<SessionId>(players.Keys);
        sessions.Sort();
        foreach (var session in sessions)
        {
            Player player = players[session];
            if (player != null)
            {
                xPos[index] = player.GetPosition().x;
                zPos[index] = player.GetPosition().z;
                //hp[index] = player.Value.hp;
                //online[index] = true;
            }
            else
            {
                // 지시자 → 좌표는 0
                xPos[index] = 0f;
                zPos[index] = 0f;
                hp[index] = 0f;
                //online[index] = true;
            }
            index++;
        }
        return new GameSyncMessage(hostSession, numOfClient, xPos, zPos, hp, online);
    }

    public Vector3 GetMyPlayerPos()
    {
        return players[myPlayerIndex].GetPosition();
    }


}