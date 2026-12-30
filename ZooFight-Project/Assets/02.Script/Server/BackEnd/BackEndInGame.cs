using System.Text.RegularExpressions;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using BackEnd;
using BackEnd.Tcp;
using static UnityEngine.InputSystem.InputControlScheme;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;

/*
 * 매치매니저 (인게임 관련 기능)
 * BackEndInGame.cs에서 정의된 기능들
 * 인게임에 필요한 변수들
 * 인게임서버 게임룸 접속하기 (인게임서버 접속은 BackEndMatch.cs에서 정의)
 * 인게임서버 접속종료
 * 게임시작
 * 게임결과값 전송
 * 게임결과값 조합 (1:1 / 개인전 / 팀전)
 * 서버로 데이터 패킷 전송
 */

public partial class BackEndMatchManager : MonoBehaviour
{
    private bool isSetHost = false;                 // 호스트 세션 결정했는지 여부

    private MatchGameResult matchGameResult;

    // 게임 로그
    private string FAIL_ACCESS_INGAME = "인게임 접속 실패 : {0} - {1}";
    private string SUCCESS_ACCESS_INGAME = "유저 인게임 접속 성공 : {0}";
    private string NUM_INGAME_SESSION = "인게임 내 세션 갯수 : {0}";

    // 게임 레디 상태일 때 호출됨
    public void OnGameReady()
    {
        if (isSetHost == false)
        {
            // 호스트가 설정되지 않은 상태이면 호스트 설정
            isSetHost = SetHostSession();
        }
        Debug.Log("호스트 설정 완료");

        if (isSandBoxGame == true && IsHost() == true)
        {
            SetAIPlayer();
        }
        SplitOneOnOneTeams();

        if (IsHost() == true)
        {
            // 0.5초 후 ReadyToLoadRoom 함수 호출
            Invoke("ReadyToLoadRoom", 0.5f);
        }
    }

    // 블록, 골대, 승패는 모두 팀으로 나누므로 1:1에서도 두 사람의 팀이 달라야 한다.
    // 서버가 같은 팀 번호를 주면 세션 번호 순으로 나눈다 (모든 클라이언트에서 같은 결과가 나온다)
    private void SplitOneOnOneTeams()
    {
        if (nowModeType != MatchModeType.OneOnOne || gameRecords == null || gameRecords.Count != 2) return;

        List<SessionId> sessions = new List<SessionId>(gameRecords.Keys);
        sessions.Sort();
        MatchUserGameRecord first = gameRecords[sessions[0]];
        MatchUserGameRecord second = gameRecords[sessions[1]];
        bool isSplit = first.m_teamNumber != second.m_teamNumber && first.m_teamNumber <= 1 && second.m_teamNumber <= 1;
        if (isSplit) return;

        first.m_teamNumber = 0;
        second.m_teamNumber = 1;
    }

    private void OnGameReconnect()
    {
        isHost = false;
        localQueue = null;
        Debug.Log("재접속 프로세스 진행중... 호스트 및 로컬 큐 설정 완료");
    }

    // 현재 룸에 접속한 세션들의 정보
    // 최초 룸에 접속했을 때 1회 수신됨
    // 재접속 했을 때도 1회 수신됨
    private void ProcessMatchInGameSessionList(MatchInGameSessionListEventArgs args)
    {
        sessionIdList = new List<SessionId>();
        gameRecords = new Dictionary<SessionId, MatchUserGameRecord>();

        foreach (var record in args.GameRecords)
        {
            sessionIdList.Add(record.m_sessionId);
            gameRecords.Add(record.m_sessionId, record);
        }
        sessionIdList.Sort();
        // 재접속하면 게임 시작 메시지를 받지 않으므로 여기서도 팀을 나눈다
        SplitOneOnOneTeams();
    }

