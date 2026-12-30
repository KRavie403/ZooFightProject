using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "UI/Font Style")]
public class FontStyleData : ScriptableObject
{
    [Header("Main Settings")]
    public TMP_FontAsset fontAsset;
    [Tooltip("외곽선 등을 적용하기 전의 기준 머티리얼 프리셋. 비워 두면 폰트의 기본 머티리얼을 쓴다")]
    public Material baseMaterial;
    public int fontSize;
    public Color color;
    public FontStyles fontStyle;

    [Header("Outline Settings")]
    public bool useOutline;
    public Color outlineColor;
    public float outlineWidth;

    [Header("Face Settings")]
    public float softness;
    public float dilate;
}
