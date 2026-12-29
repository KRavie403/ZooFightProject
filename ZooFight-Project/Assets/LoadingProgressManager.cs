using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Cysharp.Threading.Tasks;
using System;

public class LoadingProgressManager : Singleton<LoadingProgressManager>
{
    public GameObject LoadingBG;
    public GameObject LoadingImage;
    public GameObject LoadingText;

    // 로딩 화면 아래에 보여 주는 도움말 한 줄
    const float TipBottom = 84.0f;
    const float TipHeight = 56.0f;
    const float TipPadding = 30.0f;
    const float TipSize = 36.0f;
    const int RoundSpriteSize = 64;
    static readonly Color tipBackColor = new Color(0.16f, 0.09f, 0.07f, 0.6f);

    static readonly string[] tips =
    {
        // 기본 규칙
        "우리 팀 블록을 골인 지점까지 먼저 옮기면 이겨요",
        "아이템 칸이 다 차오르면 새 아이템이 들어와요",
        "스태미나가 바닥나면 잠시 달리거나 블록을 잡을 수 없어요",
        "상대에게 붙잡히면 점프 키를 여러 번 눌러 벗어나세요",
        "지시자가 보낸 화살표를 따라 블록을 옮겨 보세요",
        // 꿀팁 (아이템이나 규칙을 바꾸면 함께 고친다)
        "블록은 밀기만 하지 말고, 잡아서 당겨 보세요",
        "거미줄 폭탄을 맞은 블록은 상대 팀이 잠깐 잡지 못해요",
        "스태미나 드링크는 지쳐서 헉헉댈 때 마셔도 효과가 있어요",
        "휘핑기는 상대만 밀어내요, 블록은 꿈쩍도 안 해요",
        "한 번 풀려나면 3초 동안은 아무도 나를 붙잡지 못해요",
        // 유머
        "로딩 중이 아니라 블록을 굽는 중이에요",
        "지면 블록 탓, 이기면 내 덕",
        "같은 팀도 붙잡을 수 있어요, 장난은 적당히",
        "지시자 말을 안 들으면 폭탄보다 지시자가 먼저 터져요",
        "바나나 껍질은 쓰레기통 대신 상대 발밑에",
        "상대 팀 블록을 열심히 밀었다면 조용히 모른 척하세요",
    };
    static int lastTip = -1;

    RectTransform tipBack;
    TMP_Text tipText;

    public static LoadingProgressManager GetInstance()
    {
        if (Inst == null)
        {
            Logger.LogError("LoadingManager 인스턴스가 존재하지 않습니다.");
            return null;
        }

        return Inst;
    }

    private void Start()
    {
        Hide();
    }

    public void Show()
    {
        LoadingBG.SetActive(true);
        LoadingImage.SetActive(true);
        LoadingText.SetActive(true);
        ShowTip();

        AudioManager.Inst.PlayBackgroundMusic("LoadingScene");

        LoadingProgress.Inst.LoadLoadingImg();
    }

    public void Hide()
    {
        LoadingBG.SetActive(false);
        LoadingImage.SetActive(false);
        LoadingText.SetActive(false);
        if (tipBack != null) tipBack.gameObject.SetActive(false);
    }

    void ShowTip()
    {
        if (tipBack == null) CreateTip();
        tipBack.gameObject.SetActive(true);
        // 바로 전에 나온 도움말은 빼고 고른다
        int index = UnityEngine.Random.Range(0, lastTip < 0 ? tips.Length : tips.Length - 1);
        if (lastTip >= 0 && index >= lastTip) index++;
        lastTip = index;
        tipText.text = tips[index];
        tipBack.sizeDelta = new Vector2(tipText.preferredWidth + TipPadding * 2.0f, TipHeight);
    }

    void CreateTip()
    {
        // 배경 그림이 복잡해 글자가 묻히지 않게 양 끝이 둥근 어두운 바탕을 깐다
        Image back = new GameObject("LoadingTip", typeof(RectTransform)).AddComponent<Image>();
        back.gameObject.layer = LoadingText.layer;
        back.sprite = CreateRoundSprite();
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = RoundSpriteSize / TipHeight;
        back.color = tipBackColor;
        back.raycastTarget = false;
        tipBack = back.rectTransform;
        tipBack.SetParent(LoadingText.transform.parent, false);
        tipBack.anchorMin = tipBack.anchorMax = tipBack.pivot = new Vector2(0.5f, 0.0f);
        tipBack.anchoredPosition = new Vector2(0.0f, TipBottom);

        // 글꼴은 로딩 화면의 제목과 같은 것을 쓴다
        tipText = Instantiate(LoadingText, tipBack).GetComponent<TMP_Text>();
        tipText.name = "Tip";
        tipText.fontSize = TipSize;
        tipText.enableWordWrapping = false;
        tipText.alignment = TextAlignmentOptions.Center;
        RectTransform tip = tipText.rectTransform;
        tip.anchorMin = Vector2.zero;
        tip.anchorMax = Vector2.one;
        tip.pivot = new Vector2(0.5f, 0.5f);
        tip.anchoredPosition = Vector2.zero;
        tip.sizeDelta = Vector2.zero;
    }

    // 가운데를 늘려 쓰는 흰 동그라미
    static Sprite CreateRoundSprite()
    {
        const int size = RoundSpriteSize;
        const float radius = size * 0.5f;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = i % size + 0.5f - radius;
            float y = i / size + 0.5f - radius;
            byte alpha = (byte)(Mathf.Clamp01(radius - Mathf.Sqrt(x * x + y * y)) * 255.0f);
            pixels[i] = new Color32(255, 255, 255, alpha);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        float border = radius - 1.0f;
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100.0f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

}
