using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 블록 교환 두루마리 연출: 상자가 떠오르며 흐려져 사라졌다가, 바뀐 팀의 색으로 나타나며 내려앉는다.
/// 모습만 바꾼다. 상자의 위치, 충돌, 팀은 그대로 두고 원래 모델 대신 반투명한 복사본을 움직인다
/// </summary>
public class BlockSwapMotion : MonoBehaviour
{
    const string shaderPath = "BlockFade";
    const float riseHeight = 0.7f;
    const float riseTime = 0.6f;
    const float hiddenTime = 0.15f;
    const float fallTime = 0.6f;

    static readonly int mainTexId = Shader.PropertyToID("_MainTex");
    static readonly int colorId = Shader.PropertyToID("_Color");
    static readonly int alphaId = Shader.PropertyToID("_Alpha");

    static readonly Dictionary<BlockObject, BlockSwapMotion> playing = new Dictionary<BlockObject, BlockSwapMotion>();
    // 깊이를 먼저 그려 상자 안쪽 면이 비쳐 보이지 않게 한다
    static Material depthMaterial;
    static Material fadeMaterial;

    class Part
    {
        public MeshRenderer source;
        public UnityEngine.Rendering.ShadowCastingMode shadowMode;
        public MeshRenderer copy;
    }

    readonly List<Part> parts = new List<Part>();
    MaterialPropertyBlock properties;
    BlockObject block;
    float time = 0.0f;
    bool isNewColor = false;

    /// <summary>
    /// 연출을 시작한다. 사라지는 모습은 지금 색으로 보여야 하므로 팀을 바꾸기 전에 부른다
    /// </summary>
    public static void Play(BlockObject block)
    {
        if (block == null || !GetMaterials()) return;
        // 연출 중에 또 쓰면 처음부터 다시 한다
        if (playing.TryGetValue(block, out BlockSwapMotion old) && old != null)
        {
            old.Restore();
            Destroy(old.gameObject);
        }

        // 블록의 자식으로 두면 거미줄 등 블록 모델을 찾는 코드에 섞이므로 따로 두고 따라가게 한다
        BlockSwapMotion motion = new GameObject("BlockSwapMotion").AddComponent<BlockSwapMotion>();
        playing[block] = motion;
        motion.Begin(block);
    }

    static bool GetMaterials()
    {
        if (depthMaterial != null && fadeMaterial != null) return true;
        Shader shader = Resources.Load<Shader>(shaderPath);
        if (shader == null || !shader.isSupported)
        {
            Debug.LogError($"블록 교환 연출 셰이더를 쓸 수 없습니다: Resources/{shaderPath}");
            return false;
        }
        depthMaterial = new Material(shader) { renderQueue = 2998 };
        depthMaterial.SetFloat("_ColorMask", 0.0f);
        depthMaterial.SetFloat("_ZWrite", 1.0f);
        fadeMaterial = new Material(shader) { renderQueue = 2999 };
        return true;
    }

    void Begin(BlockObject target)
    {
        block = target;
        properties = new MaterialPropertyBlock();
        foreach (MeshRenderer source in block.GetComponentsInChildren<MeshRenderer>())
        {
            MeshFilter filter = source.GetComponent<MeshFilter>();
            if (!source.enabled || filter == null || filter.sharedMesh == null) continue;

            GameObject obj = new GameObject(source.name);
            obj.layer = source.gameObject.layer;
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer copy = obj.AddComponent<MeshRenderer>();
            copy.sharedMaterials = new Material[] { depthMaterial, fadeMaterial };
            copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            parts.Add(new Part { source = source, shadowMode = source.shadowCastingMode, copy = copy });
            CopyColor(source, copy);

            // 그림자는 바닥에 남겨 상자의 자리를 알 수 있게 한다
            source.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }
        LateUpdate();
    }

    void CopyColor(MeshRenderer source, MeshRenderer copy)
    {
        Material material = source.sharedMaterial;
        copy.GetPropertyBlock(properties);
        if (material != null && material.HasProperty(colorId)) properties.SetColor(colorId, material.GetColor(colorId));
        Texture texture = material != null && material.HasProperty(mainTexId) ? material.GetTexture(mainTexId) : null;
        properties.SetTexture(mainTexId, texture != null ? texture : Texture2D.whiteTexture);
        copy.SetPropertyBlock(properties);
    }

    // 블록이 옮겨진 뒤의 위치를 따라간다
    void LateUpdate()
    {
        if (block == null || time >= riseTime + hiddenTime + fallTime)
        {
            Restore();
            Destroy(gameObject);
            return;
        }

        float height;
        float alpha;
        if (time < riseTime)
        {
            float rate = time / riseTime;
            height = riseHeight * (1.0f - (1.0f - rate) * (1.0f - rate));
            alpha = 1.0f - Mathf.SmoothStep(0.0f, 1.0f, (rate - 0.15f) / 0.85f);
        }
        else
        {
            if (!isNewColor)
            {
                isNewColor = true;
                foreach (Part part in parts) if (part.source != null) CopyColor(part.source, part.copy);
            }
            float rate = Mathf.Clamp01((time - riseTime - hiddenTime) / fallTime);
            height = riseHeight * (1.0f - rate * rate);
            alpha = Mathf.SmoothStep(0.0f, 1.0f, rate / 0.8f);
        }

        foreach (Part part in parts)
        {
            if (part.source == null) continue;
            Transform from = part.source.transform;
            part.copy.transform.SetPositionAndRotation(from.position + Vector3.up * height, from.rotation);
            part.copy.transform.localScale = from.lossyScale;
            part.copy.GetPropertyBlock(properties);
            properties.SetFloat(alphaId, alpha);
            part.copy.SetPropertyBlock(properties);
            // 거의 사라졌을 때 깊이만 남아 뒤를 가리지 않게 끈다
            part.copy.enabled = alpha > 0.01f;
        }
        time += Time.deltaTime;
    }

    void Restore()
    {
        foreach (Part part in parts)
        {
            if (part.source != null) part.source.shadowCastingMode = part.shadowMode;
        }
        parts.Clear();
    }

    void OnDestroy()
    {
        Restore();
        if (!ReferenceEquals(block, null) && playing.TryGetValue(block, out BlockSwapMotion current) && current == this) playing.Remove(block);
    }
}
