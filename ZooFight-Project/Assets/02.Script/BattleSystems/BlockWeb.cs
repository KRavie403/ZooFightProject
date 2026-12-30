using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 거미줄 폭탄이 터진 자리에 던져져 블록 위에 얹히는 거미줄 한 장. 고정이 끝나면 가장자리부터 사라진다.
/// 블록 윗면에는 걸치고, 그 바깥은 천처럼 처져 바닥에 닿는다. 물리 천 대신 블록의 위치로 높이를 계산한다.
/// 줄을 한 가닥씩 띠로 만들어, 처진 곳에서도 굵기가 같다
/// </summary>
public class BlockWeb : MonoBehaviour
{
    const int spokeCount = 9;               // 가운데에서 뻗는 줄
    const int spokeSegments = 24;
    const int arcSegments = 10;             // 이웃한 두 줄 사이를 잇는 줄의 칸 수
    static readonly float[] ringRates = { 0.13f, 0.29f, 0.48f, 0.7f, 0.92f };
    const float minArcSag = 0.06f;          // 잇는 줄이 가운데 쪽으로 휘는 비율. 줄마다 다르다
    const float maxArcSag = 0.24f;
    const float strandWidth = 0.02f;
    const float strandFeather = 0.008f;     // 줄 양옆의 흐린 부분

    const float radiusRate = 0.75f;         // 고정 범위에 대한 거미줄의 크기. 범위와 같으면 너무 커 보인다
    const float centerOffset = 0.22f;       // 폭탄 자리에서 어긋나는 거리
    const float rimVariation = 0.25f;       // 가장자리 반지름이 들쭉날쭉한 비율

    const float surfaceGap = 0.03f;         // 바닥과 블록에서 띄우는 거리
    const float edgeMargin = 0.06f;         // 블록 모서리가 거미줄을 뚫고 나오지 않게 넓히는 폭
    const float sagLength = 0.55f;          // 블록 밖으로 처지는 정도. 높이 1에서 바닥 쪽으로 떨어지는 거리의 기준
    const float maxOverhang = 0.08f;        // 이보다 높이 솟은 모델(선물 상자의 리본)은 가운데가 솟은 것으로 본다

    const float dropHeight = 1.0f;
    const float dropTime = 0.3f;
    const float rimDelay = 0.08f;           // 가장자리는 가운데보다 늦게 내려앉는다
    const float spreadTime = 0.3f;
    const float startScale = 0.35f;
    const float fadeOutTime = 0.4f;
    static readonly int baseMapId = Shader.PropertyToID("_BaseMap");
    static readonly Color webColor = new Color(0.95f, 0.94f, 0.91f, 0.9f);

    struct Cover
    {
        public Bounds box;
        public float peak;
    }

    readonly List<BlockObject> blocks = new List<BlockObject>();
    readonly List<Vector3> blockPositions = new List<Vector3>();
    readonly List<Cover> covers = new List<Cover>();

    // 줄 하나: 펼쳤을 때의 자리 (중심 기준 x, z)와 정점 배열에서의 시작 위치
    class Strand
    {
        public Vector2[] points;
        public int firstVertex;
    }

    readonly List<Strand> strands = new List<Strand>();
    readonly List<Vector3> linePoints = new List<Vector3>();
    readonly List<Vector3> lineNormals = new List<Vector3>();

    Mesh mesh;
    Vector3[] vertices;
    Color[] colors;
    float webRadius;
    float groundY;
    float startTime;
    float endTime;
    bool isSettled = false;

    /// <param name="position">폭탄이 터진 자리</param>
    /// <param name="radius">고정 범위의 반지름</param>
    /// <param name="time">고정 시간</param>
    /// <param name="lockedBlocks">고정된 블록들</param>
    public static BlockWeb Create(Vector3 position, float radius, float time, IEnumerable<BlockObject> lockedBlocks, Material material)
    {
        GameObject obj = new GameObject("BlockWeb");
        BlockWeb web = obj.AddComponent<BlockWeb>();
        web.blocks.AddRange(lockedBlocks);
        web.UpdateCovers();

        // 폭탄이 블록 위에서 터져도 가장자리는 바닥까지 내려온다
        web.groundY = position.y;
        foreach (Cover cover in web.covers) web.groundY = Mathf.Min(web.groundY, cover.box.min.y);

        // 모양은 보기만 다르므로 클라이언트마다 달라도 된다
        System.Random random = new System.Random();
        float angle = Range(random, 0.0f, Mathf.PI * 2.0f);
        obj.transform.position = new Vector3(position.x + Mathf.Cos(angle) * centerOffset, web.groundY, position.z + Mathf.Sin(angle) * centerOffset);

        web.startTime = Time.time;
        web.endTime = Time.time + time;
        web.webRadius = radius * radiusRate;
        web.CreateMesh(random);
        web.UpdateShape();
        obj.AddComponent<MeshFilter>().sharedMesh = web.mesh;
        MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        // 거미줄 이펙트 재질을 같이 쓰되, 줄 모양은 메시가 정하므로 무늬 그림은 빼고 쓴다
        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        properties.SetTexture(baseMapId, Texture2D.whiteTexture);
        renderer.SetPropertyBlock(properties);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return web;
    }

