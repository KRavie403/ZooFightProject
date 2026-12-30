using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SettingsController : Singleton<SettingsController>
{
    [Header("Root Settings UI")]
    public GameObject Settings;

    [Header("Canvas Groups")]
    public CanvasGroup SettingGroup;
    public CanvasGroup DisplayGroup;
    public CanvasGroup AudioGroup;
    public CanvasGroup ControlGroup;

    private bool _isESC = true;

    public bool IsESC
    {
        get => _isESC;
        set => _isESC = value;
    }

    [SerializeField] private MenuUI menuUI;

    // 설정 창이 열린 동안의 캔버스 순서. GameScene의 UI Canvas(100)보다 위에 그린다
    private const int openSortingOrder = 200;
    private Canvas _canvas;
    private int _closedSortingOrder;
    private KeyController _keyController;

    private Dictionary<string, CanvasGroup> _tabs;      // 카테고리 관리용

    private void Start()
    {
        _canvas = GetComponent<Canvas>();
        if (_canvas != null) _closedSortingOrder = _canvas.sortingOrder;
        _keyController = GetComponent<KeyController>();

        if (Settings != null)
            Settings.SetActive(false);

        CanvasGroupOff(SettingGroup);

        _tabs = new Dictionary<string, CanvasGroup>
        {
            { "Display", DisplayGroup },
            { "Audio", AudioGroup },
            { "Control", ControlGroup }
        };

    }

    private void Update()
    {
        ESC();
    }

    // ---------------------------
    // ▼ SETTINGS OPEN / CLOSE
    // ---------------------------
    public void OpenSettings()
    {
        if (Settings != null)
        {
            Settings.SetActive(true);
            _isESC = false;
            if (_canvas != null) _canvas.sortingOrder = openSortingOrder;
            CanvasGroupOn(SettingGroup);
            CanvasGroupOn(DisplayGroup);
            CanvasGroupOff(AudioGroup);
            CanvasGroupOff(ControlGroup);
        }
    }
    public void ClickContinue()
    {
        //Pause(false);
        CanvasGroupOff(SettingGroup);
    }
    public void ClickStart()
    {
        SceneManager.LoadScene("LoadingScene");
    }

    public void ClickDisplay()
    {
        CanvasGroupOn(DisplayGroup);
        CanvasGroupOff(AudioGroup);
        CanvasGroupOff(ControlGroup);
    }
    public void ClickAudio()
    {
        CanvasGroupOff(DisplayGroup);
        CanvasGroupOn(AudioGroup);
        CanvasGroupOff(ControlGroup);
    }
    public void ClickControl()
    {
        CanvasGroupOff(DisplayGroup);
        CanvasGroupOff(AudioGroup);
        CanvasGroupOn(ControlGroup);
    }


    public void ClickESC()
    {
        _isESC = true;
        CloseSettings();
    }

    // 닫을 때 키 입력 대기가 남아 있으면 다음에 누른 키가 지정되므로 함께 취소한다
    private void CloseSettings()
    {
        if (_keyController != null) _keyController.CancelBinding();
        CanvasGroupOff(SettingGroup);
        if (_canvas != null) _canvas.sortingOrder = _closedSortingOrder;
    }

    private void ESC()
    {
        // 설정에서 바꾼 메뉴 키는 게임 중에만 받는다 (로그인 화면에서 받으면 아이디를 입력하다 설정 창이 열린다).
        // 키 설정 창에서 ESC는 취소라 메뉴 키로 다시 지정할 수 없으므로, ESC는 항상 함께 받는다
        bool isMenuKeyDown = SceneManager.GetActiveScene().name == "GameScene"
            && Input.GetKeyDown(KeySetting.keys[KeyAction.Menu]);
        if (!Input.GetKeyDown(KeyCode.Escape) && !isMenuKeyDown)
            return;

        // 키 설정이 쓰는 입력(입력 대기, 중복 확인 취소, 방금 지정한 키)이면 설정 창은 그대로 둔다
        if (_keyController != null && _keyController.IsUsingEsc)
            return;

        if (SceneManager.GetActiveScene().name == "GameScene")
        {
            if (menuUI != null)
            {
                menuUI.ESC();
                return;
            }
        }

        // 기존 Settings 처리
        else if (_isESC)
        {
            _isESC = false;
            Logger.Log($"check 뭐지 _isESC 열 : {_isESC}");
            OpenSettings();
        }
        else
        {
            _isESC = true;
            Logger.Log($"check 뭐지 _isESC 닫 : {_isESC}");
            if (Settings != null)
                Settings.SetActive(false);
            CloseSettings();
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        menuUI = FindObjectOfType<MenuUI>();
    }

    private void CanvasGroupOn(CanvasGroup cg)
    {
        // 씬에 배치된 인스턴스(LoginScene) 없이 Inst로 자동 생성되면 CanvasGroup 필드가 비어 있다
        // (예: GameScene에서 바로 시작하는 싱글 테스트). 이때는 바꿀 UI가 없으므로 건너뛴다
        if (cg == null)
            return;

        cg.alpha = 1;
        cg.interactable = true;
        cg.blocksRaycasts = true;
    }
    public void CanvasGroupOff(CanvasGroup cg)
    {
        // 씬에 배치된 인스턴스(LoginScene) 없이 Inst로 자동 생성되면 CanvasGroup 필드가 비어 있다
        // (예: GameScene에서 바로 시작하는 싱글 테스트). 이때는 바꿀 UI가 없으므로 건너뛴다
        if (cg == null)
            return;

        cg.alpha = 0;
        cg.interactable = false;
        cg.blocksRaycasts = false;
    }
}



//public void ESC()
//{
//    if(Input.GetKeyDown(KeyCode.Escape))
//    {
//        if(_isESC && isSetESC) 
//        {
//            isSetESC = false;
//            CanvasGroupOn(SetGroup); 
//        }
//        else if(_isESC && !isSetESC) 
//        {
//            isSetESC = true;
//            CanvasGroupOff(SetGroup);
//        }
//        else if (!_isESC)
//        {
//            ClickESC();
//        }
//    }
//}

//void Pause(bool isPause)
//{
//    if (true == isPause)     // 일시정지 상태
//    {
//        Time.timeScale = 0;
//    }
//    else                            // 일시정지 해제
//    {
//        Time.timeScale = 1;
//    }
//}
