using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 거미줄 폭탄으로 고정된 블록의 윗면과 옆면에 씌우는 거미줄. BlockObject.LockBlock이 만들고, 고정이 풀리면 스스로 사라진다.
/// 블록의 자식이라 우리 팀이 고정된 블록을 옮겨도 함께 움직인다
/// </summary>
public class BlockWeb : MonoBehaviour
{
    const float fadeInTime = 0.15f;
    const float fadeOutTime = 0.3f;
    // 블록 모델이 충돌 상자보다 튀어나온 만큼 띄운다. 선물 상자의 리본처럼 더 높은 것은 거미줄 밖으로 나온다
    const float maxOverhang = 0.08f;
    const float faceGap = 0.01f;
    // 텍스처 안의 둥근 거미줄에서, 면의 모서리까지 줄이 이어지게 쓰는 반지름 (uv)
    const float webRadius = 0.47f;

    static readonly int baseColorId = Shader.PropertyToID("_BaseColor");

    MeshRenderer webRenderer;
    MaterialPropertyBlock properties;
    Mesh mesh;
    float startTime;
    float endTime;

    /// <summary>
    /// 고정이 끝나는 시각(Time.time 기준). 이미 씌운 블록이 다시 고정되면 이 값만 늘린다
    /// </summary>
    public void SetEndTime(float time)
    {
        endTime = time;
    }

    public static BlockWeb Create(BlockObject block, Material material, float endTime)
    {
        Bounds bounds = GetCoverBounds(block);
        GameObject obj = new GameObject("BlockWeb");
        // 면은 월드 축을 따르므로 월드 기준으로 만든 뒤 자식으로 붙인다
        obj.transform.position = bounds.center;
        obj.transform.SetParent(block.transform, true);

        BlockWeb web = obj.AddComponent<BlockWeb>();
        web.mesh = CreateMesh(bounds.extents);
        obj.AddComponent<MeshFilter>().sharedMesh = web.mesh;
        web.webRenderer = obj.AddComponent<MeshRenderer>();
        web.webRenderer.sharedMaterial = material;
        web.webRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        web.properties = new MaterialPropertyBlock();
        web.startTime = Time.time;
        web.endTime = endTime;
        web.SetAlpha(0.0f);
        return web;
    }

    // 충돌 상자를 기준으로, 튀어나온 모델까지 덮는 범위
    static Bounds GetCoverBounds(BlockObject block)
    {
        Bounds bounds = block.GetGrabBounds();
        Vector3 limitMin = bounds.min - Vector3.one * maxOverhang;
        Vector3 limitMax = bounds.max + Vector3.one * maxOverhang;
        foreach (MeshRenderer model in block.GetComponentsInChildren<MeshRenderer>())
        {
            bounds.Encapsulate(model.bounds);
        }
        bounds.SetMinMax(Vector3.Max(bounds.min, limitMin), Vector3.Min(bounds.max, limitMax));
        bounds.Expand(faceGap * 2.0f);
        return bounds;
    }

    static Mesh CreateMesh(Vector3 half)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        AddFace(vertices, uvs, triangles, Vector3.up * half.y, Vector3.right * half.x, Vector3.forward * half.z);
        AddFace(vertices, uvs, triangles, Vector3.forward * half.z, Vector3.left * half.x, Vector3.up * half.y);
        AddFace(vertices, uvs, triangles, Vector3.back * half.z, Vector3.right * half.x, Vector3.up * half.y);
        AddFace(vertices, uvs, triangles, Vector3.right * half.x, Vector3.forward * half.z, Vector3.up * half.y);
        AddFace(vertices, uvs, triangles, Vector3.left * half.x, Vector3.back * half.z, Vector3.up * half.y);

        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddFace(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3 center, Vector3 side, Vector3 up)
    {
        int first = vertices.Count;
        vertices.Add(center - side - up);
        vertices.Add(center - side + up);
        vertices.Add(center + side + up);
        vertices.Add(center + side - up);

        // 긴 블록에서도 줄이 늘어나지 않게 가로세로를 같은 비율로 쓴다
        Vector2 size = new Vector2(side.magnitude, up.magnitude);
        size *= webRadius / size.magnitude;
        Vector2 middle = Vector2.one * 0.5f;
        uvs.Add(middle + new Vector2(-size.x, -size.y));
        uvs.Add(middle + new Vector2(-size.x, size.y));
        uvs.Add(middle + new Vector2(size.x, size.y));
        uvs.Add(middle + new Vector2(size.x, -size.y));

        triangles.AddRange(new int[] { first, first + 1, first + 2, first, first + 2, first + 3 });
    }

    void Update()
    {
        if (Time.time >= endTime)
        {
            Destroy(gameObject);
            return;
        }
        SetAlpha(Mathf.Min((Time.time - startTime) / fadeInTime, (endTime - Time.time) / fadeOutTime));
    }

    void SetAlpha(float alpha)
    {
        properties.SetColor(baseColorId, new Color(1.0f, 1.0f, 1.0f, Mathf.Clamp01(alpha)));
        webRenderer.SetPropertyBlock(properties);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
