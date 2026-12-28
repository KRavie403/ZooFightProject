using System.Collections.Generic;
using BackEnd.Tcp;
using UnityEngine;

/*
 * 샌드박스 모드에서 빈자리를 채운 AI 플레이어 한 명의 판단 (WorldManager.SpawnPlayer가 AI 세션의 캐릭터에 붙인다)
 * - 호스트의 클라이언트에서만 움직인다. 다른 클라이언트는 호스트가 보낸 위치를 따라간다. 호스트가 바뀌면 새 호스트가 이어받는다
 * - 사람의 키 입력처럼 PlayerController의 AxisX/AxisY, 달리기, 몸 방향만 정한다.
 *   이동 속도, 충돌, 블록 밀기, 스태미나, 기절은 사람과 같은 PlayerController 코드가 처리한다
 *
 * 한 팀에서 한 명(운반 담당)이 팀 블록을 골대까지 밀고, 나머지는 길을 막는 일반 블록을 치운다.
 * 판단 순서: 팀 블록을 밀 길 계산 → 막는 블록 확인 → 밀 자리로 이동 → 밀기 → 결과 확인 → 다시 계산
 */
public class SandboxAIPlayer : MonoBehaviour
{
    private const float THINK_INTERVAL = 0.2f;
    private const float PLAN_INTERVAL = 1.0f;
    private const float REPATH_INTERVAL = 1.0f;
    private const float TURN_SPEED = 540.0f;
    // 이 시간 동안 거의 움직이지 못하면 막힌 것으로 본다
    private const float STUCK_TIME = 0.8f;
    private const float STUCK_DISTANCE = 0.12f;
    // 실패한 행동을 다시 시도하지 않는 시간
    private const float FAIL_MEMORY = 8.0f;
    // 밀던 블록이 목표 위치에서 이만큼 안에 들어오면 다 민 것으로 본다
    private const float PUSH_DONE = 0.03f;
    // 치우기로 한 블록까지 돌아가는 동안 다른 블록으로 마음을 바꾸지 않는 시간
    private const float CLEAR_COMMIT = 25.0f;
    private const float RUN_START_SP = 0.5f;
    private const float RUN_STOP_SP = 0.12f;

    private enum Mode { Idle, Walk, Push }

    // 같은 팀 AI가 나눠 쓰는 정보
    private class TeamState
    {
        public SandboxAIPlayer carrier;
        public SandboxAIMap.TeamPlan plan;
        public float planTime = -10.0f;
        public float humanPushTime = -10.0f;
        public readonly Dictionary<BlockObject, float> bannedBlocks = new Dictionary<BlockObject, float>();
    }

    private static readonly Dictionary<Team, TeamState> teamStates = new Dictionary<Team, TeamState>();
    private static readonly List<SandboxAIPlayer> actives = new List<SandboxAIPlayer>();

    private PlayerController player;
    private SessionId session;

    private Mode mode = Mode.Idle;
    private float nextThinkTime = 0.0f;

    // 이동
    private readonly List<Vector3> path = new List<Vector3>();
    private int pathIndex = 0;
    private Vector3 destination;
    private float pathTime = -10.0f;
    private Vector3 stuckPos;
    private float stuckTimer = 0.0f;
    private int stuckCount = 0;
    private float sidestepEndTime = 0.0f;
    private Vector3 sidestepDir;

    // 밀기
    private BlockObject pushBlock;
    private Vector3 pushDir;
    private float pushTarget;       // 밀 방향 축에서 블록 중심이 가야 할 위치
    private bool isPushContact = false;
    private float pushStartPos;
    private float pushCommitEndTime = 0.0f;

    // 실패한 행동 (블록과 방향) → 다시 시도할 수 있는 시각
    private readonly Dictionary<(BlockObject, int), float> failedPushes = new Dictionary<(BlockObject, int), float>();

    /// <summary>지금 하는 일 (확인용)</summary>
    public string Status { get; private set; } = "";
    public bool IsCarrier => GetTeamState().carrier == this;

    public void Initialize(SessionId aiSession)
    {
        session = aiSession;
        player = GetComponent<PlayerController>();
        // 조종을 넘겨받기 전 프레임에 원점(받은 적 없는 네트워크 위치)으로 끌려가지 않게 한다
        player.curNetPos = transform.position;
    }

