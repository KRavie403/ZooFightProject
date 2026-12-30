using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 메인 메뉴의 캐릭터만 따로 비춘다. 배경 조명(레이어 3 제외)과 캐릭터 조명(레이어 3만)을 나눠, 배경은 그대로 두고 캐릭터의 밝기만 맞춘다.
/// 머티리얼 에셋은 바꾸지 않고 화면에 있는 캐릭터의 렌더러에만 값을 덮어쓴다
/// </summary>
public class CharacterDisplayLight : MonoBehaviour
{
    /// <summary>
    /// 캐릭터마다 다른 밝기. 털이 흰 캐릭터는 낮추고 어두운 캐릭터는 그늘을 진하게 남긴다
    /// </summary>
    [System.Serializable]
    private struct Look
    {
        public string name;                         // Inspector에서 구분하는 이름
        public float key;                           // 키 라이트 세기
        public float rim;                           // 림 라이트 세기
        [Range(0f, 1f)] public float fill;          // 그늘의 밝기. 높이면 명암이 약해진다
        [Range(0f, 1f)] public float softKey;       // 그늘 안에서 키 라이트 쪽이 밝아지는 정도
    }

    private const int CharacterLayer = 3;       // 씬의 배경 조명이 제외하는 레이어. 게임 씬의 캐릭터 레이어와 같다
    private const int BackgroundLayer = 0;
    private const string AdditionalLightKeyword = "_USEADDITIONALLIGHTSDIFFUSE_ON";

    private static readonly int IndirectStrengthId = Shader.PropertyToID("_IndirectLightStrength");
    private static readonly int LightAmountId = Shader.PropertyToID("_AdditionalLightsAmount");
    private static readonly int LightFalloffId = Shader.PropertyToID("_AdditionalLightsFaloff");
    private static readonly int MainSpecularId = Shader.PropertyToID("_MainLightIntesity");

    [SerializeField] private Light _keyLight;                                       // 얼굴을 비추는 조명. 그늘의 방향도 이 조명을 따른다
    [SerializeField] private Light _rimLight;                                       // 뒤에서 윤곽을 비추는 조명
    [SerializeField] private Look[] _looks;                                         // CharacterSwitcher의 캐릭터 순서와 같다
    [SerializeField] private Color _fillColor = new Color(1f, 0.9f, 0.78f);         // 그늘에 깔리는 색
    [SerializeField, Range(0f, 1f)] private float _lightSize = 0.88f;               // 밝은 면의 넓이
    [SerializeField, Range(0f, 1f)] private float _edgeHardness = 0.3f;             // 빛과 그늘 경계의 또렷함. 1이면 원래 셰이더처럼 끊어진다

    private readonly List<Material> _materials = new List<Material>();              // 실행 중에 만든 머티리얼 사본

    private void OnDestroy()
    {
        ClearMaterials();
    }

    /// <summary>
    /// 새로 만든 캐릭터에 메뉴용 조명을 적용한다
    /// </summary>
    public void Apply(GameObject character, int index)
    {
        ClearMaterials();
        if (_looks == null || index < 0 || index >= _looks.Length) return;

        Look look = _looks[index];
        if (_keyLight != null) _keyLight.intensity = look.key;
        if (_rimLight != null) _rimLight.intensity = look.rim;

        SphericalHarmonicsL2 fill = new SphericalHarmonicsL2();
        fill.AddAmbientLight(_fillColor.linear * look.fill);
        if (_keyLight != null) fill.AddDirectionalLight(-_keyLight.transform.forward, _keyLight.color.linear, look.softKey);

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer target in character.GetComponentsInChildren<Renderer>())
        {
            AddShadowCaster(target);
            target.gameObject.layer = CharacterLayer;
            target.shadowCastingMode = ShadowCastingMode.Off;
            // 아래에서 그늘 값을 직접 넣는다. CustomProvided로 두면 Unity 2022.3.13f1에서 그릴 때마다 "Property offset falls outside of range"가 쌓인다
            target.lightProbeUsage = LightProbeUsage.Off;
            UseAdditionalLight(target);

            target.GetPropertyBlock(block);
            block.CopySHCoefficientArraysFrom(new[] { fill });
            block.SetFloat(IndirectStrengthId, 1f);         // 고양이만 0.25라 그늘이 다른 캐릭터보다 어둡다
            block.SetFloat(LightAmountId, _lightSize);
            block.SetFloat(LightFalloffId, _edgeHardness);
            block.SetFloat(MainSpecularId, 0f);             // 셰이더의 하이라이트는 레이어를 무시하고 배경 조명을 받는다
            target.SetPropertyBlock(block);
        }
    }

    // 배경 조명은 레이어 3을 제외하므로 캐릭터의 바닥 그림자도 사라진다. 그림자만 그리는 사본을 배경 레이어에 둔다
    private void AddShadowCaster(Renderer source)
    {
        GameObject caster = new GameObject(source.name + " Shadow");
        caster.layer = BackgroundLayer;
        caster.transform.SetParent(source.transform, false);

        Renderer shadow;
        if (source is SkinnedMeshRenderer skinned)
        {
            SkinnedMeshRenderer copy = caster.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = skinned.sharedMesh;
            copy.bones = skinned.bones;
            copy.rootBone = skinned.rootBone;
            copy.localBounds = skinned.localBounds;
            shadow = copy;
        }
        else if (source.TryGetComponent(out MeshFilter filter))
        {
            caster.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            shadow = caster.AddComponent<MeshRenderer>();
        }
        else
        {
            Destroy(caster);
            return;
        }
        shadow.sharedMaterials = source.sharedMaterials;
        shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    // 강아지 머리 머티리얼만 추가 조명을 받지 않게 꺼져 있어 얼굴이 까맣게 나온다. 에셋 대신 사본에서 켠다
    private void UseAdditionalLight(Renderer target)
    {
        Material[] materials = target.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] == null || materials[i].IsKeywordEnabled(AdditionalLightKeyword)) continue;

            materials[i] = new Material(materials[i]);
            materials[i].EnableKeyword(AdditionalLightKeyword);
            _materials.Add(materials[i]);
            changed = true;
        }
        if (changed) target.sharedMaterials = materials;
    }

    private void ClearMaterials()
    {
        foreach (Material material in _materials) Destroy(material);
        _materials.Clear();
    }
}
