using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 먹물 폭탄 등으로 시야가 가려질 때 화면 전체를 덮는 UI.
/// 화면을 어둡게 하고 그 위에 여러 모양의 먹물 얼룩을 튀긴다. 얼룩의 모양과 자리는 맞을 때마다 다르다
/// 오브젝트는 항상 켜 두고 CanvasGroup의 alpha로 표시 여부를 바꾼다 (꺼져 있으면 Awake가 실행되지 않아 Inst를 찾을 수 없다)
/// PlayerController.GetBlind가 Inst를 통해 호출한다
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BlindOverlayUI : MonoBehaviour
{
    // 씬에 있는 오버레이. 플레이어는 런타임에 생성되는 프리팹이라 Inspector로 연결할 수 없어 정적 참조를 쓴다
    public static BlindOverlayUI Inst { get; private set; }

    const string splatPath = "Ink/InkSplat";
    const int splatKinds = 4;
    const int dripKind = 1;                 // 아래로 흘러내리는 모양 (InkSplat2). 거꾸로 서지 않게 조금만 돌린다
    // 화면을 나눈 칸마다 하나씩 두어 한쪽에 몰리지 않게 한다
    const int columns = 5;
    const int rows = 3;
    const float minSize = 0.14f;            // 화면 너비에 대한 얼룩의 크기
    const float maxSize = 0.32f;
    // 작은 얼룩 뒤에 깔리는 큰 얼룩. 화면을 가로로 나눠 하나씩 둔다
    const int bigCount = 3;
    const float minBigSize = 0.52f;
    const float maxBigSize = 0.72f;
    const float dimRate = 0.7f;             // 얼룩 뒤 화면을 어둡게 하는 정도
    const float popSpread = 0.3f;           // 얼룩이 차례로 튀는 시간
    const float popTime = 0.12f;
    const float fadeOutTime = 0.35f;

    class Splat
    {
        public Image image;
        public float delay;
        public float slideSpeed;
    }

    CanvasGroup canvasGroup;
    Image background;
    Splat[] splats;
    Sprite[] sprites;
    float showTime = 0.0f;
    bool isShowing = false;

    void Awake()
    {
        Inst = this;
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
        canvasGroup.alpha = 0.0f;
        background = GetComponent<Image>();
        LoadSprites();
    }

    void OnDestroy()
    {
        if (Inst == this)
        {
            Inst = null;
        }
    }

    /// <summary>
    /// 시야 가림 표시
    /// </summary>
    /// <param name="power">얼룩 뒤 화면을 어둡게 하는 정도(0~1)</param>
    public void Show(float power)
    {
        power = Mathf.Clamp01(power);
        if (background != null)
        {
            Color color = background.color;
            color.a = power * dimRate;
            background.color = color;
        }

        // 가려진 동안 다시 맞으면 얼룩을 그대로 두고 시간만 이어진다
        bool wasShowing = isShowing;
        isShowing = true;
        canvasGroup.alpha = 1.0f;
        if (wasShowing) return;

        showTime = 0.0f;
        PlaceSplats();
        UpdateSplats();
    }

    /// <summary>
    /// 시야 가림 해제
    /// </summary>
    public void Hide()
    {
        isShowing = false;
    }

    void Update()
    {
        if (canvasGroup.alpha <= 0.0f) return;

        showTime += Time.deltaTime;
        UpdateSplats();
        if (!isShowing) canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 0.0f, Time.deltaTime / fadeOutTime);
    }

    void LoadSprites()
    {
        sprites = new Sprite[splatKinds];
        for (int i = 0; i < splatKinds; i++) sprites[i] = Resources.Load<Sprite>(splatPath + (i + 1));

        splats = new Splat[bigCount + columns * rows];
        for (int i = 0; i < splats.Length; i++)
        {
            GameObject obj = new GameObject("InkSplat", typeof(RectTransform));
            obj.layer = gameObject.layer;
            obj.transform.SetParent(transform, false);
            Image image = obj.AddComponent<Image>();
            image.raycastTarget = false;
            splats[i] = new Splat { image = image };
        }
    }

    void PlaceSplats()
    {
        Vector2 screen = ((RectTransform)transform).rect.size;
        int firstKind = Random.Range(0, splatKinds);
        for (int i = 0; i < splats.Length; i++)
        {
            // 이웃한 칸끼리 같은 모양이 되지 않게 돌아가며 쓴다. 흘러내리는 모양은 맨 아랫줄에 두지 않는다
            bool isBig = i < bigCount;
            int cell = isBig ? i : i - bigCount;
            int row = isBig ? 0 : cell / columns;
            int kind = (firstKind + cell + row) % splatKinds;
            if (kind == dripKind && !isBig && row == 0) kind = 0;

            Splat splat = splats[i];
            splat.image.sprite = sprites[kind];
            splat.image.enabled = sprites[kind] != null;
            // 겹친 얼룩끼리 구분되게 밝기를 조금씩 다르게 한다
            float shade = isBig ? Random.Range(0.5f, 0.6f) : Random.Range(0.75f, 1.0f);
            splat.image.color = new Color(shade, shade, shade, 1.0f);
            splat.delay = isBig ? Random.Range(0.0f, popSpread * 0.3f) : Random.Range(0.0f, popSpread);
            splat.slideSpeed = screen.y * (kind == dripKind ? Random.Range(0.02f, 0.035f) : Random.Range(0.0f, 0.008f));

            RectTransform rect = splat.image.rectTransform;
            float x = isBig
                ? (cell + 0.5f + Random.Range(-0.2f, 0.2f)) / bigCount - 0.5f
                : (cell % columns + 0.5f + Random.Range(-0.35f, 0.35f)) / columns - 0.5f;
            float y = isBig
                ? Random.Range(-0.25f, 0.25f)
                : (row + 0.5f + Random.Range(-0.3f, 0.3f)) / rows - 0.5f;
            rect.anchoredPosition = new Vector2(x * screen.x, y * screen.y);
            rect.sizeDelta = Vector2.one * (screen.x * (isBig ? Random.Range(minBigSize, maxBigSize) : Random.Range(minSize, maxSize)));
            rect.localRotation = Quaternion.Euler(0.0f, 0.0f, kind == dripKind ? Random.Range(-10.0f, 10.0f) : Random.Range(0.0f, 360.0f));
        }
    }

    // 얼룩이 튀어 붙는 크기 변화와 흘러내림
    void UpdateSplats()
    {
        foreach (Splat splat in splats)
        {
            float rate = Mathf.Clamp01((showTime - splat.delay) / popTime);
            float overshoot = 1.0f + 0.12f * Mathf.Sin(rate * Mathf.PI);
            splat.image.rectTransform.localScale = Vector3.one * (rate * overshoot);
            if (rate >= 1.0f) splat.image.rectTransform.anchoredPosition += Vector2.down * (splat.slideSpeed * Time.deltaTime);
        }
    }
}