    private void OnEnable() { actives.Add(this); }

    private void OnDisable()
    {
        actives.Remove(this);
        // 마지막 AI가 사라지면(씬 종료) 팀 정보도 지운다
        if (actives.Count == 0) teamStates.Clear();
    }

    private TeamState GetTeamState()
    {
        if (!teamStates.TryGetValue(player.myTeam, out TeamState state))
        {
            state = new TeamState();
            teamStates[player.myTeam] = state;
        }
        return state;
    }

    private void Update()
    {
        if (player == null) return;

        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        bool isMine = match != null && match.IsHost();
        player.SetAIControl(isMine, session);
        if (!isMine) return;

        // 사람과 같이 게임이 시작된 뒤부터 승패가 정해질 때까지만 움직인다
        // 블록이 다 놓이기 전에는 길을 잘못 찾으므로 기다린다
        if (Gamemanager.Inst.GetGameState() != Gamemanager.GameState.InGame || Gamemanager.Inst.IsGameEnd
            || BlockManager.instance == null || !BlockManager.instance.IsMapReady)
        {
            Stop("대기");
            return;
        }
        // 기절, 넉백, 쓰러짐 중에는 판단을 멈추고, 풀리면 처음부터 다시 판단한다
        if (!player.CanControlMove)
        {
            Stop("행동 불가");
            return;
        }

        if (Time.time >= nextThinkTime)
        {
            nextThinkTime = Time.time + THINK_INTERVAL;
            Think();
        }
        Act();
    }

    #region 판단
    private void Think()
    {
        TeamState team = GetTeamState();
        BlockObject teamBlock = Gamemanager.Inst.GetTeamBlock(player.myTeam);
        if (teamBlock == null || !VictoryDecision.TryGetGoalBounds(player.myTeam, out Bounds goal))
        {
            Stop("팀 블록이나 골대 없음");
            return;
        }

        CheckHumanPush(team, teamBlock);
        SelectCarrier(team, teamBlock);

        // 사람이 팀 블록을 맡으면 AI는 손을 뗀다
        if (pushBlock == teamBlock && team.carrier != this) Stop("운반 양보");

        // 미는 중에는 끝나거나 실패할 때까지 그대로 민다
        if (mode == Mode.Push && isPushContact) return;
        // 멀리 돌아가는 동안 계획이 바뀌어 왔다 갔다 하지 않게, 치우러 가던 블록은 끝까지 치운다
        if (mode == Mode.Push && pushBlock != teamBlock && Time.time < pushCommitEndTime) return;

        if (team.plan == null || Time.time - team.planTime > PLAN_INTERVAL)
        {
            team.planTime = Time.time;
            Vector3 pusher = team.carrier != null ? team.carrier.transform.position : transform.position;
            team.plan = SandboxAIMap.PlanTeamBlock(teamBlock, goal, pusher, block => IsRemembered(team.bannedBlocks, block),
                dir => team.carrier != null && team.carrier.IsPushFailed(teamBlock, dir));
        }
        if (team.plan == null)
        {
            // 치울 수 없던 블록 때문에 길이 없으면 잊고 다시 찾는다
            team.bannedBlocks.Clear();
            Stop("길 없음");
            return;
        }

        if (team.carrier == this)
        {
            ThinkCarrier(team, teamBlock);
        }
        else
        {
            ThinkHelper(team, teamBlock);
        }
    }

    // 사람 팀원이 팀 블록을 밀고 있으면 AI는 운반을 맡지 않는다
    private void CheckHumanPush(TeamState team, BlockObject teamBlock)
    {
        Vector3 pos = teamBlock.GetGrabBounds().center;
        foreach (PlayerController other in GetOtherPlayers())
        {
            if (other.IsAIControlled || other.myTeam != player.myTeam) continue;
            Vector3 toBlock = Flat(pos - other.transform.position);
            // 블록에 붙어서 블록 쪽으로 걷고 있거나, 블록을 잡고 있으면
            if (toBlock.magnitude > 1.0f) continue;
            if (other.isGrab || Vector3.Dot(other.GetMoveIntent(), toBlock.normalized) > 0.7f) team.humanPushTime = Time.time;
        }
    }

