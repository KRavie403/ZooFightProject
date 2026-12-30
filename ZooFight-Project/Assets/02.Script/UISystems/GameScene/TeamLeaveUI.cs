using System.Collections.Generic;
using BackEnd.Tcp;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 같은 팀 사람이 나가고 돌아오지 않으면, 남은 팀원에게 대기실로 갈 수 있음을 알리는 창. GameSceneManager가 붙여서 쓴다.
/// 경기는 계속되므로 게임을 막지 않게 화면 오른쪽 위에 얇게 띄운다. 각자 고르고, 누르지 않으면 계속한다
/// </summary>
public class TeamLeaveUI : MonoBehaviour
{
    const float waitTime = 30.0f;       // 나간 사람이 돌아오기를 기다리는 시간(초)
    const float choiceTime = 120.0f;    // 고를 수 있는 시간(초)

    // 배치 (1920x1080 기준). 창 그림이 알약 모양이라 양 끝은 높이의 절반만큼 둥글다
    static readonly Vector2 panelSize = new Vector2(472.0f, 112.0f);
    static readonly Vector2 buttonSize = new Vector2(136.0f, 56.0f);
    const float screenMargin = 32.0f;
    const float frameWidth = 6.0f;          // 주황 테두리 굵기
    const float textPadding = 48.0f;        // 창 왼쪽 끝에서 글까지
    const float buttonPadding = 28.0f;      // 창 오른쪽 끝에서 버튼까지. 위아래 여백과 같다
    const float textOffset = -3.0f;         // 글꼴의 아래 여백만큼 글이 위로 치우치는 것을 맞춘다
    const float gap = 24.0f;                // 글과 버튼 사이
    static readonly Color titleColor = new Color32(255, 248, 234, 255);
    static readonly Color labelColor = new Color32(84, 44, 30, 255);

    // 지금 접속이 끊긴 팀원과, 그중 이미 물어본(시간이 지나 창을 닫은) 팀원
    readonly HashSet<SessionId> offline = new HashSet<SessionId>();
    readonly HashSet<SessionId> answered = new HashSet<SessionId>();

    float elapsed;
    GameObject panel;
    TMP_Text text;

    static TeamLeaveUI current;

    // 마우스가 창 위에 있는지. 버튼을 누를 때 아이템을 던지는 등 게임 조작이 함께 되지 않게 한다
    public static bool IsPointerOver => current != null && current.panel != null && current.panel.activeSelf
        && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)current.panel.transform, Input.mousePosition);

    void Awake()
    {
        current = this;
    }

    void Update()
    {
        if (!IsWaitingAnswer())
        {
            elapsed = 0.0f;
            Show(false);
            return;
        }

        elapsed += Time.unscaledDeltaTime;
        float left = waitTime + choiceTime - elapsed;
        if (left <= 0.0f)
        {
            // 누르지 않으면 계속하는 것으로 보고 다시 묻지 않는다
            answered.UnionWith(offline);
            elapsed = 0.0f;
            Show(false);
            return;
        }

        // 메뉴가 열려 있는 동안에는 숨긴다 (남은 시간은 계속 흐른다)
        Show(elapsed >= waitTime && !MenuUI.IsOpen);
        if (panel != null && panel.activeSelf)
        {
            int seconds = Mathf.CeilToInt(left);
            text.text = $"팀원이 나갔습니다\n<size=24><color=#E3C3B4>대기실로 돌아갈 수 있습니다</color>  <color=#FFC828>{seconds / 60}:{seconds % 60:00}</color></size>";
        }
    }

    // 접속이 끊긴 팀원 중 아직 묻지 않은 사람이 있는지
    bool IsWaitingAnswer()
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        Gamemanager game = Gamemanager.GetInstance();
        if (match == null || game == null || game.GetGameState() != Gamemanager.GameState.InGame || game.IsGameEnd) return false;

        match.GetOfflineTeammates(offline);
        // 돌아온 사람이 다시 나가면 새로 묻는다
        answered.IntersectWith(offline);
        return !offline.IsSubsetOf(answered);
    }

    void Show(bool isShown)
    {
        if (isShown && panel == null) CreatePanel();
        if (panel != null && panel.activeSelf != isShown) panel.SetActive(isShown);
    }

    // 나가기 확인 창을 본떠 만든다
    void CreatePanel()
    {
        panel = MenuUI.CreatePopup("TeamLeavePopup");
        if (panel == null) return;

        RectTransform rect = (RectTransform)panel.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = -Vector2.one * screenMargin;
        rect.sizeDelta = panelSize;

        Image frame = panel.GetComponent<Image>();
        FitPill(frame, panelSize.y);
        Image inside = panel.transform.GetChild(0).GetComponent<Image>();
        inside.rectTransform.sizeDelta = -Vector2.one * frameWidth * 2.0f;
        FitPill(inside, panelSize.y - frameWidth * 2.0f);

        text = panel.GetComponentInChildren<TMP_Text>(true);
        text.rectTransform.offsetMin = new Vector2(textPadding, textOffset);
        text.rectTransform.offsetMax = new Vector2(-(buttonPadding + buttonSize.x + gap), textOffset);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableWordWrapping = false;
        text.fontSize = 32.0f;
        text.lineSpacing = 16.0f;
        text.color = titleColor;

        // 누르지 않으면 계속하므로 버튼은 대기실로 하나만 둔다
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        buttons[0].gameObject.SetActive(false);
        SetLobbyButton(buttons[1], frame.sprite);
    }

    // 알약 모양 그림의 양 끝이 찌그러지지 않고 반원이 되게 맞춘다
    static void FitPill(Image image, float height)
    {
        Sprite sprite = image.sprite;
        float spriteHeight = sprite.rect.height * image.canvas.referencePixelsPerUnit / sprite.pixelsPerUnit;
        image.pixelsPerUnitMultiplier = spriteHeight / height;
    }

    static void SetLobbyButton(Button button, Sprite sprite)
    {
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1.0f, 0.5f);
        rect.anchoredPosition = Vector2.left * buttonPadding;
        rect.sizeDelta = buttonSize;
        button.image.sprite = sprite;
        button.image.color = Color.white;
        FitPill(button.image, buttonSize.y);

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        label.text = "대기실로";
        label.fontSize = 28.0f;
        label.color = labelColor;

        // 본뜬 버튼에는 나가기 확인 창의 동작이 연결되어 있으므로 새로 만든다
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            // 누른 버튼이 선택된 채로 남으면 점프 키(Space)로 다시 눌린다
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            // 플레이하다 잘못 눌러 나가지 않게 나가기 확인 창을 한 번 거친다
            MenuUI.OpenQuitWarning();
        });
    }
}