    // 클라이언트 들의 게임 룸 접속에 대한 리턴값
    // 클라이언트가 게임 룸에 접속할 때마다 호출됨
    // 재접속 했을 때는 수신되지 않음
    private void ProcessMatchInGameAccess(MatchInGameSessionEventArgs args)
    {
        if (isReconnectProcess)
        {
            // 재접속 프로세스 인 경우
            // 이 메시지는 수신되지 않고, 만약 수신되어도 무시함
            Debug.Log("재접속 프로세스 진행중... 재접속 프로세스에서는 ProcessMatchInGameAccess 메시지는 수신되지 않습니다.\n" + args.ErrInfo);
            return;
        }

        Debug.Log(string.Format(SUCCESS_ACCESS_INGAME, args.ErrInfo));

        if (args.ErrInfo != ErrorCode.Success)
        {
            // 게임 룸 접속 실패
            var errorLog = string.Format(FAIL_ACCESS_INGAME, args.ErrInfo, args.Reason);
            Debug.Log(errorLog);
            LeaveInGameRoom();
            return;
        }

        // 게임 룸 접속 성공
        // 인자값에 방금 접속한 클라이언트(세션)의 세션ID와 매칭 기록이 들어있다.
        // 세션 정보는 누적되어 들어있기 때문에 이미 저장한 세션이면 건너뛴다.

        var record = args.GameRecord;
        Debug.Log(string.Format(string.Format("인게임 접속 유저 정보 [{0}] : {1}", args.GameRecord.m_sessionId, args.GameRecord.m_nickname)));
        if (!sessionIdList.Contains(args.GameRecord.m_sessionId))
        {
            // 세션 정보, 게임 기록 등을 저장
            sessionIdList.Add(record.m_sessionId);
            gameRecords.Add(record.m_sessionId, record);

            Debug.Log(string.Format(NUM_INGAME_SESSION, sessionIdList.Count));
        }
    }

    // 인게임 룸 접속
    private void AccessInGameRoom(string roomToken)
    {
        Backend.Match.JoinGameRoom(roomToken);
    }

    // 인게임 서버 접속 종료
    public void LeaveInGameRoom()
    {
        bool wasConnected = isConnectInGameServer;
        isConnectInGameServer = false;
        isEndedByServer = false;
        isUploadingResult = false;
        if (IsOfflineMode)
        {
            // 싱글 테스트 모드: 접속한 인게임 서버가 없다
            Logger.Log("싱글 테스트 모드: LeaveGameServer 생략");
            return;
        }
        // 이미 연결이 끊겼으면 나갈 서버가 없다
        if (!wasConnected) return;
        Backend.Match.LeaveGameServer();
    }

    #region 탈주
    // 탈주한 뒤 새 매칭을 시작하지 못하는 시간(초)
    public const int MATCH_PENALTY_TIME = 180;

    // 제한이 끝나는 시각을 이 컴퓨터에 저장한다. 계정마다 따로 두어 다른 계정은 막지 않는다
    private static string MatchPenaltyKey => "MatchPenaltyEnd_" + Backend.UserInDate;

    // 나간 팀원을 기다리는 시간(초). 처음에는 2분, 끝까지 기다린 뒤 돌아왔다가 또 나가면 1분, 그 뒤로는 기다리지 않는다
    private static readonly float[] teammateWaitTimes = { 120.0f, 60.0f, 0.0f };
    private int teammateWaitStep = 0;
    private float teammateWaitElapsed = 0.0f;
    private bool isTeammateWaiting = false;     // 지금 나간 팀원이 있어 시간을 재고 있는지
    private bool hasWaitedTeammate = false;     // 한 번이라도 끝까지 기다렸는지

    /// <summary>
    /// 나간 팀원을 더 기다려야 하는 시간(초). 0이면 대기실로 갈 수 있다
    /// </summary>
    public float TeammateWaitLeft => Mathf.Max(0.0f, teammateWaitTimes[teammateWaitStep] - teammateWaitElapsed);

    /// <summary>
    /// 게임 중에 TeamLeaveUI가 매 프레임 불러 나간 팀원을 기다린 시간을 잰다
    /// </summary>
    public void UpdateTeammateWait(bool isTeammateOffline, float deltaTime)
    {
        if (!isTeammateOffline)
        {
            // 모두 돌아왔다. 첫 2분을 끝까지 기다렸으면 다음에는 짧게 기다린다
            if (isTeammateWaiting && hasWaitedTeammate && teammateWaitStep < teammateWaitTimes.Length - 1) teammateWaitStep++;
            isTeammateWaiting = false;
            teammateWaitElapsed = 0.0f;
            return;
        }

        isTeammateWaiting = true;
        teammateWaitElapsed += deltaTime;
        if (TeammateWaitLeft <= 0.0f) hasWaitedTeammate = true;
    }

    // 새 매치가 시작될 때 부른다
    private void ResetTeammateWait()
    {
        teammateWaitStep = 0;
        teammateWaitElapsed = 0.0f;
        isTeammateWaiting = false;
        hasWaitedTeammate = false;
    }

    /// <summary>
    /// 게임 중에 지금 나가면 탈주인지. 상대 팀이 나갔는지는 상관없다.
    /// 나간 팀원을 기다리는 동안에는 탈주이고, 한 번 끝까지 기다렸으면 팀원이 돌아와 있어도 탈주가 아니다
    /// </summary>
    public bool IsDesertion()
    {
        // 싱글 테스트 모드이거나, 이미 내 연결이 끊겼거나, 서버가 매치를 먼저 끝냈으면 탈주가 아니다
        if (IsOfflineMode || !isConnectInGameServer || isEndedByServer) return false;
        return IsTeammateOffline() ? TeammateWaitLeft > 0.0f : !hasWaitedTeammate;
    }