    private void SelectCarrier(TeamState team, BlockObject teamBlock)
    {
        if (Time.time - team.humanPushTime < 2.0f)
        {
            team.carrier = null;
            return;
        }
        // 팀 블록을 밀러 벽을 돌아가는 동안에는 잠시 멀어져도 바꾸지 않는다
        SandboxAIPlayer current = team.carrier;
        if (current != null && current.isActiveAndEnabled && current.player.CanControlMove
            && current.mode == Mode.Push && current.pushBlock == teamBlock) return;

        SandboxAIPlayer best = null;
        float bestDist = float.MaxValue;
        foreach (SandboxAIPlayer ai in actives)
        {
            if (ai.player == null || ai.player.myTeam != player.myTeam || !ai.player.CanControlMove) continue;
            float dist = FlatDistance(ai.transform.position, teamBlock.transform.position);
            // 지금 담당이 조금 더 멀어도 바꾸지 않는다 (둘이 번갈아 맡지 않게)
            if (ai == team.carrier) dist -= 3.0f;
            if (dist < bestDist)
            {
                bestDist = dist;
                best = ai;
            }
        }
        team.carrier = best;
    }

    private void ThinkCarrier(TeamState team, BlockObject teamBlock)
    {
        if (team.plan.steps.Count == 0)
        {
            Stop("골대 도착");
            return;
        }
        SandboxAIMap.PushStep step = team.plan.steps[0];

        // 다음 구간의 첫 칸이 막혀 있으면 먼저 치운다. 팀 블록을 그 앞에 붙이면 막는 블록을 밀 때 설 자리가 없어진다
        if (team.plan.steps.Count > 1 && TryClearNextStep(team, team.plan.steps[1])) return;

        // 이번 구간(미는 길과 설 자리)을 막는 블록이 있으면, 그 앞까지 밀 수 있는 만큼은 먼저 민다
        float limit = Along(step.to, step.dir);
        BlockObject blocker = null;
        foreach (BlockObject block in team.plan.obstacles)
        {
            if (block == null) continue;
            Bounds b = block.GetGrabBounds();
            Bounds stand = new Bounds(step.from - step.dir, Vector3.one);
            Bounds lane = new Bounds(step.from, Vector3.one);
            lane.Encapsulate(new Bounds(step.to, Vector3.one));
            if (SandboxAIMap.Overlaps(stand, b))
            {
                blocker = block;
                limit = Along(step.from, step.dir);
                break;
            }
            if (SandboxAIMap.Overlaps(lane, b))
            {
                float edge = Along(b.center, step.dir) - Mathf.Abs(Vector3.Dot(b.extents, step.dir));
                // 막는 블록 앞에 설 자리를 한 칸 남긴다
                float reach = Mathf.Floor(edge - 1.5f + 0.1f) + 0.5f;
                if (reach < limit)
                {
                    limit = reach;
                    blocker = block;
                }
            }
        }

        if (limit - Along(teamBlock.GetGrabBounds().center, step.dir) > 0.3f && !IsPushFailed(teamBlock, DirIndex(step.dir)))
        {
            StartPush(teamBlock, step.dir, limit, "팀 블록 운반");
            return;
        }
        if (blocker != null)
        {
            // 도와주는 AI가 치우고 있으면 기다린다. 아직 나보다 많이 멀면 내가 치운다
            SandboxAIPlayer worker = FindWorker(blocker);
            Vector3 blockerPos = blocker.transform.position;
            if (worker != null && worker != this && (worker.isPushContact
                || FlatDistance(worker.transform.position, blockerPos) < FlatDistance(transform.position, blockerPos) + 2.0f))
            {
                Stop("길이 열리기를 기다림");
                return;
            }
            if (TryClear(team, blocker)) return;
            team.bannedBlocks[blocker] = Time.time + FAIL_MEMORY;
        }
        // 밀지 못했으면 바로 다시 계산한다
        team.planTime = -10.0f;
    }