    static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

    void CreateMesh(System.Random random)
    {
        // 방향과 길이를 조금씩 다르게 해 반듯한 원으로 보이지 않게 한다
        Vector2[] spokes = new Vector2[spokeCount];
        float turn = Range(random, 0.0f, Mathf.PI * 2.0f);
        float step = Mathf.PI * 2.0f / spokeCount;
        for (int i = 0; i < spokeCount; i++)
        {
            float angle = turn + step * (i + Range(random, -0.3f, 0.3f));
            spokes[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (webRadius * Range(random, 1.0f - rimVariation, 1.0f + rimVariation));
        }

        foreach (Vector2 spoke in spokes)
        {
            Vector2[] points = new Vector2[spokeSegments + 1];
            for (int i = 0; i < points.Length; i++) points[i] = spoke * ((float)i / spokeSegments);
            strands.Add(new Strand { points = points });
        }

        foreach (float ringRate in ringRates)
        {
            float[] rates = new float[spokeCount];
            for (int i = 0; i < spokeCount; i++) rates[i] = ringRate * Range(random, 0.93f, 1.07f);
            for (int i = 0; i < spokeCount; i++)
            {
                int next = (i + 1) % spokeCount;
                Vector2 from = spokes[i] * rates[i];
                Vector2 to = spokes[next] * rates[next];
                float arcSag = Range(random, minArcSag, maxArcSag);
                Vector2[] points = new Vector2[arcSegments + 1];
                for (int k = 0; k < points.Length; k++)
                {
                    float t = (float)k / arcSegments;
                    points[k] = Vector2.Lerp(from, to, t) * (1.0f - arcSag * 4.0f * t * (1.0f - t));
                }
                strands.Add(new Strand { points = points });
            }
        }

        // 줄마다 폭 방향으로 정점 4개: 흐린 끝, 줄, 줄, 흐린 끝
        int count = 0;
        List<int> triangles = new List<int>();
        foreach (Strand strand in strands)
        {
            strand.firstVertex = count;
            for (int i = 0; i < strand.points.Length - 1; i++)
            {
                for (int k = 0; k < 3; k++)
                {
                    int a = count + i * 4 + k;
                    triangles.Add(a); triangles.Add(a + 4); triangles.Add(a + 5);
                    triangles.Add(a); triangles.Add(a + 5); triangles.Add(a + 1);
                }
            }
            count += strand.points.Length * 4;
        }

        vertices = new Vector3[count];
        colors = new Color[count];
        mesh = new Mesh();
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.SetTriangles(triangles, 0);
    }

    void Update()
    {
        if (Time.time >= endTime)
        {
            Destroy(gameObject);
            return;
        }

        // 우리 팀은 고정된 블록을 옮길 수 있으므로, 블록이 움직이면 다시 얹는다
        bool isMoved = UpdateCovers();
        bool isFading = endTime - Time.time < fadeOutTime;
        if (!isSettled || isMoved || isFading) UpdateShape();
    }

    // 블록들의 덮을 범위를 갱신한다. 움직인 블록이 있으면 true
    bool UpdateCovers()
    {
        bool isMoved = covers.Count == 0 && blocks.Count > 0;
        for (int i = blocks.Count - 1; i >= 0; i--)
        {
            if (blocks[i] != null) continue;
            blocks.RemoveAt(i);
            isMoved = true;
        }
        for (int i = 0; !isMoved && i < blocks.Count; i++) isMoved = blocks[i].transform.position != blockPositions[i];
        if (!isMoved) return false;

        covers.Clear();
        blockPositions.Clear();
        foreach (BlockObject block in blocks)
        {
            covers.Add(GetCover(block));
            blockPositions.Add(block.transform.position);
        }
        return true;
    }

    // 충돌 상자를 기준으로, 튀어나온 모델까지 덮는 범위
    static Cover GetCover(BlockObject block)
    {
        Bounds box = block.GetGrabBounds();
        Vector3 limitMin = box.min - Vector3.one * maxOverhang;
        Vector3 limitMax = box.max + Vector3.one * maxOverhang;
        foreach (MeshRenderer model in block.GetComponentsInChildren<MeshRenderer>())
        {
            box.Encapsulate(model.bounds);
        }
        float peak = box.max.y;
        box.SetMinMax(Vector3.Max(box.min, limitMin), Vector3.Min(box.max, limitMax));
        return new Cover { box = box, peak = peak };
    }

    // 거미줄이 얹히는 높이: 블록 위는 윗면, 바깥은 아래로 갈수록 완만해지는 곡선으로 바닥까지 처진다
    float GetRestHeight(float x, float z)
    {
        float height = groundY;
        foreach (Cover cover in covers)
        {
            Vector3 min = cover.box.min, max = cover.box.max;
            float dx = Mathf.Max(min.x - edgeMargin - x, 0.0f, x - max.x - edgeMargin);
            float dz = Mathf.Max(min.z - edgeMargin - z, 0.0f, z - max.z - edgeMargin);
            float top = max.y - groundY;
            if (top <= 0.0f) continue;
            height = Mathf.Max(height, groundY + top * Mathf.Exp(-Mathf.Sqrt(dx * dx + dz * dz) / (sagLength * top)));

            if (cover.peak <= max.y + 0.001f) continue;
            float peakDistance = new Vector2(x - cover.box.center.x, z - cover.box.center.z).magnitude;
            height = Mathf.Max(height, cover.peak - Mathf.Max(0.0f, peakDistance - 0.2f) * 0.8f);
        }
        return height + surfaceGap;
    }

    // 얹힌 면이 향하는 방향. 줄의 띠를 이 면에 눕힌다
    Vector3 GetRestNormal(float x, float z)
    {
        const float gap = 0.05f;
        float slopeX = GetRestHeight(x + gap, z) - GetRestHeight(x - gap, z);
        float slopeZ = GetRestHeight(x, z + gap) - GetRestHeight(x, z - gap);
        return new Vector3(-slopeX, gap * 2.0f, -slopeZ).normalized;
    }

    void UpdateShape()
    {
        float time = Time.time - startTime;
        float left = endTime - Time.time;
        // 처음에는 뭉쳐 있다가 퍼지며 떨어진다
        float spread = Mathf.Clamp01(time / spreadTime);
        float scale = Mathf.Lerp(startScale, 1.0f, 1.0f - (1.0f - spread) * (1.0f - spread));
        float top = groundY;
        foreach (Cover cover in covers) top = Mathf.Max(top, cover.peak);
        Vector3 center = transform.position;

        foreach (Strand strand in strands)
        {
            linePoints.Clear();
            lineNormals.Clear();
            foreach (Vector2 point in strand.points)
            {
                float x = point.x * scale;
                float z = point.y * scale;
                float rest = GetRestHeight(center.x + x, center.z + z);
                float drop = Mathf.Clamp01((time - point.magnitude / webRadius * rimDelay) / dropTime);
                float falling = Mathf.Lerp(top + dropHeight, groundY, drop * drop);
                linePoints.Add(new Vector3(x, Mathf.Max(rest, falling) - groundY, z));
                lineNormals.Add(falling > rest ? Vector3.up : GetRestNormal(center.x + x, center.z + z));
            }

            for (int i = 0; i < linePoints.Count; i++)
            {
                Vector3 along = linePoints[Mathf.Min(i + 1, linePoints.Count - 1)] - linePoints[Mathf.Max(i - 1, 0)];
                Vector3 side = Vector3.Cross(lineNormals[i], along).normalized;
                int first = strand.firstVertex + i * 4;
                vertices[first] = linePoints[i] - side * (strandWidth * 0.5f + strandFeather);
                vertices[first + 1] = linePoints[i] - side * (strandWidth * 0.5f);
                vertices[first + 2] = linePoints[i] + side * (strandWidth * 0.5f);
                vertices[first + 3] = linePoints[i] + side * (strandWidth * 0.5f + strandFeather);

                // 가장자리부터 안쪽으로 사라진다
                Color color = webColor;
                color.a *= Mathf.Clamp01(left / fadeOutTime * 2.0f - Mathf.Clamp01(strand.points[i].magnitude / webRadius));
                Color clear = color;
                clear.a = 0.0f;
                colors[first] = clear;
                colors[first + 1] = color;
                colors[first + 2] = color;
                colors[first + 3] = clear;
            }
        }
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.RecalculateBounds();
        isSettled = time >= Mathf.Max(spreadTime, dropTime + rimDelay);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
