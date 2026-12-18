using UnityEngine;

/// <summary>
/// 먹물 폭탄 등으로 시야가 가려질 때 화면 전체를 덮는 UI
/// 오브젝트는 항상 켜 두고 CanvasGroup의 alpha로 표시 여부를 바꾼다 (꺼져 있으면 Awake가 실행되지 않아 Inst를 찾을 수 없다)
/// PlayerController.GetBlind가 Inst를 통해 호출한다
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BlindOverlayUI : MonoBehaviour
{
    // 씬에 있는 오버레이. 플레이어는 런타임에 생성되는 프리팹이라 Inspector로 연결할 수 없어 정적 참조를 쓴다
    public static BlindOverlayUI Inst { get; private set; }

    CanvasGroup canvasGroup;

    void Awake()
    {
        Inst = this;
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
        Hide();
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
    /// <param name="power">가림 정도(0~1)</param>
    public void Show(float power)
    {
        canvasGroup.alpha = Mathf.Clamp01(power);
    }

    /// <summary>
    /// 시야 가림 해제
    /// </summary>
    public void Hide()
    {
        canvasGroup.alpha = 0.0f;
    }
}