    // 다음 구간의 첫 칸을 막는 블록을 치우거나, 동료가 치우기를 기다린다. 치울 수 없으면 false
    private bool TryClearNextStep(TeamState team, SandboxAIMap.PushStep next)
    {
        Bounds first = new Bounds(next.from + next.dir, Vector3.one);
        foreach (BlockObject block in team.plan.obstacles)
        {
            if (block == null || !SandboxAIMap.Overlaps(first, block.GetGrabBounds())) continue;
            if (FindWorker(block) != null)
            {
                Stop("길이 열리기를 기다림");
                return true;
            }
            return TryClear(team, block);
        }
        return false;
    }

    private void ThinkHelper(TeamState team, BlockObject teamBlock)
    {
        // 치우러 가던 블록이 아직 길을 막고 있으면 계속한다
        if (mode != Mode.Idle && pushBlock != null && team.plan.obstacles.Contains(pushBlock)
            && (isPushContact || FindWorker(pushBlock) == null)) return;

        foreach (BlockObject block in team.plan.obstacles)
        {
            if (block == null || FindWorker(block) != null) continue;
            // 도착하기 전에 운반 담당이 치울 만큼 먼 곳은 가지 않는다
            if (FlatDistance(block.transform.position, transform.position) > 15.0f) continue;
            if (TryClear(team, block)) return;
        }

        // 할 일이 없으면 길을 막지 않는 곳에서 팀 블록을 따라간다
        pushBlock = null;
        if (IsWaitingSpot(transform.position, team, teamBlock))
        {
            Stop("따라가며 대기");
            return;
        }
        if (mode == Mode.Walk && IsWaitingSpot(destination, team, teamBlock)) return;
        float best = float.MaxValue;
        Vector3 spot = transform.position;
        for (int i = 0; i < 24; i++)
        {
            float radius = i % 2 == 0 ? 2.5f : 3.5f;
            Vector3 p = teamBlock.transform.position + Quaternion.Euler(0, i * 15.0f, 0) * Vector3.forward * radius;
            p.y = transform.position.y;
            float dist = FlatDistance(p, transform.position);
            if (dist < best && IsWaitingSpot(p, team, teamBlock) && SandboxAIMap.CanStand(p))
            {
                best = dist;
                spot = p;
            }
        }
        if (best < float.MaxValue) WalkTo(spot, "팀 블록 따라가기");
        else Stop("대기할 곳 없음");
    }

    private bool IsWaitingSpot(Vector3 p, TeamState team, BlockObject teamBlock)
    {
        float dist = FlatDistance(p, teamBlock.transform.position);
        if (dist < 1.8f || dist > 5.0f) return false;
        Bounds body = new Bounds(p, new Vector3(0.7f, 1.0f, 0.7f));
        foreach (Bounds area in team.plan.reserved)
        {
            if (SandboxAIMap.Overlaps(area, body)) return false;
        }
        foreach (SandboxAIPlayer ai in actives)
        {
            if (ai != this && FlatDistance(ai.mode == Mode.Walk ? ai.destination : ai.transform.position, p) < 0.8f) return false;
        }
        return true;
    }

    private SandboxAIPlayer FindWorker(BlockObject block)
    {
        foreach (SandboxAIPlayer ai in actives)
        {
            if (ai != this && ai.mode != Mode.Idle && ai.pushBlock == block) return ai;
        }
        return null;
    }

    private bool TryClear(TeamState team, BlockObject block)
    {
        if (!SandboxAIMap.FindClearPush(block, team.plan, transform.position, IsPushFailed, out int dir, out float distance)) return false;
        Vector3 d = SandboxAIMap.Dirs[dir];
        return StartPush(block, d, Along(block.GetGrabBounds().center, d) + distance, "막는 블록 치우기");
    }
    #endregion

    #region 행동
    private void Act()
    {
        if (Time.time < sidestepEndTime)
        {
            MoveToward(sidestepDir, false);
            return;
        }
        switch (mode)
        {
            case Mode.Walk:
                // 걷는 동안 블록이 옮겨질 수 있으므로 길을 주기적으로 다시 찾는다 (SetDestination이 간격을 지킨다)
                if (!SetDestination(destination)) Stop("갈 수 없음");
                else if (FollowPath()) Stop("도착");
                break;
            case Mode.Push:
                ActPush();
                break;
            default:
                Halt();
                break;
        }
    }

