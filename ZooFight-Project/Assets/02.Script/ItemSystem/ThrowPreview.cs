using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 던지는 아이템을 들었을 때 날아갈 경로(가장자리로 갈수록 옅어지는 좁은 부채꼴)와 범위(원)를 보여 준다. PlayerController가 내 캐릭터에만 붙인다.
/// 원은 바닥, 벽, 블록의 표면에 입히므로 모서리에서 면을 따라 꺾인다. 블록에 가린 바닥의 원은 옅게 비쳐 보인다. 지시자 화면과 미니맵(직교 카메라)에는 나오지 않는다(셰이더)
/// </summary>
public class ThrowPreview : MonoBehaviour
{
    const string shaderPath = "ThrowPreview";
    const string rangeShaderPath = "ThrowRange";
    const int pathPoints = 40;
    const int crossPoints = 9;          // 띠의 폭 방향 꼭짓점 수
    const float lineWidth = 0.05f;
    const float fanAngle = 7.0f;        // 부채꼴로 벌어지는 각도. 가장자리가 옅어 눈에는 5도쯤으로 보인다
    const float bend = 0.9f;            // 띠의 단면이 휜 정도 (반폭에 대한 비율). 평평하면 뒤에서 볼 때 꼭대기가 잘린 것처럼 보인다
    const float dotRange = 0.1f;        // 떨어질 자리의 점
    const float contactDotRange = 0.13f; // 벽이나 블록에 맞는 자리의 점
    const float contactGlow = 0.08f;    // 맞은 벽이나 블록을 더 밝히는 정도
    const float bodyRadius = 0.3f;      // 내 캐릭터에는 범위를 그리지 않는다
    const float floorGap = 0.03f;       // 원이 바닥과 겹쳐 깜빡이지 않게 띄우는 높이
    static readonly Color color = new Color32(255, 238, 190, 250);

    readonly Vector3[] path = new Vector3[pathPoints];
    readonly Vector3[] fanVertices = new Vector3[pathPoints * crossPoints];
    GameObject root;
    Mesh fanMesh;
    Transform disc;
    Material fanMaterial;
    Transform rangeBox;
    Material discMaterial;
    Material rangeMaterial;
    Mesh discMesh;
    Mesh boxMesh;
    UniversalAdditionalCameraData cameraData;
    bool isCreated = false;

    /// <summary>
    /// 지금 던지면 지날 경로와 떨어질 자리를 그린다. 던지는 아이템이 아니면 숨긴다
    /// </summary>
    public void Show(Items item)
    {
        if (!item.TryGetThrowPreview(path, out Items.ThrowLanding landing))
        {
            Hide();
            return;
        }
        if (!isCreated) Create();
        if (root == null) return;

        root.SetActive(true);
        if (cameraData != null) cameraData.requiresDepthTexture = true;
        UpdateFan();
        disc.position = landing.center + Vector3.up * floorGap;
        disc.localScale = new Vector3(landing.range, 1.0f, landing.range);
        discMaterial.SetFloat("_Range", landing.range);
        disc.gameObject.SetActive(!landing.hasContact);

        rangeBox.position = landing.center;
        rangeBox.localScale = Vector3.one * (landing.range * 2.0f + 0.1f);
        rangeMaterial.SetVector("_Center", landing.center);
        rangeMaterial.SetFloat("_Range", landing.range);
        rangeMaterial.SetVector("_Contact", landing.contact);
        rangeMaterial.SetFloat("_ContactRange", landing.hasContact ? contactDotRange : dotRange);
        rangeMaterial.SetFloat("_ContactGlow", landing.hasContact ? contactGlow : 0.0f);
        rangeMaterial.SetVector("_Body", GetSphere(transform.position, bodyRadius * transform.lossyScale.y));
        rangeMaterial.SetVector("_Held", GetSphere(landing.heldCenter, landing.heldRadius * 1.02f));
    }

    static Vector4 GetSphere(Vector3 center, float radius)
    {
        return new Vector4(center.x, center.y, center.z, radius);
    }

    public void Hide()
    {
        if (root == null || !root.activeSelf) return;
        root.SetActive(false);
        if (cameraData != null) cameraData.requiresDepthTexture = false;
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
        Destroy(rangeMaterial);
        Destroy(boxMesh);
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
        Shader rangeShader = Resources.Load<Shader>(rangeShaderPath);
        if (shader == null || rangeShader == null) return;

        // 표면을 찾는 데 깊이 텍스처가 필요하다. 렌더 파이프라인 설정에는 꺼져 있어, 표시하는 동안만 내 카메라에서 켠다
        Camera playerCamera = GetComponentInChildren<Camera>(true);
        if (playerCamera != null) cameraData = playerCamera.GetUniversalAdditionalCameraData();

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
        discMaterial.SetFloat("_ZTest", (float)CompareFunction.Greater);
        disc = AddRenderer("HiddenDisc", discMesh, discMaterial);

        boxMesh = new Mesh
        {
            vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f)
            },
            triangles = new[]
            {
                0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 4, 7, 0, 7, 3,
                1, 2, 6, 1, 6, 5, 3, 7, 6, 3, 6, 2, 0, 1, 5, 0, 5, 4
            }
        };
        rangeMaterial = new Material(rangeShader);
        rangeMaterial.SetVector("_Tint", color);
        rangeBox = AddRenderer("Range", boxMesh, rangeMaterial);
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