    /// <summary>
    /// 상대 팀 사람이 모두 접속이 끊겼는지 (AI는 세지 않는다). 상대 팀에 사람이 없었으면 false
    /// </summary>
    public bool IsOpponentTeamGone()
    {
        SessionId mySession = GetMySessionId();
        if (IsOfflineMode || !isConnectInGameServer || gameRecords == null || !gameRecords.ContainsKey(mySession)) return false;

        bool hasOpponent = false;
        foreach (SessionId session in gameRecords.Keys)
        {
            if (IsAISession(session) || GetTeamInfo(session) == GetTeamInfo(mySession)) continue;
            if (!offlineSessions.Contains(session)) return false;
            hasOpponent = true;
        }
        return hasOpponent;
    }

    // 나와 같은 팀의 다른 사람인지 (AI 제외)
    private bool IsTeammate(SessionId session)
    {
        SessionId mySession = GetMySessionId();
        if (session == mySession || IsAISession(session)) return false;
        if (gameRecords == null || !gameRecords.ContainsKey(mySession) || !gameRecords.ContainsKey(session)) return false;
        return GetTeamInfo(session) == GetTeamInfo(mySession);
    }

    /// <summary>
    /// 접속이 끊긴 팀원이 있는지. 내 연결이 끊겼으면 false
    /// </summary>
    public bool IsTeammateOffline()
    {
        if (IsOfflineMode || !isConnectInGameServer) return false;
        foreach (SessionId session in offlineSessions)
        {
            if (IsTeammate(session)) return true;
        }
        return false;
    }

    public void StartMatchPenalty()
    {
        long end = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + MATCH_PENALTY_TIME;
        PlayerPrefs.SetString(MatchPenaltyKey, end.ToString());
        PlayerPrefs.Save();
    }

    /// <summary>
    /// 새 매칭을 시작할 수 있을 때까지 남은 시간(초). 제한이 없으면 0
    /// </summary>
    public int GetMatchPenaltySeconds()
    {
        if (!long.TryParse(PlayerPrefs.GetString(MatchPenaltyKey), out long end)) return 0;
        long left = end - System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        // 컴퓨터 시계를 뒤로 돌려도 제한 시간보다 오래 막히지 않게 한다
        return (int)System.Math.Max(0, System.Math.Min(left, MATCH_PENALTY_TIME));
    }
    #endregion

    // 게임이 끝나기 전에 서버가 먼저 매치를 끝냈는지 (콘솔의 매치 제한 시간이 게임 시간보다 짧을 때)
    private bool isEndedByServer = false;

    // 결과를 올리고 서버의 응답(OnMatchResult)을 기다리는 중인지
    private bool isUploadingResult = false;