    private void Stop(string status)
    {
        mode = Mode.Idle;
        pushBlock = null;
        isPushContact = false;
        Status = status;
        Halt();
    }

    private void Halt()
    {
        player.AxisX = 0.0f;
        player.AxisY = 0.0f;
        player.SetRunning(false);
        stuckTimer = 0.0f;
        stuckPos = transform.position;
    }

    private void WalkTo(Vector3 target, string status)
    {
        Status = status;
        mode = Mode.Walk;
        if (!SetDestination(target)) Stop("갈 수 없음");
    }

    // 이미 같은 곳으로 가는 중이면 길을 그대로 쓴다
    private bool SetDestination(Vector3 target)
    {
        if (path.Count > 0 && (target - destination).sqrMagnitude < 0.01f && Time.time - pathTime < REPATH_INTERVAL) return true;

        destination = target;
        pathTime = Time.time;
        pathIndex = 0;
        List<Vector3> avoid = new List<Vector3>();
        foreach (PlayerController other in GetOtherPlayers())
        {
            avoid.Add(other.transform.position);
        }
        if (!SandboxAIMap.FindPath(transform.position, target, avoid, path, out _))
        {
            path.Clear();
            return false;
        }
        // 몸이 들어가지 않는 자리면 설 수 있는 가장 가까운 곳에서 멈춘다
        if (SandboxAIMap.FitsBody(target)) path.Add(target);
        return true;
    }

    // 길을 따라 걷는다. 도착하면 true
    private bool FollowPath()
    {
        while (pathIndex < path.Count)
        {
            Vector3 to = Flat(path[pathIndex] - transform.position);
            bool isLast = pathIndex == path.Count - 1;
            if (to.magnitude > (isLast ? 0.06f : 0.1f))
            {
                MoveToward(to.normalized, to.magnitude > 1.0f || !isLast);
                CheckStuck();
                return false;
            }
            pathIndex++;
        }
        Halt();
        stuckCount = 0;
        return true;
    }

    private void MoveToward(Vector3 dir, bool canRun)
    {
        Turn(dir);
        // 몸이 아직 다 돌지 않았어도 가려는 방향으로 걷는다 (사람이 대각선 키를 누르는 것과 같다)
        Vector3 local = Quaternion.Inverse(transform.rotation) * dir;
        player.AxisX = local.x;
        player.AxisY = local.z;
        SetRun(canRun);
    }

