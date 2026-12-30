using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 던지는 아이템을 들었을 때 날아갈 경로(가장자리로 갈수록 옅어지는 좁은 부채꼴)와 떨어질 자리(원)를 보여 준다. PlayerController가 내 캐릭터에만 붙인다.
/// 블록에 가려도 보이며, 지시자 화면과 미니맵(직교 카메라)에는 나오지 않는다(셰이더)
/// </summary>
public class ThrowPreview : MonoBehaviour
{
    const string shaderPath = "ThrowPreview";
    const int pathPoints = 40;
    const int crossPoints = 9;          // 띠의 폭 방향 꼭짓점 수
    const float lineWidth = 0.05f;
    const float fanAngle = 7.0f;        // 부채꼴로 벌어지는 각도. 가장자리가 옅어 눈에는 5도쯤으로 보인다
    const float bend = 0.9f;            // 띠의 단면이 휜 정도 (반폭에 대한 비율). 평평하면 뒤에서 볼 때 꼭대기가 잘린 것처럼 보인다
    const float floorGap = 0.03f;       // 원이 바닥과 겹쳐 깜빡이지 않게 띄우는 높이
    static readonly Color color = new Color32(255, 238, 190, 250);

    readonly Vector3[] path = new Vector3[pathPoints];
    readonly Vector3[] fanVertices = new Vector3[pathPoints * crossPoints];
    GameObject root;
    Mesh fanMesh;
    Transform disc;
    Material fanMaterial;
    Material discMaterial;
    Mesh discMesh;
    bool isCreated = false;

    /// <summary>
    /// 지금 던지면 지날 경로와 떨어질 자리를 그린다. 던지는 아이템이 아니면 숨긴다
    /// </summary>
    public void Show(Items item)
    {
        if (!item.TryGetThrowPreview(path, out Vector3 center, out float range))
        {
            Hide();
            return;
        }
        if (!isCreated) Create();
        if (root == null) return;

        root.SetActive(true);
        UpdateFan();
        disc.position = center + Vector3.up * floorGap;
        disc.localScale = new Vector3(range, 1.0f, range);
        discMaterial.SetFloat("_Range", range);
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
    }

    private void OnDisable()
    {
        Hide();
    }

    private void OnDestroy()
    {
        Destroy(root);
        Destroy(fanMaterial);
        Destroy(fanMesh);
        Destroy(discMaterial);
        Destroy(discMesh);
    }

    // 경로를 따라 좌우로 벌어진 띠의 꼭짓점. 폭은 던진 자리에서 나아간 수평 거리에 비례한다
    void UpdateFan()
    {
        Vector3 forward = Vector3.ProjectOnPlane(path[pathPoints - 1] - path[0], Vector3.up);
        Vector3 right = Vector3.Cross(Vector3.up, forward.normalized);
        float spread = forward.magnitude * Mathf.Tan(fanAngle * 0.5f * Mathf.Deg2Rad);
        for (int i = 0; i < pathPoints; i++)
        {
            float half = lineWidth * 0.5f + spread * i / (pathPoints - 1);
            Vector3 tangent = path[Mathf.Min(i + 1, pathPoints - 1)] - path[Mathf.Max(i - 1, 0)];
            Vector3 normal = Vector3.Cross(tangent, right).normalized;
            for (int j = 0; j < crossPoints; j++)
            {
                float side = GetSide(j);
                fanVertices[i * crossPoints + j] = path[i] + right * (half * side) - normal * (half * bend * side * side);
            }
        }
        fanMesh.vertices = fanVertices;
        fanMesh.RecalculateBounds();
    }

    // 폭 방향 위치 (-1: 왼쪽 끝, 1: 오른쪽 끝)
    static float GetSide(int index)
    {
        return index * 2.0f / (crossPoints - 1) - 1.0f;
    }

    void Create()
    {
        isCreated = true;
        Shader shader = Resources.Load<Shader>(shaderPath);
        if (shader == null) return;

        // 캐릭터와 함께 움직이거나 작아지지 않게 자식으로 두지 않는다
        root = new GameObject("ThrowPreview");

        Vector2[] uv = new Vector2[fanVertices.Length];
        Color[] colors = new Color[fanVertices.Length];
        for (int i = 0; i < fanVertices.Length; i++)
        {
            uv[i] = new Vector2((float)(i / crossPoints) / (pathPoints - 1), GetSide(i % crossPoints));
            colors[i] = color;
        }

        // 깊이를 검사하지 않으므로, 가까운 올라가는 쪽이 위에 그려지게 먼 쪽부터 넣는다
        int[] triangles = new int[(pathPoints - 1) * (crossPoints - 1) * 6];
        int t = 0;
        for (int i = pathPoints - 2; i >= 0; i--)
        {
            for (int j = 0; j < crossPoints - 1; j++)
            {
                int v = i * crossPoints + j;
                triangles[t++] = v;
                triangles[t++] = v + crossPoints;
                triangles[t++] = v + 1;
                triangles[t++] = v + crossPoints;
                triangles[t++] = v + crossPoints + 1;
                triangles[t++] = v + 1;
            }
        }
        fanMesh = new Mesh { vertices = fanVertices, uv = uv, colors = colors, triangles = triangles };
        fanMaterial = new Material(shader);
        AddRenderer("Fan", fanMesh, fanMaterial);

        discMesh = new Mesh
        {
            vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) },
            uv = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) },
            colors = new[] { color, color, color, color },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        discMaterial = new Material(shader);
        discMaterial.SetFloat("_Disc", 1.0f);
        disc = AddRenderer("Disc", discMesh, discMaterial);
    }

    Transform AddRenderer(string objectName, Mesh mesh, Material material)
    {
        GameObject part = new GameObject(objectName);
        part.transform.SetParent(root.transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer partRenderer = part.AddComponent<MeshRenderer>();
        partRenderer.sharedMaterial = material;
        partRenderer.shadowCastingMode = ShadowCastingMode.Off;
        partRenderer.receiveShadows = false;
        return part.transform;
    }
}
