using System.Collections.Generic;
using UnityEngine;
using BackEnd;
using BackEnd.Tcp;
using Protocol;

/*
 * 개발용 싱글 테스트 모드 (SingleTest 씬 전용)
 * 뒤끝 서버를 초기화하거나 접속하지 않고, 1인 매치 정보로 GameScene을 실행한다
 * 인게임 송신(SendDataToInGame)은 서버로 보내지 않고 같은 수신 경로(HandleMatchRelay)로 되돌린다
 *  - 서버는 보낸 클라이언트에게도 그대로 브로드캐스팅하므로, 그 에코를 로컬에서 대신하는 것이다
 * 서버 결과 업로드(MatchEnd), 인게임 서버 종료(LeaveGameServer)는 하지 않는다
 * 에디터와 Development Build에서만 켤 수 있다. 정식 빌드에서 IsOfflineMode는 항상 false다
 */
public partial class BackEndMatchManager : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const string OFFLINE_NICKNAME = "SingleTest";
    private const int OFFLINE_TEAM_NUMBER = 0;  // RedTeam

    public bool IsOfflineMode { get; private set; } = false;

    // 서버에 접속하지 않아 SDK가 주는 세션 ID가 없다
    // 로컬 수신 이벤트의 송신자(SessionInfo.Local, 세션 ID None)와 같은 값을 내 세션으로 쓴다
    private SessionId offlineSessionId = SessionId.None;
    private Queue<byte[]> offlineRelayQueue = null;

    public void StartOfflineMatch()
    {
        if (isConnectMatchServer || isConnectInGameServer)
        {
            Debug.LogError("서버에 접속한 상태에서는 싱글 테스트 모드를 시작할 수 없습니다.");
            return;
        }

        offlineSessionId = SessionInfo.Local.SessionId;

        MatchUserGameRecord record = new MatchUserGameRecord();
        record.m_sessionId = offlineSessionId;
        record.m_nickname = OFFLINE_NICKNAME;
        record.m_isSuperGamer = true;
        record.m_teamNumber = OFFLINE_TEAM_NUMBER;

        sessionIdList = new List<SessionId> { offlineSessionId };
        gameRecords = new Dictionary<SessionId, MatchUserGameRecord> { { offlineSessionId, record } };
        hostSession = offlineSessionId;
        isHost = true;
        localQueue = new Queue<KeyMessage>();
        offlineRelayQueue = new Queue<byte[]>();
        nowModeType = MatchModeType.TeamOnTeam;

        IsOfflineMode = true;
        Debug.Log($"싱글 테스트 모드 시작 (세션: {offlineSessionId}, 닉네임: {OFFLINE_NICKNAME}, 팀: {OFFLINE_TEAM_NUMBER})");
    }

    // 내 세션 ID. 정식 매치에서는 SDK 값을 그대로 반환한다
    public SessionId GetMySessionId()
    {
        if (IsOfflineMode)
        {
            return offlineSessionId;
        }
        return Backend.Match.GetMySessionId();
    }

    private void EnqueueOfflineRelay(byte[] data)
    {
        if (offlineRelayQueue == null || data == null)
        {
            return;
        }
        offlineRelayQueue.Enqueue(data);
    }

    // PollingCoroutine에서 호출. 처리 중에 새로 쌓인 메시지는 다음 폴링에서 처리한다
    private void FlushOfflineRelay()
    {
        if (offlineRelayQueue == null)
        {
            return;
        }

        int count = offlineRelayQueue.Count;
        for (int i = 0; i < count; ++i)
        {
            MatchRelayEventArgs args = new MatchRelayEventArgs();
            args.From = SessionInfo.Local;
            args.BinaryUserData = offlineRelayQueue.Dequeue();
            args.ErrInfo = ErrorCode.Success;
            HandleMatchRelay(args);
        }
    }
#else
    public bool IsOfflineMode => false;

    public SessionId GetMySessionId()
    {
        return Backend.Match.GetMySessionId();
    }

    private void EnqueueOfflineRelay(byte[] data) { }

    private void FlushOfflineRelay() { }
#endif
}