    private void Turn(Vector3 dir)
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), TURN_SPEED * Time.deltaTime);
    }

    // 스태미나가 바닥나면 탈진하므로 조금 남기고 걷다가, 어느 정도 차면 다시 달린다
    private void SetRun(bool canRun)
    {
        float sp = player.MaxSP > 0.0f ? player.CurSP / player.MaxSP : 0.0f;
        player.SetRunning(canRun && sp > (player.GetIsRunning() ? RUN_STOP_SP : RUN_START_SP));
    }

    // 벽이나 다른 캐릭터에 막혀 나아가지 못하면 옆으로 비키고 길을 다시 찾는다
    private void CheckStuck()
    {
        if (FlatDistance(transform.position, stuckPos) > STUCK_DISTANCE)
        {
            stuckPos = transform.position;
            stuckTimer = 0.0f;
            return;
        }
        stuckTimer += Time.deltaTime;
        if (stuckTimer < STUCK_TIME) return;

        stuckTimer = 0.0f;
        stuckCount++;
        path.Clear();
        if (stuckCount >= 4)
        {
            stuckCount = 0;
            FailPush();
            return;
        }
        Vector3 to = Flat(destination - transform.position);
        Vector3 side = Vector3.Cross(Vector3.up, to.sqrMagnitude > 0.001f ? to.normalized : transform.forward);
        sidestepDir = Random.value < 0.5f ? side : -side;
        sidestepEndTime = Time.time + 0.35f;
    }

    private bool StartPush(BlockObject block, Vector3 dir, float target, string status)
    {
        if (mode == Mode.Push && pushBlock == block && pushDir == dir)
        {
            pushTarget = target;
            Status = status;
            return true;
        }
        path.Clear();
        if (!SetDestination(SandboxAIMap.GetPushStand(block.GetGrabBounds(), dir)))
        {
            RememberFail(block, dir);
            return false;
        }
        mode = Mode.Push;
        pushBlock = block;
        pushDir = dir;
        pushTarget = target;
        pushCommitEndTime = Time.time + CLEAR_COMMIT;
        isPushContact = false;
        stuckCount = 0;
        Status = status;
        return true;
    }

    private void ActPush()
    {
        if (pushBlock == null)
        {
            Stop("밀 블록 없음");
            return;
        }
        Bounds b = pushBlock.GetGrabBounds();
        Vector3 rel = Flat(transform.position - b.center);
        float gap = -Vector3.Dot(rel, pushDir) - Mathf.Abs(Vector3.Dot(b.extents, pushDir));
        float side = Mathf.Abs(Vector3.Dot(rel, Vector3.Cross(Vector3.up, pushDir)));

        if (!isPushContact)
        {
            Vector3 stand = SandboxAIMap.GetPushStand(b, pushDir);
            if (!SetDestination(stand))
            {
                FailPush();
                return;
            }
            if (!FollowPath()) return;
            // 자리에 도착했으면 블록 쪽으로 몸을 돌린 뒤 민다
            Turn(pushDir);
            if (Vector3.Angle(transform.forward, pushDir) > 2.0f) return;
            transform.rotation = Quaternion.LookRotation(pushDir, Vector3.up);
            isPushContact = true;
            pushStartPos = Along(b.center, pushDir);
            stuckTimer = 0.0f;
            return;
        }

        float pos = Along(b.center, pushDir);
        float remain = pushTarget - pos;
        if (remain <= PUSH_DONE)
        {
            EndPush("밀기 완료");
            return;
        }
        // 블록이 옮겨졌거나(다른 플레이어) 자리에서 벗어났으면 다시 자리를 잡는다
        if (gap > 0.8f || gap < -0.1f || side > 0.35f)
        {
            isPushContact = false;
            path.Clear();
            return;
        }

        transform.rotation = Quaternion.LookRotation(pushDir, Vector3.up);
        player.AxisX = 0.0f;
        player.AxisY = 1.0f;
        // 목표를 지나치지 않게 마지막에는 걷는다
        SetRun(remain > 0.4f);

        // 블록이 움직이는지 확인한다
        if (pos - pushStartPos > 0.05f)
        {
            pushStartPos = pos;
            stuckTimer = 0.0f;
            return;
        }
        stuckTimer += Time.deltaTime;
        if (stuckTimer < STUCK_TIME) return;
        // 거의 다 밀고 막힌 것은 성공으로 본다
        if (remain < 0.12f) EndPush("밀기 완료");
        else FailPush();
    }

    private void EndPush(string status)
    {
        TeamState team = GetTeamState();
        team.planTime = -10.0f;
        nextThinkTime = 0.0f;
        Stop(status);
    }

    private void FailPush()
    {
        if (mode == Mode.Push && pushBlock != null) RememberFail(pushBlock, pushDir);
        EndPush("실패, 다시 판단");
    }
    #endregion

    #region 실패 기억
    private void RememberFail(BlockObject block, Vector3 dir)
    {
        failedPushes[(block, DirIndex(dir))] = Time.time + FAIL_MEMORY * (block.myTeam == player.myTeam ? 0.5f : 1.0f);
    }

    private bool IsPushFailed(BlockObject block, int dir)
    {
        return failedPushes.TryGetValue((block, dir), out float until) && Time.time < until;
    }

    private static bool IsRemembered(Dictionary<BlockObject, float> memory, BlockObject block)
    {
        return memory.TryGetValue(block, out float until) && Time.time < until;
    }
    #endregion

    #region 계산
    private static int DirIndex(Vector3 dir)
    {
        return System.Array.IndexOf(SandboxAIMap.Dirs, dir);
    }

    private static float Along(Vector3 pos, Vector3 dir)
    {
        return Vector3.Dot(pos, dir);
    }

    private static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0.0f, v.z);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        return Flat(a - b).magnitude;
    }

    private IEnumerable<PlayerController> GetOtherPlayers()
    {
        if (WorldManager.Inst == null) yield break;
        foreach (PlayerController other in WorldManager.Inst.GetPlayerControllers())
        {
            if (other != null && other != player) yield return other;
        }
    }
    #endregion
}
