using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 캐릭터 전체에 색을 입힌다. 재질 에셋은 바꾸지 않고 렌더러에만 값을 덮어썼다가 되돌린다.
/// 눈(발광 재질)은 표정이 보이도록 그대로 둔다
/// </summary>
public class CharacterTint
{
    static readonly int colorId = Shader.PropertyToID("_Color");
    static readonly int useEmissionId = Shader.PropertyToID("_UseEmission");
    static readonly int emissionColorId = Shader.PropertyToID("_EmissionColor");

    struct Part
    {
        public Renderer renderer;
        public int index;
        public Color color;
    }

    readonly List<Part> parts = new List<Part>();
    readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

    public CharacterTint(GameObject character)
    {
        foreach (Renderer renderer in character.GetComponentsInChildren<Renderer>(true))
        {
            if (!(renderer is SkinnedMeshRenderer || renderer is MeshRenderer)) continue;
            // 손에 든 아이템과 이펙트에는 입히지 않는다
            if (renderer.GetComponentInParent<Items>(true) != null || renderer.GetComponentInParent<EffectPlayer>(true) != null) continue;

            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null || !material.HasProperty(colorId) || !material.HasProperty(useEmissionId)) continue;
                if (material.GetFloat(useEmissionId) == 1.0f) continue;
                parts.Add(new Part { renderer = renderer, index = i, color = material.GetColor(colorId) });
            }
        }
    }

    /// <summary>
    /// 색을 입힌다
    /// </summary>
    /// <param name="multiply">원래 색에 곱하는 색</param>
    /// <param name="add">더하는 색. 어두운 캐릭터도 물든 것이 보이게 한다</param>
    /// <param name="rate">입히는 정도(0~1)</param>
    public void Apply(Color multiply, Color add, float rate)
    {
        foreach (Part part in parts)
        {
            if (part.renderer == null) continue;
            properties.Clear();
            properties.SetColor(colorId, part.color * Color.Lerp(Color.white, multiply, rate));
            properties.SetFloat(useEmissionId, 1.0f);
            properties.SetColor(emissionColorId, add * rate);
            part.renderer.SetPropertyBlock(properties, part.index);
        }
    }

    /// <summary>
    /// 원래 색으로 되돌린다
    /// </summary>
    public void Clear()
    {
        foreach (Part part in parts)
        {
            if (part.renderer != null) part.renderer.SetPropertyBlock(null, part.index);
        }
    }
}