    // 결과 응답을 기다리는 중에 연결이 끊기면 응답이 오지 않으므로, 결과 화면에 갇히지 않게 메인 메뉴로 나간다
    private void ProcessDisconnectOnUpload()
    {
        if (!isUploadingResult) return;
        isUploadingResult = false;

        Debug.LogWarning("결과 응답을 받기 전에 인게임 서버 연결이 끊겨 메인 메뉴로 나갑니다.");
        Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Result);
    }

    // 게임 중 연결이 끊긴 뒤 메인 메뉴로 나가기까지 안내를 보여 주는 시간(초)
    private const float DISCONNECT_NOTICE_TIME = 3.0f;

    // 게임 중에 내 연결이 끊기면 게임이 멈춘 채로 남으므로, 안내한 뒤 재접속할 수 있는 메인 메뉴로 나간다
    private void ProcessDisconnectInGame()
    {
        // 서버가 매치를 먼저 끝낸 경우에는 결과 화면에서 직접 나간다
        if (isEndedByServer || !IsInGameScene()) return;
        StartCoroutine(LeaveAfterDisconnect());
    }

    private IEnumerator LeaveAfterDisconnect()
    {
        Debug.LogWarning("게임 중에 인게임 서버 연결이 끊겨 메인 메뉴로 나갑니다.");
        GameSceneManager ui = GameSceneManager.GetInstance();
        if (ui != null) ui.SetDisconnectBoard();

        yield return new WaitForSecondsRealtime(DISCONNECT_NOTICE_TIME);
        // 게임 씬을 불러오는 중이면 끝난 뒤에 나간다
        while (IsInGameScene() && SceneManager.GetActiveScene().name != "GameScene") yield return null;

        // 기다리는 동안 직접 나갔거나 결과 화면으로 넘어갔으면 그대로 둔다
        if (!IsInGameScene() || isConnectInGameServer) yield break;
        Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Result);
    }

    // 서버의 매치 종료 응답(OnMatchResult) 처리
    private void ProcessMatchResult()
    {
        // 결과 화면을 보는 동안 응답이 또 오면 무시한다. 나가기 버튼을 누를 때 나간다
        if (isEndedByServer) return;
        isUploadingResult = false;

        if (Gamemanager.GetInstance().GetGameState() == Gamemanager.GameState.InGame)
        {
            // 결과 화면을 거치지 않고 메인 메뉴로 나가지지 않게 한다
            Debug.LogWarning("게임이 끝나기 전에 서버가 매치를 끝냈습니다. 콘솔의 매치 제한 시간을 확인해 주세요.");
            isEndedByServer = true;
            WorldManager.Inst.EndByServer();
            return;
        }

        Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Result);
    }

    public async UniTask MatchEnd()
    {
        Logger.Log("게임 종료 중");
        if (isEndedByServer)
        {
            // 서버 매치는 이미 끝나 결과를 올려도 응답이 없으므로 바로 나간다
            Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Result);
            return;
        }
        if (IsOfflineMode)
        {
            // 싱글 테스트 모드: 결과를 서버에 올리지 않는다 (성공으로 처리하지 않고 여기서 멈춘다)
            Logger.LogWarning("싱글 테스트 모드: 서버 결과 업로드(MatchEnd)를 하지 않습니다.");
            return;
        }
        if (!isConnectInGameServer)
        {
            // 결과 화면을 보는 동안 연결이 끊겼으면 결과를 올릴 수 없으므로 바로 나간다
            Debug.LogWarning("인게임 서버 연결이 끊겨 결과를 올리지 못하고 메인 메뉴로 나갑니다.");
            Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Result);
            return;
        }
        isUploadingResult = true;
        Backend.Match.MatchEnd(matchGameResult);

        // 바로 씬 전환하지 말고, 서버에서 게임 종료 반영됐는지 확인
        SendQueue.Enqueue(Backend.Match.IsGameRoomActivate, result =>
        {
             Logger.Log($"statusCode {result.GetStatusCode()}");

            if (result.GetStatusCode() == "statusCode : 404")
            {
                Gamemanager.GetInstance().ChangeScene("LOBBY");
            }
            else
            {
                Logger.Log("게임 종료가 아직 서버에 반영되지 않았습니다.");
            }
        });
    }




    // 서버에서 게임 시작 패킷을 보냈을 때 호출
    // 모든 세션이 게임 룸에 참여 후 "콘솔에서 설정한 시간" 후에 게임 시작 패킷이 서버에서 온다
    private void GameSetup()
    {
        Debug.Log("게임 시작 메시지 수신. 게임 설정 시작");
        // 게임 시작 메시지가 오면 게임을 레디 상태로 변경
        if (Gamemanager.GetInstance().GetGameState() != Gamemanager.GameState.Ready)
        {
            isHost = false;
            isSetHost = false;
            // 새 매치이므로 이전 매치의 역할을 지운다 (이번 매치 역할은 호스트가 게임 씬 전환 직전에 보낸다)
            commanderSessions.Clear();
            offlineSessions.Clear();
            ResetTeammateWait();
            OnGameReady();
        }
    }


    private void ReadyToLoadRoom()
    {
        if (BackEndMatchManager.GetInstance().isSandBoxGame == true)
        {
            Debug.Log("샌드박스 모드 활성화. AI 정보 송신");
            // 샌드박스 모드면 ai 정보 송신
            foreach (var tmp in gameRecords)
            {
                if (tmp.Key > SessionId.Reserve)
                {
                    continue;
                }
                Debug.Log("ai정보 송신 : " + (int)tmp.Key);
                SendDataToInGame(new Protocol.AIPlayerInfo(tmp.Value));
            }
        }

        Debug.Log("1초 후 룸 씬 전환 메시지 송신");
        Invoke("SendChangeRoomScene", 1f);
    }

    private void SendChangeRoomScene()
    {
        Debug.Log("룸 씬 전환 메시지 송신");
        SendDataToInGame(new Protocol.LoadRoomSceneMessage());
    }

    private void SendChangeGameScene()
    {
        // 역할은 게임 씬에서 캐릭터를 만들기 전에 모두가 알아야 하므로 씬 전환 메시지 바로 앞에 보낸다
        // (같은 클라이언트가 보낸 메시지는 보낸 순서대로 도착한다)
        SendRoleAssign();

        Debug.Log("게임 씬 전환 메시지 송신");
        SendDataToInGame(new Protocol.LoadGameSceneMessage());
    }

    #region 지시자 역할
    // 지시자 세션 (호스트가 RoleAssignMessage로 정해 보낸다. 싱글 테스트에는 없고, 재접속하면 호스트가 다시 보내 준다)
    private readonly HashSet<SessionId> commanderSessions = new HashSet<SessionId>();
    // 접속이 끊긴 세션 (OnSessionOffline에 넣고 OnSessionOnline에 뺀다). 모든 클라이언트가 기록해 호스트가 바뀌어도 이어서 쓴다
    private readonly HashSet<SessionId> offlineSessions = new HashSet<SessionId>();

    public bool IsCommander(SessionId session)
    {
        return commanderSessions.Contains(session);
    }

    public bool AmICommander()
    {
        return IsCommander(GetMySessionId());
    }

    public bool HasCommander()
    {
        return commanderSessions.Count > 0;
    }

    // 세션 목록 중 지시자 세션 (정렬됨)
    public List<SessionId> GetCommanderSessions()
    {
        List<SessionId> list = new List<SessionId>(commanderSessions);
        list.Sort();
        return list;
    }

    /// <summary>
    /// 샌드박스 모드에서 호스트가 빈자리에 채운 AI인지. AI의 세션 번호는 Reserve보다 작다 (SetAIPlayer)
    /// </summary>
    public bool IsAISession(SessionId session)
    {
        // 싱글 테스트의 내 세션(None)도 Reserve보다 작으므로 뺀다
        // SessionId는 uint다. int로 바꾸면 2^31 이상인 사람의 번호가 음수가 되어 AI로 잘못 판정된다
        return session < SessionId.Reserve && !(IsOfflineMode && IsMySessionId(session));
    }

    /// <summary>
    /// 호스트가 팀마다 지시자 한 명을 랜덤으로 정해 보내는 함수. 팀에 사람이 1명뿐이면 수행자가 없어지므로 지시자를 두지 않는다
    /// AI는 움직이지도 지시하지도 않으므로 지시자로 뽑지 않고 사람 수에도 넣지 않는다
    /// (역할을 정하는 방식은 나중에 바꿀 수 있도록 이 함수에만 둔다)
    /// </summary>
    private void SendRoleAssign()
    {
        if (isHost == false || sessionIdList == null)
        {
            return;
        }

        Dictionary<int, List<SessionId>> teams = new Dictionary<int, List<SessionId>>();
        foreach (SessionId session in sessionIdList)
        {
            if (gameRecords == null || gameRecords.ContainsKey(session) == false || offlineSessions.Contains(session) || IsAISession(session))
            {
                continue;
            }
            int team = GetTeamInfo(session);
            if (teams.TryGetValue(team, out List<SessionId> members) == false)
            {
                members = new List<SessionId>();
                teams.Add(team, members);
            }
            members.Add(session);
        }

        List<SessionId> commanders = new List<SessionId>();
        foreach (var team in teams)
        {
            if (team.Value.Count < 2)
            {
                continue;
            }
            commanders.Add(team.Value[UnityEngine.Random.Range(0, team.Value.Count)]);
        }

        Debug.Log($"지시자 역할 배정 송신: {string.Join(", ", commanders)}");
        SendDataToInGame(new Protocol.RoleAssignMessage(commanders));
    }

    /// <summary>
    /// 호스트가 지금 역할을 다시 보내는 함수. 재접속한 클라이언트(역할 정보가 없을 수 있다)와 역할이 바뀐 경우에 쓴다
    /// </summary>
    private void SendCurrentRoles()
    {
        if (isHost == false || IsOfflineMode)
        {
            return;
        }
        List<SessionId> commanders = new List<SessionId>(commanderSessions);
        commanders.Sort();
        Debug.Log($"지시자 역할 재전송: {string.Join(", ", commanders)}");
        SendDataToInGame(new Protocol.RoleAssignMessage(commanders));
    }

    /// <summary>
    /// 호스트가 팀에 접속한 수행자(AI 제외)가 남지 않았는지 확인하는 함수. 남지 않았으면 그 팀 지시자를 수행자로 바꾼다
    /// (진행 중인 매치에 매칭 대기 유저를 채워 넣는 기능은 뒤끝 매치에 없으므로 빈자리는 지시자가 맡는다)
    /// 바뀐 역할이 있으면 true
    /// </summary>
    private bool ReleaseCommandersWithoutPerformer()
    {
        if (isHost == false || sessionIdList == null || gameRecords == null || commanderSessions.Count == 0)
        {
            return false;
        }

        List<SessionId> released = new List<SessionId>();
        foreach (SessionId commander in commanderSessions)
        {
            if (gameRecords.ContainsKey(commander) == false || offlineSessions.Contains(commander))
            {
                // 나간 지시자는 그대로 둔다 (돌아오면 다시 지시자)
                continue;
            }
            int team = GetTeamInfo(commander);
            bool hasPerformer = false;
            foreach (SessionId session in sessionIdList)
            {
                if (session == commander || commanderSessions.Contains(session) || offlineSessions.Contains(session) || IsAISession(session))
                {
                    continue;
                }
                if (gameRecords.ContainsKey(session) && GetTeamInfo(session) == team)
                {
                    hasPerformer = true;
                    break;
                }
            }
            if (hasPerformer == false)
            {
                released.Add(commander);
            }
        }

        foreach (SessionId session in released)
        {
            commanderSessions.Remove(session);
            Debug.Log($"팀에 수행자가 남지 않아 지시자({session})를 수행자로 바꿈");
        }
        return released.Count > 0;
    }

    private void SetSessionOffline(SessionId session, bool isOffline)
    {
        if (isOffline) offlineSessions.Add(session);
        else offlineSessions.Remove(session);
    }

    // 게임 중(게임 씬)인지. 역할 변경은 게임 씬에서만 한다 (그 전이면 게임 씬 전환 직전 배정에 반영된다)
    private bool IsInGameScene()
    {
        Gamemanager.GameState state = Gamemanager.GetInstance().GetGameState();
        return state == Gamemanager.GameState.Start || state == Gamemanager.GameState.InGame;
    }

    // 세션이 현재 방장(SuperGamer)인지. 재접속한 클라이언트는 hostSession이 갱신되기 전이므로 받은 매치 정보로도 확인한다
    public bool IsHostSession(SessionId session)
    {
        if (session == hostSession)
        {
            return true;
        }
        return gameRecords != null && gameRecords.TryGetValue(session, out MatchUserGameRecord record) && record.m_isSuperGamer;
    }

    private void ProcessRoleAssign(Protocol.RoleAssignMessage message, SessionId from)
    {
        // 역할은 호스트만 정할 수 있다
        if (IsHostSession(from) == false)
        {
            Debug.LogWarning($"호스트가 아닌 세션({from})이 보낸 역할 배정을 무시함");
            return;
        }

        commanderSessions.Clear();
        if (message.commanderSessions == null)
        {
            return;
        }
        foreach (int value in message.commanderSessions)
        {
            SessionId session = (SessionId)value;
            // 이 매치에 없는 세션은 무시한다
            if (sessionIdList != null && sessionIdList.Contains(session))
            {
                commanderSessions.Add(session);
            }
        }
        Debug.Log($"지시자 역할 배정 수신: {string.Join(", ", commanderSessions)} (나는 {(AmICommander() ? "지시자" : "수행자")})");

        // 게임 중에 바뀐 역할(재접속, 탈주)은 캐릭터와 시점에 바로 반영한다. 게임 씬 전이면 SetPlayerInfo가 반영한다
        if (WorldManager.Inst != null)
        {
            WorldManager.Inst.ApplyCommanderRoles();
        }
    }
    #endregion

    // 서버로 게임 결과 전송
    // 서버에서 각 클라이언트가 보낸 결과를 종합
    public void MatchGameOver(Stack<SessionId> record)
    {
        if (nowModeType == MatchModeType.OneOnOne)
        {
            matchGameResult = OneOnOneRecord(record);
        }
        else if (nowModeType == MatchModeType.Melee)
        {
            matchGameResult = MeleeRecord(record);
        }
        else if (nowModeType == MatchModeType.TeamOnTeam)
        {
            matchGameResult = TeamRecord(record);
        }
        else
        {
            Debug.LogError("게임 결과 종합 실패 - 알수없는 매치모드타입입니다.\n" + nowModeType);
            return;
        }

        //MatchResultUI.GetInstance().SetGameResult(matchGameResult);
        GameSceneManager.GetInstance().ShowResultBase();
        LoadResultUI.GetInstance().LoadResultBGM();
        LoadResultUI.GetInstance().LoadResultImg();
        LoadResultUI.GetInstance().LoadEff();
        LoadResultUI.GetInstance().LoadUserName(matchGameResult);


        RemoveAISessionInGameResult();
    }

    private void RemoveAISessionInGameResult()
    {
        string str = string.Empty;
        List<SessionId> aiSession = new List<SessionId>();
        if (matchGameResult.m_winners != null)
        {
            str += "승자 : ";
            foreach (var tmp in matchGameResult.m_winners)
            {
                if (tmp < SessionId.Reserve)
                {
                    aiSession.Add(tmp);
                }
                else
                {
                    str += tmp + " : ";
                }
            }
            str += "\n";
            matchGameResult.m_winners.RemoveAll(aiSession.Contains);
        }

        aiSession.Clear();
        if (matchGameResult.m_losers != null)
        {
            str += "패자 : ";
            foreach (var tmp in matchGameResult.m_losers)
            {
                if (tmp < SessionId.Reserve)
                {
                    aiSession.Add(tmp);
                }
                else
                {
                    str += tmp + " : ";
                }
            }
            str += "\n";
            matchGameResult.m_losers.RemoveAll(aiSession.Contains);
        }

        aiSession.Clear();
        if (matchGameResult.m_draws != null)
        {
            str += "무승부 : ";
            foreach (var tmp in matchGameResult.m_draws)
            {
                if (tmp < SessionId.Reserve)
                {
                    aiSession.Add(tmp);
                }
                else
                {
                    str += tmp + " : ";
                }
            }
            str += "\n";
            matchGameResult.m_draws.RemoveAll(aiSession.Contains);
        }
        Debug.Log(str);
    }


    // 1:1 게임 결과
    // 팀전처럼 이긴 팀(골 판정, 상대 이탈)을 기준으로 나누고, 해당하지 않는 목록은 null로 보낸다
    private MatchGameResult OneOnOneRecord(Stack<SessionId> record)
    {
        MatchGameResult nowGameResult = TeamRecord(record);
        if (nowGameResult.m_draws.Count > 0)
        {
            nowGameResult.m_winners = null;
            nowGameResult.m_losers = null;
        }
        else
        {
            nowGameResult.m_draws = null;
        }
        return nowGameResult;
    }

    // 개인전 게임 결과
    private MatchGameResult MeleeRecord(Stack<SessionId> record)
    {
        MatchGameResult nowGameResult = new MatchGameResult();
        nowGameResult.m_draws = null;
        nowGameResult.m_losers = null;
        nowGameResult.m_winners = new List<SessionId>();
        int size = record.Count;
        for (int i = 0; i < size; ++i)
        {
            nowGameResult.m_winners.Add(record.Pop());
        }

        return nowGameResult;
    }

    // 팀전 게임 결과
    private MatchGameResult TeamRecord(Stack<SessionId> record)
    {
        //var winnerSession = record.Pop();
        //var teamNumber = GetTeamInfo(winnerSession);
        Team victoryTeam = Gamemanager.Inst.VictoryTeam;
        var teamNumber = ConvertEnumToTeamNumber(victoryTeam);

        MatchGameResult nowGameResult = new MatchGameResult();
        nowGameResult.m_draws = new List<SessionId>();
        nowGameResult.m_losers = new List<SessionId>();
        nowGameResult.m_winners = new List<SessionId>();

        foreach (var user in gameRecords)
        {
            if (user.Value.m_teamNumber == teamNumber)
            {
                nowGameResult.m_winners.Add(user.Key);
            }
            else if(teamNumber == -1)
            {
                nowGameResult.m_draws.Add(user.Key);
            }
            else
            {
                nowGameResult.m_losers.Add(user.Key);
            }
        }

        return nowGameResult;
    }

    // 호스트에서 보낸 세션리스트로 갱신
    public void SetPlayerSessionList(List<SessionId> sessions)
    {
        sessionIdList = sessions;
    }

    // 서버로 데이터 패킷 전송
    // 서버에서는 이 패킷을 받아 모든 클라이언트(패킷 보낸 클라이언트 포함)로 브로드캐스팅 해준다.
    public void SendDataToInGame<T>(T msg)
    {
        var byteArray = DataParser.DataToJsonData<T>(msg);
        if (IsOfflineMode)
        {
            // 싱글 테스트 모드: 서버로 보내지 않고, 서버가 보낸 사람에게도 되돌려 주는 것처럼 로컬 수신 경로로 넣는다
            EnqueueOfflineRelay(byteArray);
            return;
        }
        // 연결이 끊긴 뒤에 보내면 SDK가 매번 "Not connected" 예외를 낸다
        if (!isConnectInGameServer) return;
        Backend.Match.SendDataToInGameRoom(byteArray);
    }

    private void ProcessSessionOffline(SessionId sessionId, string nickName)
    {
        SetSessionOffline(sessionId, true);
        // 팀에 접속한 수행자가 남지 않으면 호스트가 그 팀 지시자를 수행자로 바꾼다
        if (isHost && IsInGameScene() && ReleaseCommandersWithoutPerformer())
        {
            SendCurrentRoles();
        }

        if (hostSession.Equals(sessionId))
        {
            // 호스트 연결 대기를 띄움
            GameSceneManager.GetInstance().SetHostWaitBoard();
        }
        else
        {
            // 호스트가 아니면 단순히 UI 만 띄움
            GameSceneManager.GetInstance().SetExitBoard(nickName);
        }
    }

    private void ProcessSessionOnline(SessionId sessionId, string nickName)
    {
        SetSessionOffline(sessionId, false);
        GameSceneManager.GetInstance().SetReconnectBoard(nickName);
        // 호스트가 아니면 아무 작업 안함 (호스트가 해줌)
        if (isHost)
        {
            // 재접속 한 클라이언트가 인게임 씬에 접속하기 전 게임 정보값을 전송 시 nullptr 예외가 발생하므로 조금
            // 2초정도 기다린 후 게임 정보 메시지를 보냄
            Invoke("SendGameSyncMessage", 2.0f);
        }
    }

    // Invoke로 실행됨
    private void SendGameSyncMessage()
    {
        // 역할을 먼저 보낸다: 재접속한 클라이언트는 역할 정보가 없을 수 있고, 캐릭터 수가 맞아야 위치 싱크가 맞는다
        // (새 호스트가 된 경우에는 이전 호스트가 나가 팀에 수행자가 없어졌는지도 확인한다)
        if (IsInGameScene())
        {
            ReleaseCommandersWithoutPerformer();
            SendCurrentRoles();
        }

        // 현재 게임 상황 (위치, hp 등등...)
        var message = WorldManager.Inst.GetNowGameState(hostSession);
        SendDataToInGame(message);
    }

    private void SetAIPlayer()
    {
        int aiCount = numOfClient - sessionIdList.Count;
        int numOfTeamOne = 0;
        int numOfTeamTwo = 0;

        Debug.Log("AI 플레이어 설정 : aiCount : " + aiCount);

        if (nowModeType == MatchModeType.TeamOnTeam)
        {
            foreach (var tmp in gameRecords)
            {
                if (tmp.Value.m_teamNumber == 0)
                {
                    numOfTeamOne += 1;
                }
                else
                {
                    numOfTeamTwo += 1;
                }
            }
        }
        int index = 0;
        for (int i = 0; i < aiCount; ++i)
        {
            MatchUserGameRecord aiRecord = new MatchUserGameRecord();
            aiRecord.m_nickname = "AIPlayer" + index;
            aiRecord.m_sessionId = (SessionId)index;
            aiRecord.m_numberOfMatches = 0;
            aiRecord.m_numberOfWin = 0;
            aiRecord.m_numberOfDefeats = 0;
            aiRecord.m_numberOfDraw = 0;
            Debug.Log($"?? aiRecord.m_nickname: {aiRecord.m_nickname}");
            Debug.Log($"?? aiRecord.m_sessionId: {aiRecord.m_sessionId}");
            Debug.Log($"?? aiRecord.m_numberOfMatches: {aiRecord.m_numberOfMatches}");

            if (nowMatchType == MatchType.MMR)
            {
                aiRecord.m_mmr = 1000;
            }
            else if (nowMatchType == MatchType.Point)
            {
                aiRecord.m_points = 1000;
            }

            if (nowModeType == MatchModeType.TeamOnTeam)
            {
                if (numOfTeamOne > numOfTeamTwo)
                {
                    aiRecord.m_teamNumber = 1;
                    numOfTeamTwo += 1;
                }
                else
                {
                    aiRecord.m_teamNumber = 0;
                    numOfTeamOne += 1;
                }
            }
            gameRecords.Add((SessionId)index, aiRecord);
            sessionIdList.Add((SessionId)index);
            index += 1;
        }
    }

    public bool PrevGameMessage(byte[] BinaryUserData, SessionId from)
    {
        Protocol.Message msg = DataParser.ReadJsonData<Protocol.Message>(BinaryUserData);
        if (msg == null)
        {
            return false;
        }

        // 게임 설정 사전 작업 패킷 검사 
        switch (msg.type)
        {
            case Protocol.Type.AIPlayerInfo:
                Protocol.AIPlayerInfo aiPlayerInfo = DataParser.ReadJsonData<Protocol.AIPlayerInfo>(BinaryUserData);
                ProcessAIDate(aiPlayerInfo);
                return true;
            case Protocol.Type.LoadRoomScene:
                Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Ready);
                if (IsHost() == true)
                {
                    Debug.Log("5초 후 게임 씬 전환 메시지 송신");
                    Invoke("SendChangeGameScene", 5f);
                }
                return true;
            case Protocol.Type.LoadGameScene:
                Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Start);
                return true;
            case Protocol.Type.RoleAssign:
                ProcessRoleAssign(DataParser.ReadJsonData<Protocol.RoleAssignMessage>(BinaryUserData), from);
                return true;
        }
        return false;
    }

    private void ProcessAIDate(Protocol.AIPlayerInfo aIPlayerInfo)
    {
        MatchInGameSessionEventArgs args = new MatchInGameSessionEventArgs();
        args.GameRecord = aIPlayerInfo.GetMatchRecord();

        ProcessMatchInGameAccess(args);
    }
}
