using System.Collections.Generic;
using BackEnd.Tcp;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 같은 팀 사람이 나가고 돌아오지 않으면, 남은 팀원에게 계속할지 대기실로 갈지 고르게 하는 창. GameSceneManager가 붙여서 쓴다.
/// 경기는 계속되므로 게임을 막지 않게 화면 오른쪽에 띄운다. 각자 고르고, 고르지 않으면 계속한다
/// </summary>
public class TeamLeaveUI : MonoBehaviour
{
    const float waitTime = 30.0f;       // 나간 사람이 돌아오기를 기다리는 시간(초)
    const float choiceTime = 120.0f;    // 고를 수 있는 시간(초)
    static readonly Vector2 panelSize = new Vector2(520.0f, 220.0f);
    const float rightMargin = 30.0f;

    // 지금 접속이 끊긴 팀원과, 그중 이미 답한(계속하기로 한) 팀원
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
            Continue();
            return;
        }

        // 메뉴가 열려 있는 동안에는 숨긴다 (남은 시간은 계속 흐른다)
        Show(elapsed >= waitTime && !MenuUI.IsOpen);
        if (panel != null && panel.activeSelf)
        {
            int seconds = Mathf.CeilToInt(left);
            text.text = $"팀원이 나갔습니다\n<size=26>계속 플레이하시겠습니까?  {seconds / 60}:{seconds % 60:00}</size>";
        }
    }

    // 접속이 끊긴 팀원 중 아직 답하지 않은 사람이 있는지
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

    void Continue()
    {
        answered.UnionWith(offline);
        elapsed = 0.0f;
        Show(false);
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
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1.0f, 0.5f);
        rect.anchoredPosition = Vector2.left * rightMargin;
        rect.sizeDelta = panelSize;
        text = panel.GetComponentInChildren<TMP_Text>(true);

        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        SetButton(buttons[0], "계속하기", Continue);
        // 플레이하다 잘못 눌러 나가지 않게 나가기 확인 창을 한 번 거친다
        SetButton(buttons[1], "대기실로", MenuUI.OpenQuitWarning);
    }

    static void SetButton(Button button, string label, System.Action action)
    {
        button.GetComponentInChildren<TMP_Text>(true).text = label;
        // 본뜬 버튼에는 나가기 확인 창의 동작이 연결되어 있으므로 새로 만든다
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            // 누른 버튼이 선택된 채로 남으면 점프 키(Space)로 다시 눌린다
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            action();
        });
    }
}
