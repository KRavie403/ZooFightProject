using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class MenuUI : MonoBehaviour
{
    public GameObject Menu;
    public CanvasGroup MenuGroup;
    public GameObject WarningPopup;

    private SettingsController settingsController;
    private bool _settingOpened = false;

    // 메뉴는 씬에서 꺼져 있고, MenuUI는 MenuManager(ESC 키)와 Menu(버튼) 두 곳에 붙어 있다.
    // 각자 값을 따로 들고 있으면 어긋나므로 메뉴 오브젝트의 상태로 판단한다
    private bool IsMenuOpen => Menu.activeSelf && MenuGroup.alpha > 0;

    private static MenuUI current;

    // 게임 중 메뉴가 열려 있는지 (메뉴에서 연 설정 창 포함). 열려 있는 동안 캐릭터와 카메라 입력을 받지 않는다
    public static bool IsOpen => current != null && current.IsMenuOpen;

    private void Awake()
    {
        current = this;
    }

    // Start is called before the first frame update
    private void Start()
    {
        // Menu에 붙은 쪽은 메뉴를 처음 열 때 Start가 실행되므로, 열려 있으면 닫지 않는다
        // (OpenQuitWarning으로 처음 열면 확인 창도 함께 떠 있다)
        if (!IsMenuOpen)
        {
            CloseMenu();
            WarningPopup.SetActive(false);
        }

        settingsController = SettingsController.Inst;
    }

    private void Update()
    {
        // 확인 창이 떠 있는 동안 다른 사람이 나가거나 돌아오면 탈주 여부가 바뀐다
        if (WarningPopup.activeSelf) RefreshWarningText();
    }

    public void ClickESC()
    {
        _settingOpened = true;
    }

    public void ESC()
    {
        // 결과 화면에서는 메뉴를 열지 않고 바로 메인 화면으로 나간다
        Gamemanager.GameState state = Gamemanager.GetInstance().GetGameState();
        if (state == Gamemanager.GameState.Over)
        {
            // 결과 연출 중이면 순위 패널까지만 건너뛴다
            if (GameSceneManager.GetInstance().SkipResultIntro()) return;
            ClickQuit();
            return;
        }
        if (state == Gamemanager.GameState.Result) return;

        if (!IsMenuOpen)
        {
            Menu.SetActive(true);
            CanvasGroupOn(MenuGroup);
            return;
        }

        if (!SettingsController.Inst.IsESC)
        {
            SettingsController.Inst.ClickESC();
            return;
        }

        // 나가기 확인 창이 떠 있으면 그 창만 닫는다 (확인 창의 취소 버튼도 이 함수를 부른다)
        if (WarningPopup.activeSelf)
        {
            HideWarningPopup();
            return;
        }

        CloseMenu();
    }

    /// <summary>
    /// 결과 화면이 나올 때 열려 있던 메뉴, 설정 창, 나가기 확인 창을 닫는다
    /// </summary>
    public static void CloseForResult()
    {
        if (!IsOpen) return;
        if (!SettingsController.Inst.IsESC) SettingsController.Inst.ClickESC();
        current.WarningPopup.SetActive(false);
        current.CloseMenu();
    }

    /// <summary>
    /// 메뉴를 열고 나가기 확인 창까지 띄운다
    /// </summary>
    public static void OpenQuitWarning()
    {
        if (current == null) return;
        current.Menu.SetActive(true);
        current.CanvasGroupOn(current.MenuGroup);
        current.ShowWarningPopup();
    }

    /// <summary>
    /// 나가기 확인 창과 같은 모양의 창을 메뉴 바로 아래 순서에 꺼진 채로 만든다. 문구와 버튼 동작은 부른 쪽에서 바꾼다
    /// </summary>
    public static GameObject CreatePopup(string popupName)
    {
        if (current == null) return null;
        GameObject popup = Instantiate(current.WarningPopup, current.Menu.transform.parent);
        popup.name = popupName;
        popup.SetActive(false);
        popup.transform.SetSiblingIndex(current.Menu.transform.GetSiblingIndex());
        return popup;
    }

    private void CloseMenu()
    {
        CanvasGroupOff(MenuGroup);
        Menu.SetActive(false);
    }

    public void ClickContinue()
    {
        CloseMenu();
    }

    // WarningPopup을 활성화하는 함수
    public void ShowWarningPopup()
    {
        if (WarningPopup != null)
        {
            RefreshWarningText();
            WarningPopup.SetActive(true);
        }
        else
        {
            Debug.LogError("WarningPopup 경고창이 할당되었습니다");
        }
    }

    // 지금 나가면 어떻게 되는지에 맞춰 확인 창의 문구를 바꾼다
    private void RefreshWarningText()
    {
        TMP_Text text = WarningPopup.GetComponentInChildren<TMP_Text>(true);
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        if (text == null || match == null) return;

        if (match.IsDesertion())
            text.text = "지금 나가면 탈주로 처리되며\n탈주에 따른 불이익이 있습니다";
        else if (match.IsOfflineMode)
            text.text = "정말로 나가시겠습니까?";
        else
            text.text = "지금 나가도 탈주로 처리되지 않습니다\n정말로 나가시겠습니까?";
    }

    // WarningPopup을 비활성화하는 함수
    public void HideWarningPopup()
    {
        if (WarningPopup != null)
        {
            WarningPopup.SetActive(false);
        }
        else
        {
            Debug.LogError("WarningPopup 경고창이 할당되지 않았습니다.");
        }
    }

    public void ClickQuit()
    {
        // 게임이 끝난 뒤(결과 화면)에는 결과를 서버에 올린 다음 메인 메뉴로 돌아간다
        // (OnMatchResult 응답 → Result 상태 → OnGameResult + 메인 메뉴 씬 전환)
        if (Gamemanager.GetInstance().GetGameState() == Gamemanager.GameState.Over)
        {
            WorldManager.Inst.OnGameEnd();
            return;
        }

        // 게임 중에 나가면 방에서 바로 나가지므로 먼저 확인 창을 띄운다. 확인 창의 나가기 버튼도 이 함수를 부른다
        if (!WarningPopup.activeSelf)
        {
            ShowWarningPopup();
            return;
        }

        if (BackEndMatchManager.GetInstance().IsOfflineMode)
        {
            // 싱글 테스트 모드: 로그인하지 않아 돌아갈 메인 메뉴가 없다
            WorldManager.Inst.OnGameResult();
            return;
        }

        // 연결이 끊기기 전(Result 상태로 바꾸기 전)에 탈주인지 판단한다
        if (BackEndMatchManager.GetInstance().IsDesertion()) BackEndMatchManager.GetInstance().StartMatchPenalty();

        // 결과를 올리지 않고 게임 서버에서 나간 뒤 메인 메뉴로 돌아간다 (Result 상태 → OnGameResult + 메인 메뉴 씬 전환)
        Gamemanager.GetInstance().ChangeState(Gamemanager.GameState.Result);
    }

    public void OnSettingsButtonClick()
    {
        if (SettingsController.Inst != null)
        {
            _settingOpened = true;
            SettingsController.Inst.OpenSettings();
        }
        else
        {
            Logger.LogWarning("SettingsController 인스턴스를 찾을 수 없습니다.");
        }
    }

    public void CanvasGroupOn(CanvasGroup cg)
    {
        cg.alpha = 1;
        cg.interactable = true;
        cg.blocksRaycasts = true;
    }
    public void CanvasGroupOff(CanvasGroup cg)
    {
        cg.alpha = 0;
        cg.interactable = false;
        cg.blocksRaycasts = false;
    }
}
