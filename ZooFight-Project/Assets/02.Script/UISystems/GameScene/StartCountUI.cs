using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 시작 카운트다운 화면. GameSceneManager가 붙여서 쓴다.
/// 기다리는 동안에는 길을 미리 볼 수 있게 미니맵만 남기고 타이머와 프로필을 숨겼다가, 게임이 시작되면 서서히 보여 준다
/// </summary>
public class StartCountUI : MonoBehaviour
{
    const int lastCount = 3;                // 이 수부터 노란색으로 크게 보여 준다
    const float textHeight = 250.0f;        // 숫자가 캐릭터 머리와 겹치지 않게 화면 가운데에서 올리는 높이
    const float normalSize = 150.0f;
    const float lastSize = 220.0f;
    const float popScale = 1.35f;           // 숫자가 바뀔 때 커졌다가 돌아오는 크기
    const float popTime = 0.22f;
    const float startTextTime = 1.0f;
    const float hudFadeTime = 0.35f;
    // 노란색은 흰색보다 얇아 보이므로 획을 더 굵게 한다
    const float normalDilate = 0.28f;
    const float lastDilate = 0.36f;
    const float outlineWidth = 0.28f;

    static readonly Color normalColor = new Color32(255, 248, 234, 255);
    static readonly Color lastColor = new Color32(255, 200, 40, 255);
    static readonly Color outlineColor = new Color32(41, 51, 77, 255);

    GameObject countObject;
    TMP_Text text;
    CanvasGroup[] hud;
    Coroutine popping;

    public void Init(GameObject startCountObject, params GameObject[] hudObjects)
    {
        countObject = startCountObject;
        text = countObject.GetComponentInChildren<TMP_Text>(true);
        text.rectTransform.anchoredPosition = Vector2.up * textHeight;
        // TMP 외곽선 색은 색 공간을 바꾸지 않고 쓰므로 선형 색으로 넘긴다
        text.outlineColor = outlineColor.linear;
        text.outlineWidth = outlineWidth;
        text.UpdateMeshPadding();
        // 화면 전체를 덮던 어두운 막은 쓰지 않는다
        if (countObject.TryGetComponent(out Image cover)) cover.enabled = false;

        hud = new CanvasGroup[hudObjects.Length];
        for (int i = 0; i < hudObjects.Length; i++)
        {
            if (!hudObjects[i].TryGetComponent(out hud[i])) hud[i] = hudObjects[i].AddComponent<CanvasGroup>();
            hud[i].alpha = 0.0f;
        }
        countObject.SetActive(false);
    }

    /// <summary>
    /// 남은 수를 보여 준다. 0이면 숫자를 비운다
    /// </summary>
    public void ShowCount(int count)
    {
        bool isLast = count <= lastCount;
        Show(count > 0 ? count.ToString() : "", isLast);
        if (count == lastCount) AudioManager.Inst.PlayBasicEffect(0);
    }

    /// <summary>
    /// 게임이 시작될 때 HUD를 보여 준다. 카운트를 보고 있었으면 "시작!"도 잠깐 보여 준다
    /// </summary>
    public void ShowStart()
    {
        bool wasCounting = countObject.activeSelf;
        if (wasCounting)
        {
            Show("시작!", true);
            StartCoroutine(HideText());
        }
        StartCoroutine(FadeInHud());
    }

    void Show(string message, bool isLast)
    {
        countObject.SetActive(true);
        text.text = message;
        text.fontSize = isLast ? lastSize : normalSize;
        text.color = isLast ? lastColor : normalColor;
        text.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, isLast ? lastDilate : normalDilate);
        if (popping != null) StopCoroutine(popping);
        popping = StartCoroutine(Pop());
    }

    IEnumerator Pop()
    {
        for (float t = 0.0f; t < popTime; t += Time.unscaledDeltaTime)
        {
            float left = 1.0f - t / popTime;
            text.transform.localScale = Vector3.one * Mathf.Lerp(1.0f, popScale, left * left);
            yield return null;
        }
        text.transform.localScale = Vector3.one;
    }

    IEnumerator HideText()
    {
        yield return new WaitForSecondsRealtime(startTextTime);
        countObject.SetActive(false);
    }

    IEnumerator FadeInHud()
    {
        for (float t = 0.0f; t < hudFadeTime; t += Time.unscaledDeltaTime)
        {
            SetHudAlpha(t / hudFadeTime);
            yield return null;
        }
        SetHudAlpha(1.0f);
    }

    void SetHudAlpha(float alpha)
    {
        foreach (CanvasGroup group in hud) group.alpha = alpha;
    }
}
