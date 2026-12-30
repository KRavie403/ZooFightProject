using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 같은 팀 사람이 나가면 돌아오기를 기다리는 시간을 보여 주고, 그래도 돌아오지 않으면 남은 팀원이 대기실로 갈 수 있게 하는 창. GameSceneManager가 붙여서 쓴다.
/// 경기는 계속되므로 게임을 막지 않게 화면 오른쪽 위에 얇게 띄운다. 각자 고르고, 누르지 않으면 계속한다.
/// 나간 사람이 모두 돌아오면 닫는다
/// </summary>
public class TeamLeaveUI : MonoBehaviour
{
    // 플레이 중에는 마우스를 움직이면 시점이 돌아가 버튼을 누르기 어려우므로 키로도 누른다
    const KeyCode lobbyKey = KeyCode.L;

    // 배치 (1920x1080 기준). 창 그림이 알약 모양이라 양 끝은 높이의 절반만큼 둥글다
    static readonly Vector2 panelSize = new Vector2(500.0f, 112.0f);
    static readonly Vector2 buttonSize = new Vector2(164.0f, 56.0f);
    const float screenMargin = 32.0f;
    const float frameWidth = 6.0f;          // 주황 테두리 굵기
    const float textPadding = 48.0f;        // 창 왼쪽 끝에서 글까지
    const float buttonPadding = 28.0f;      // 창 오른쪽 끝에서 버튼까지. 위아래 여백과 같다
    const float textOffset = -3.0f;         // 두 줄일 때 글이 위로 치우치는 것을 맞춘다
    const float gap = 24.0f;                // 글과 버튼 사이
    const float keySize = 28.0f;            // 버튼 안의 키 표시
    const float keyPadding = 26.0f;         // 버튼 왼쪽 끝에서 키 표시까지
    static readonly Color titleColor = new Color32(255, 248, 234, 255);
    static readonly Color waitingButtonColor = new Color(0.58f, 0.46f, 0.44f, 1.0f);     // 아직 누를 수 없는 버튼에 곱하는 색
    static readonly Color labelColor = new Color32(84, 44, 30, 255);

    GameObject panel;
    TMP_Text text;
    Button lobbyButton;
    TMP_Text lobbyLabel;
    GameObject keyMark;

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
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        if (match == null || !IsPlaying())
        {
            Show(false);
            return;
        }

        bool isOffline = match.IsTeammateOffline();
        match.UpdateTeammateWait(isOffline, Time.unscaledDeltaTime);
        if (!isOffline)
        {
            Show(false);
            return;
        }

        // 메뉴가 열려 있는 동안에는 숨긴다 (기다리는 시간은 계속 흐른다)
        Show(!MenuUI.IsOpen);
        if (panel == null || !panel.activeSelf) return;

        float left = match.TeammateWaitLeft;
        Refresh(left);
        if (left <= 0.0f && Input.GetKeyDown(lobbyKey)) OpenQuitWarning();
    }

    // 기다리는 동안에는 버튼 자리에 남은 시간을, 다 지나면 대기실로 가는 버튼을 보여 준다
    void Refresh(float left)
    {
        bool canLeave = left <= 0.0f;
        lobbyButton.interactable = canLeave;
        keyMark.SetActive(canLeave);
        // 키 표시가 있으면 나머지 자리의 가운데에, 없으면 버튼 가운데에 둔다
        lobbyLabel.rectTransform.offsetMin = canLeave ? new Vector2(keyPadding + keySize, 0.0f) : Vector2.zero;
        lobbyLabel.rectTransform.offsetMax = canLeave ? new Vector2(-keyPadding * 0.5f, 0.0f) : Vector2.zero;
        text.rectTransform.anchoredPosition = new Vector2(text.rectTransform.anchoredPosition.x, canLeave ? textOffset : 0.0f);
        lobbyLabel.color = canLeave ? labelColor : titleColor;

        if (canLeave)
        {
            text.text = "팀원이 나갔습니다\n<size=24><color=#E3C3B4>대기실로 돌아갈 수 있습니다</color></size>";
            lobbyLabel.text = "대기실로";
        }
        else
        {
            int seconds = Mathf.CeilToInt(left);
            text.text = "팀원이 나갔습니다";
            lobbyLabel.text = $"{seconds / 60}:{seconds % 60:00}";
        }
    }

    // 승패가 정해지기 전의 게임 중인지
    static bool IsPlaying()
    {
        Gamemanager game = Gamemanager.GetInstance();
        return game != null && game.GetGameState() == Gamemanager.GameState.InGame && !game.IsGameEnd;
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
        text.rectTransform.offsetMin = new Vector2(textPadding, 0.0f);
        text.rectTransform.offsetMax = new Vector2(-(buttonPadding + buttonSize.x + gap), 0.0f);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableWordWrapping = false;
        text.fontSize = 32.0f;
        text.lineSpacing = 16.0f;
        text.color = titleColor;

        // 누르지 않으면 계속하므로 버튼은 대기실로 하나만 둔다
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        lobbyButton = buttons[1];
        lobbyLabel = lobbyButton.GetComponentInChildren<TMP_Text>(true);
        keyMark = buttons[0].gameObject;
        SetLobbyButton(frame.sprite);
        SetKeyMark(buttons[0], lobbyButton.transform);
    }

    // 남는 취소 버튼을 대기실로 버튼 안의 키 표시로 쓴다
    static void SetKeyMark(Button button, Transform parent)
    {
        RectTransform rect = (RectTransform)button.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.0f, 0.5f);
        rect.anchoredPosition = Vector2.right * keyPadding;
        rect.sizeDelta = Vector2.one * keySize;
        Image image = button.image;
        image.color = labelColor;
        image.raycastTarget = false;
        Destroy(button);

        TMP_Text key = rect.GetComponentInChildren<TMP_Text>(true);
        key.text = lobbyKey.ToString();
        key.fontSize = 21.0f;
        key.color = titleColor;
        key.raycastTarget = false;
    }

    // 플레이하다 잘못 눌러 나가지 않게 나가기 확인 창을 한 번 거친다
    static void OpenQuitWarning()
    {
        // 누른 버튼이 선택된 채로 남으면 점프 키(Space)로 다시 눌린다
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        MenuUI.OpenQuitWarning();
    }

    // 알약 모양 그림의 양 끝이 찌그러지지 않고 반원이 되게 맞춘다
    static void FitPill(Image image, float height)
    {
        Sprite sprite = image.sprite;
        float spriteHeight = sprite.rect.height * image.canvas.referencePixelsPerUnit / sprite.pixelsPerUnit;
        image.pixelsPerUnitMultiplier = spriteHeight / height;
    }

    void SetLobbyButton(Sprite sprite)
    {
        Button button = lobbyButton;
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1.0f, 0.5f);
        rect.anchoredPosition = Vector2.left * buttonPadding;
        rect.sizeDelta = buttonSize;
        button.image.sprite = sprite;
        button.image.color = Color.white;
        FitPill(button.image, buttonSize.y);

        ColorBlock colors = button.colors;
        colors.disabledColor = waitingButtonColor;
        button.colors = colors;
        lobbyLabel.fontSize = 28.0f;

        // 본뜬 버튼에는 나가기 확인 창의 동작이 연결되어 있으므로 새로 만든다
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(OpenQuitWarning);
    }
}
