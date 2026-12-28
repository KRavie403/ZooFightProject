using System.Collections.Generic;
using UnityEngine;

/*
 * 샌드박스 AI가 함께 쓰는 맵 정보 (호스트에서만 쓴다)
 * - 벽과 블록의 실제 콜라이더 범위로 걸어갈 수 있는 칸을 만들고, 캐릭터가 걸어갈 길을 찾는다 (FindPath)
 * - 팀 블록을 골대까지 미는 순서를 찾는다 (PlanTeamBlock)
 * 위치만 읽고 계산한다. 블록과 캐릭터를 직접 옮기지 않는다
 */
public static class SandboxAIMap
{
    // 맵(60x40)과 골대 통로(z 40~43)를 덮는 범위
    private const float MIN_X = -1.0f;
    private const float MIN_Z = -1.0f;
    private const float WIDTH = 62.0f;
    private const float DEPTH = 46.0f;

    // 걸어갈 길을 찾는 격자
    private const float NAV_CELL = 0.25f;
    private const int NAV_W = (int)(WIDTH / NAV_CELL);
    private const int NAV_D = (int)(DEPTH / NAV_CELL);
    // 캐릭터 몸 반지름(0.2)에 여유를 더한 값. 장애물에서 이만큼 떨어져 걷는다
    private const float BODY_MARGIN = 0.25f;
    private const float NAV_REFRESH = 0.25f;

    // 팀 블록이 지나갈 길을 찾는 격자. 맵의 블록이 칸 중심(0.5)에 놓이는 것과 같다
    private const int PLAN_W = (int)WIDTH;
    private const int PLAN_D = (int)DEPTH;
    // 팀 블록과 다른 물체가 이보다 적게 겹치면 닿지 않은 것으로 본다
    private const float FIT_TOLERANCE = 0.06f;

    // 길 비용 (대략 걸리는 시간, 초)
    private const float PUSH_COST = 1.5f;
    private const float TURN_COST = 4.0f;
    private const float CLEAR_COST = 9.0f;

    private const float OBJECT_REFRESH = 2.0f;

    public static readonly Vector3[] Dirs = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

    /// <summary>팀 블록을 한 방향으로 계속 미는 구간</summary>
    public class PushStep
    {
        public Vector3 dir;
        public Vector3 from;
        public Vector3 to;
    }

    public class TeamPlan
    {
        public List<PushStep> steps = new List<PushStep>();
        // 팀 블록이 지나갈 칸과 밀 때 설 칸 (치운 블록을 여기에 두지 않는다)
        public List<Bounds> reserved = new List<Bounds>();
        // 길을 막고 있어 치워야 하는 블록 (가까운 순서)
        public List<BlockObject> obstacles = new List<BlockObject>();
    }

    private static readonly List<BlockObject> blocks = new List<BlockObject>();
    private static readonly List<Bounds> walls = new List<Bounds>();
    private static float nextObjectTime = 0.0f;
    private static int objectScene = 0;

    private static readonly bool[] navBlocked = new bool[NAV_W * NAV_D];
    private static float nextNavTime = 0.0f;

    #region 맵 정보
    /// <summary>
    /// 벽과 블록 목록을 새로 모은다. 씬이 바뀌었으면 바로, 아니면 OBJECT_REFRESH마다 모은다
    /// </summary>
    private static void RefreshObjects()
    {
        int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        if (scene == objectScene && Time.time < nextObjectTime && Time.time >= nextObjectTime - OBJECT_REFRESH)
        {
            return;
        }

        if (scene != objectScene || walls.Count == 0)
        {
            walls.Clear();
            foreach (Collider col in Object.FindObjectsOfType<Collider>())
            {
                // 바닥은 윗면이 0.5라 빠진다
                if (col.isTrigger || col.bounds.max.y < 0.8f || col.bounds.min.y > 1.3f) continue;
                // 맵 바깥벽(In)은 움직이지 않게 고정한 Rigidbody가 붙어 있으므로 벽으로 본다
                Rigidbody body = col.attachedRigidbody;
                if (body != null && body.constraints != RigidbodyConstraints.FreezeAll) continue;
                if (col.GetComponentInParent<BlockObject>() != null) continue;
                walls.Add(col.bounds);
            }
        }

        objectScene = scene;
        nextObjectTime = Time.time + OBJECT_REFRESH;
        nextNavTime = 0.0f;
        blocks.Clear();
        blocks.AddRange(Object.FindObjectsOfType<BlockObject>());
    }

