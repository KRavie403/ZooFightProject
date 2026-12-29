using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class StyledText : MonoBehaviour
{
    public FontStyleData style;

    private void Awake()
    {
        ApplyStyle();
    }

    public void ApplyStyle()
    {
        var tmp = GetComponent<TextMeshProUGUI>();
        if (tmp == null || style == null) return;

        tmp.font = style.fontAsset;
        tmp.fontSharedMaterial = style.baseMaterial != null ? style.baseMaterial : style.fontAsset.material;
        tmp.fontSize = style.fontSize;
        tmp.color = style.color;
        tmp.fontStyle = style.fontStyle;

        tmp.enableVertexGradient = false;
        tmp.outlineColor = style.outlineColor;
        tmp.outlineWidth = style.useOutline ? style.outlineWidth : 0;

        // 폰트 하나를 여러 글자가 함께 쓰므로 공유 머티리얼이 아니라 이 글자의 복사본만 바꾼다
        Material material = tmp.fontMaterial;
        material.SetFloat(ShaderUtilities.ID_OutlineSoftness, style.softness);
        material.SetFloat(ShaderUtilities.ID_FaceDilate, style.dilate);
    }
}