    // 수평으로 겹친 깊이. 0 이하면 겹치지 않는다
    private static float OverlapDepth(Bounds a, Bounds b)
    {
        float x = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
        float z = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
        return Mathf.Min(x, z);
    }

    public static bool Overlaps(Bounds a, Bounds b)
    {
        return OverlapDepth(a, b) > FIT_TOLERANCE;
    }

    private static bool HitsWall(Bounds area)
    {
        foreach (Bounds wall in walls)
        {
            if (Overlaps(area, wall)) return true;
        }
        return false;
    }
    #endregion

    #region 걸어갈 길 찾기
    private static void RefreshNav()
    {
        RefreshObjects();
        if (Time.time < nextNavTime) return;
        nextNavTime = Time.time + NAV_REFRESH;

        System.Array.Clear(navBlocked, 0, navBlocked.Length);
        foreach (Bounds wall in walls)
        {
            MarkBlocked(wall);
        }
        foreach (BlockObject block in blocks)
        {
            if (block != null && block.isActiveAndEnabled) MarkBlocked(block.GetGrabBounds());
        }
    }

    private static void MarkBlocked(Bounds b)
    {
        int x0 = Mathf.Max(0, Mathf.CeilToInt((b.min.x - BODY_MARGIN - MIN_X) / NAV_CELL));
        int x1 = Mathf.Min(NAV_W - 1, Mathf.FloorToInt((b.max.x + BODY_MARGIN - MIN_X) / NAV_CELL));
        int z0 = Mathf.Max(0, Mathf.CeilToInt((b.min.z - BODY_MARGIN - MIN_Z) / NAV_CELL));
        int z1 = Mathf.Min(NAV_D - 1, Mathf.FloorToInt((b.max.z + BODY_MARGIN - MIN_Z) / NAV_CELL));
        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                navBlocked[z * NAV_W + x] = true;
            }
        }
    }

    private static Vector3 NavToWorld(int node, float y)
    {
        return new Vector3(MIN_X + node % NAV_W * NAV_CELL, y, MIN_Z + node / NAV_W * NAV_CELL);
    }

    /// <summary>
    /// pos에서 radius 안에 있는, 서 있을 수 있는 가장 가까운 격자점. 없으면 -1
    /// </summary>
    private static int NearestFreeNode(Vector3 pos, float radius)
    {
        int cx = Mathf.RoundToInt((pos.x - MIN_X) / NAV_CELL);
        int cz = Mathf.RoundToInt((pos.z - MIN_Z) / NAV_CELL);
        int r = Mathf.CeilToInt(radius / NAV_CELL);
        int best = -1;
        float bestDist = radius * radius;
        for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(NAV_D - 1, cz + r); z++)
        {
            for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(NAV_W - 1, cx + r); x++)
            {
                int node = z * NAV_W + x;
                if (navBlocked[node]) continue;
                Vector3 d = NavToWorld(node, pos.y) - pos;
                if (d.sqrMagnitude <= bestDist)
                {
                    bestDist = d.sqrMagnitude;
                    best = node;
                }
            }
        }
        return best;
    }

    /// <summary>
    /// 그 자리에 캐릭터가 서 있을 수 있는지
    /// </summary>
    public static bool CanStand(Vector3 pos)
    {
        RefreshNav();
        int node = NearestFreeNode(pos, NAV_CELL);
        return node >= 0;
    }

    /// <summary>
    /// 캐릭터 몸(반지름 0.2)이 벽이나 블록에 닿지 않고 정확히 그 자리에 설 수 있는지
    /// </summary>
    public static bool FitsBody(Vector3 pos)
    {
        RefreshNav();
        foreach (Bounds wall in walls)
        {
            if (TouchesBody(wall, pos)) return false;
        }
        foreach (BlockObject block in blocks)
        {
            if (block != null && block.isActiveAndEnabled && TouchesBody(block.GetGrabBounds(), pos)) return false;
        }
        return true;
    }

    private static bool TouchesBody(Bounds b, Vector3 pos)
    {
        float x = Mathf.Max(b.min.x - pos.x, 0.0f, pos.x - b.max.x);
        float z = Mathf.Max(b.min.z - pos.z, 0.0f, pos.z - b.max.z);
        return x * x + z * z < 0.21f * 0.21f;
    }

    private static readonly float[] navCost = new float[NAV_W * NAV_D];
    private static readonly int[] navFrom = new int[NAV_W * NAV_D];
    private static readonly MinHeap heap = new MinHeap();

    /// <summary>
    /// from에서 to까지 걸어갈 길을 찾는다. 길이 없으면 false.
    /// avoid의 캐릭터들 근처는 비싸게 쳐서, 돌아갈 수 있으면 돌아간다
    /// </summary>
    public static bool FindPath(Vector3 from, Vector3 to, List<Vector3> avoid, List<Vector3> path, out float length)
    {
        path.Clear();
        length = 0.0f;
        RefreshNav();

        int start = NearestFreeNode(from, 0.8f);
        int goal = NearestFreeNode(to, 0.4f);
        if (start < 0 || goal < 0) return false;

        for (int i = 0; i < navCost.Length; i++)
        {
            navCost[i] = float.MaxValue;
        }
        heap.Clear();
        navCost[start] = 0.0f;
        navFrom[start] = -1;
        heap.Push(start, 0.0f);

        int gx = goal % NAV_W, gz = goal / NAV_W;
        while (heap.Count > 0)
        {
            int node = heap.Pop(out float priority);
            if (node == goal) break;
            int nx = node % NAV_W, nz = node / NAV_W;
            if (priority > navCost[node] + Octile(nx - gx, nz - gz) + 0.01f) continue;

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int x = nx + dx, z = nz + dz;
                    if (x < 0 || z < 0 || x >= NAV_W || z >= NAV_D) continue;
                    int next = z * NAV_W + x;
                    if (navBlocked[next]) continue;
                    // 대각선은 양옆이 비어 있을 때만 지나간다 (블록 모서리에 걸리지 않게)
                    if (dx != 0 && dz != 0 && (navBlocked[nz * NAV_W + x] || navBlocked[z * NAV_W + nx])) continue;

                    float step = dx != 0 && dz != 0 ? 1.4142f : 1.0f;
                    if (avoid != null)
                    {
                        Vector3 p = NavToWorld(next, 0.0f);
                        foreach (Vector3 a in avoid)
                        {
                            float ax = a.x - p.x, az = a.z - p.z;
                            if (ax * ax + az * az < 0.36f) step += 8.0f;
                        }
                    }
                    float cost = navCost[node] + step;
                    if (cost >= navCost[next]) continue;
                    navCost[next] = cost;
                    navFrom[next] = node;
                    heap.Push(next, cost + Octile(x - gx, z - gz));
                }
            }
        }
        if (navCost[goal] == float.MaxValue) return false;

        for (int node = goal; node >= 0; node = navFrom[node])
        {
            path.Add(NavToWorld(node, from.y));
        }
        path.Reverse();
        length = navCost[goal] * NAV_CELL;
        Straighten(path);
        return true;
    }

    private static float Octile(int dx, int dz)
    {
        dx = Mathf.Abs(dx);
        dz = Mathf.Abs(dz);
        return Mathf.Max(dx, dz) + 0.4142f * Mathf.Min(dx, dz);
    }

    // 곧장 갈 수 있는 중간 지점을 뺀다 (격자를 따라 방향이 계속 바뀌지 않게)
    private static void Straighten(List<Vector3> path)
    {
        int i = 0;
        while (i < path.Count - 2)
        {
            int far = i + 1;
            for (int j = Mathf.Min(path.Count - 1, i + 40); j > i + 1; j--)
            {
                if (IsLineFree(path[i], path[j]))
                {
                    far = j;
                    break;
                }
            }
            path.RemoveRange(i + 1, far - i - 1);
            i++;
        }
    }

    private static bool IsLineFree(Vector3 a, Vector3 b)
    {
        int count = Mathf.CeilToInt(Vector3.Distance(a, b) / (NAV_CELL * 0.4f));
        for (int i = 0; i <= count; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, count == 0 ? 0.0f : (float)i / count);
            int x = Mathf.RoundToInt((p.x - MIN_X) / NAV_CELL);
            int z = Mathf.RoundToInt((p.z - MIN_Z) / NAV_CELL);
            if (x < 0 || z < 0 || x >= NAV_W || z >= NAV_D || navBlocked[z * NAV_W + x]) return false;
        }
        return true;
    }
    #endregion

    #region 팀 블록을 밀 길 찾기
    private static readonly byte[] cellState = new byte[PLAN_W * PLAN_D];   // 0: 빈 칸, 1: 치울 수 있는 블록, 2: 막힘
    private static readonly float[] planCost = new float[PLAN_W * PLAN_D * 4];
    private static readonly int[] planFrom = new int[PLAN_W * PLAN_D * 4];

    private static Vector3 CellCenter(int cell, float y)
    {
        return new Vector3(MIN_X + cell % PLAN_W + 0.5f, y, MIN_Z + cell / PLAN_W + 0.5f);
    }

    private static int ToCell(Vector3 pos)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt(pos.x - MIN_X), 0, PLAN_W - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(pos.z - MIN_Z), 0, PLAN_D - 1);
        return z * PLAN_W + x;
    }

    private static int NextCell(int cell, int dir, int sign)
    {
        int x = cell % PLAN_W + sign * Mathf.RoundToInt(Dirs[dir].x);
        int z = cell / PLAN_W + sign * Mathf.RoundToInt(Dirs[dir].z);
        if (x < 0 || z < 0 || x >= PLAN_W || z >= PLAN_D) return -1;
        return z * PLAN_W + x;
    }

    /// <summary>
    /// teamBlock을 goal까지 미는 순서를 찾는다. 밀려면 미는 방향의 반대쪽 칸에 서야 하고, 방향을 바꿀 때마다 돌아가야 한다.
    /// 일반 블록이 막은 칸은 치우는 시간만큼 비싸게 친다. banned의 블록은 치울 수 없었던 블록이고,
    /// failedDir는 지금 자리에서 밀어 봤지만 막혔던 방향(Dirs의 번호)이다. 길이 없으면 null
    /// </summary>
    public static TeamPlan PlanTeamBlock(BlockObject teamBlock, Bounds goal, Vector3 pusher, System.Predicate<BlockObject> banned, System.Predicate<int> failedDir)
    {
        RefreshObjects();
        Bounds body = teamBlock.GetGrabBounds();
        float y = body.center.y;
        Vector3 size = new Vector3(1.0f, 1.0f, 1.0f);

        for (int cell = 0; cell < cellState.Length; cell++)
        {
            cellState[cell] = HitsWall(new Bounds(CellCenter(cell, y), size)) ? (byte)2 : (byte)0;
        }
        foreach (BlockObject block in blocks)
        {
            if (block == null || !block.isActiveAndEnabled || block.myTeam == teamBlock.myTeam) continue;
            // 상대 팀 블록과 치울 수 없었던 블록은 벽으로 본다
            byte state = block.myTeam == Team.RedTeam || block.myTeam == Team.BlueTeam || banned(block) ? (byte)2 : (byte)1;
            ForEachCell(block.GetGrabBounds(), cell => cellState[cell] = (byte)Mathf.Max(cellState[cell], state));
        }

        for (int i = 0; i < planCost.Length; i++)
        {
            planCost[i] = float.MaxValue;
        }
        heap.Clear();

        int startCell = ToCell(body.center);
        Vector3 toPusher = pusher - body.center;
        for (int dir = 0; dir < 4; dir++)
        {
            if (failedDir(dir)) continue;
            // 지금 서 있는 쪽에서 바로 밀 수 있는 방향은 돌아가는 시간이 없다
            float turn = Vector3.Dot(toPusher, -Dirs[dir]) > 0.6f && toPusher.sqrMagnitude < 4.0f ? 0.0f : TURN_COST;
            if (!TryStandCost(startCell, dir, out float stand)) continue;
            int state = startCell * 4 + dir;
            planCost[state] = turn + stand;
            planFrom[state] = -1;
            heap.Push(state, planCost[state]);
        }

        int found = -1;
        while (heap.Count > 0)
        {
            int state = heap.Pop(out float priority);
            if (priority > planCost[state]) continue;
            int cell = state / 4, dir = state % 4;
            if (Overlaps(new Bounds(CellCenter(cell, y), body.size), goal))
            {
                found = state;
                break;
            }

            // 그대로 한 칸 민다
            int next = NextCell(cell, dir, 1);
            if (next >= 0 && cellState[next] < 2)
            {
                Relax(state, next * 4 + dir, PUSH_COST + (cellState[next] == 1 ? CLEAR_COST : 0.0f));
            }
            // 다른 면으로 돌아간다
            for (int other = 0; other < 4; other++)
            {
                if (other != dir && !(cell == startCell && failedDir(other)) && TryStandCost(cell, other, out float stand))
                {
                    Relax(state, cell * 4 + other, TURN_COST + stand);
                }
            }
        }
        if (found < 0) return null;

        return BuildPlan(found, body, y);
    }

    private static void Relax(int from, int to, float cost)
    {
        float total = planCost[from] + cost;
        if (total >= planCost[to]) return;
        planCost[to] = total;
        planFrom[to] = from;
        heap.Push(to, total);
    }

    // cell의 팀 블록을 dir로 밀려면 서야 하는 칸이 비어 있는지. 일반 블록이 있으면 치우는 비용을 더한다
    private static bool TryStandCost(int cell, int dir, out float cost)
    {
        cost = 0.0f;
        int stand = NextCell(cell, dir, -1);
        if (stand < 0 || cellState[stand] == 2) return false;
        if (cellState[stand] == 1) cost = CLEAR_COST;
        return true;
    }

    private static void ForEachCell(Bounds b, System.Action<int> action)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(b.min.x + FIT_TOLERANCE - MIN_X));
        int x1 = Mathf.Min(PLAN_W - 1, Mathf.FloorToInt(b.max.x - FIT_TOLERANCE - MIN_X));
        int z0 = Mathf.Max(0, Mathf.FloorToInt(b.min.z + FIT_TOLERANCE - MIN_Z));
        int z1 = Mathf.Min(PLAN_D - 1, Mathf.FloorToInt(b.max.z - FIT_TOLERANCE - MIN_Z));
        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                action(z * PLAN_W + x);
            }
        }
    }

    private static TeamPlan BuildPlan(int found, Bounds body, float y)
    {
        List<int> states = new List<int>();
        for (int state = found; state >= 0; state = planFrom[state])
        {
            states.Add(state);
        }
        states.Reverse();

        TeamPlan plan = new TeamPlan();
        PushStep step = null;
        Vector3 cellSize = Vector3.one;
        for (int i = 0; i < states.Count; i++)
        {
            int cell = states[i] / 4, dir = states[i] % 4;
            Vector3 center = CellCenter(cell, y);
            plan.reserved.Add(new Bounds(center, cellSize));

            // 이 칸에서 dir로 밀기 시작하면 설 칸도 비워 둔다
            bool pushesNext = i + 1 < states.Count && states[i + 1] % 4 == dir;
            bool startsPush = pushesNext && (i == 0 || states[i - 1] % 4 != dir);
            if (startsPush)
            {
                plan.reserved.Add(new Bounds(center - Dirs[dir], cellSize));
                step = new PushStep { dir = Dirs[dir], from = center, to = center };
                plan.steps.Add(step);
            }
            if (pushesNext) step.to = CellCenter(states[i + 1] / 4, y);
        }

        foreach (Bounds area in plan.reserved)
        {
            foreach (BlockObject block in blocks)
            {
                if (block == null || !block.isActiveAndEnabled || plan.obstacles.Contains(block)) continue;
                if (block.myTeam == Team.RedTeam || block.myTeam == Team.BlueTeam) continue;
                if (Overlaps(area, block.GetGrabBounds())) plan.obstacles.Add(block);
            }
        }
        return plan;
    }

    /// <summary>
    /// 막고 있는 block을 어느 방향으로 얼마나 밀면 plan의 길에서 빠지는지 찾는다.
    /// 밀 거리만큼 앞이 비어 있고, 반대쪽에 설 수 있는 방향만 고른다.
    /// 한 번에 빠지지 않으면(벽처럼 늘어선 블록), 앞으로 밀어 낸 다음 옆으로 치울 수 있는 자리까지 먼저 민다. 없으면 false
    /// </summary>
    public static bool FindClearPush(BlockObject block, TeamPlan plan, Vector3 from, System.Func<BlockObject, int, bool> failed, out int dir, out float distance)
    {
        dir = -1;
        distance = 0.0f;
        Bounds b = block.GetGrabBounds();
        float best = float.MaxValue;
        for (int d = 0; d < 4; d++)
        {
            if (failed(block, d)) continue;
            Vector3 stand = GetPushStand(b, Dirs[d]);
            if (!CanStand(stand)) continue;

            for (int k = 1; k <= 4; k++)
            {
                Bounds moved = new Bounds(b.center + Dirs[d] * k, b.size);
                if (block.GetMovableDistance(Dirs[d], k, null) < k - 0.1f) break;

                float cost = k + Vector3.Distance(from, stand);
                if (BlocksPlan(moved, plan))
                {
                    if (!CanClearSideways(block, moved, d, plan)) continue;
                    // 두 번 밀어야 하므로 한 번에 치울 수 있는 방향을 먼저 고른다
                    cost += 20.0f;
                }
                if (cost < best)
                {
                    best = cost;
                    dir = d;
                    distance = k;
                }
                break;
            }
        }
        return dir >= 0;
    }

    private static bool BlocksPlan(Bounds area, TeamPlan plan)
    {
        foreach (Bounds reserved in plan.reserved)
        {
            if (Overlaps(reserved, area)) return true;
        }
        return false;
    }

    // block을 moved까지 민 다음, 옆으로 밀어 길에서 뺄 수 있는지 (설 자리와 밀릴 자리가 모두 비어 있는지)
    private static bool CanClearSideways(BlockObject block, Bounds moved, int dir, TeamPlan plan)
    {
        for (int turn = 1; turn <= 3; turn += 2)
        {
            Vector3 side = Dirs[(dir + turn) % 4];
            float width = Mathf.Abs(Vector3.Dot(moved.size, side));
            Bounds stand = new Bounds(moved.center - side * (width * 0.5f + 0.5f), Vector3.one * 0.9f);
            if (!IsAreaFree(stand, block)) continue;
            for (int k = 1; k <= 3; k++)
            {
                Bounds next = new Bounds(moved.center + side * k, moved.size);
                if (!IsAreaFree(next, block)) break;
                if (!BlocksPlan(next, plan)) return true;
            }
        }
        return false;
    }

    private static bool IsAreaFree(Bounds area, BlockObject ignore)
    {
        if (HitsWall(area)) return false;
        foreach (BlockObject block in blocks)
        {
            if (block == null || block == ignore || !block.isActiveAndEnabled) continue;
            if (Overlaps(area, block.GetGrabBounds())) return false;
        }
        return true;
    }

    /// <summary>
    /// block을 dir로 밀기 전에 설 자리 (미는 면의 반대쪽, 몸이 닿기 직전)
    /// </summary>
    public static Vector3 GetPushStand(Bounds b, Vector3 dir)
    {
        float half = Mathf.Abs(Vector3.Dot(b.extents, dir));
        Vector3 stand = b.center - dir * (half + 0.35f);
        stand.y = 0.5f;
        return stand;
    }
    #endregion

    // 비용이 작은 것부터 꺼내는 힙
    private class MinHeap
    {
        private readonly List<int> items = new List<int>();
        private readonly List<float> keys = new List<float>();
        public int Count => items.Count;

        public void Clear()
        {
            items.Clear();
            keys.Clear();
        }

        public void Push(int item, float key)
        {
            items.Add(item);
            keys.Add(key);
            int i = items.Count - 1;
            while (i > 0 && keys[(i - 1) / 2] > keys[i])
            {
                Swap(i, (i - 1) / 2);
                i = (i - 1) / 2;
            }
        }

        public int Pop(out float key)
        {
            int item = items[0];
            key = keys[0];
            int last = items.Count - 1;
            Swap(0, last);
            items.RemoveAt(last);
            keys.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= last) break;
                if (child + 1 < last && keys[child + 1] < keys[child]) child++;
                if (keys[i] <= keys[child]) break;
                Swap(i, child);
                i = child;
            }
            return item;
        }

        private void Swap(int a, int b)
        {
            (items[a], items[b]) = (items[b], items[a]);
            (keys[a], keys[b]) = (keys[b], keys[a]);
        }
    }
}
