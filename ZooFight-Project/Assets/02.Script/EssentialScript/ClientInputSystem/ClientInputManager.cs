using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
//using UnityEditor.Searcher;
using UnityEngine;

public class ClientInputManager : Singleton<ClientInputManager>
{

    public Vector3 WorldMousePos;
    public Vector2 ScreenMousePos;


    private void Awake()
    {
    }

    bool isKeyDown;

    // 플레이어의 게임이 시작되었는지 확인
    bool isSessionStart = false;

    // 플레이어의 게임이 종료되었는지 확인
    bool isGameOver = false;

    // Update is called once per frame
    void Update()
    {
        // 내 캐릭터가 정해지기 전이거나 캐릭터가 없는 씬이면 입력을 보낼 곳이 없다
        if (Gamemanager.Inst.currentPlayer == null) return;

        // 테스트용
        // 승패가 정해진 뒤에는 새 동작을 시작하지 않는다 (승패 모션 유지). 누르고 있던 키를 떼는 것은 처리한다
        // 메뉴가 열린 동안에도 같다
        // 시작 카운트다운이 끝나기 전에도 같다
        // 팀원 이탈 창의 버튼을 누르는 클릭은 게임 조작으로 받지 않는다
        bool isClickOnPopup = Input.GetMouseButtonDown(0) && TeamLeaveUI.IsPointerOver;
        if (!IsPlayEnded && !IsBeforeStart && !MenuUI.IsOpen && !isClickOnPopup) InputKeyDown();
        SyncRunOnStart();
        InputKeyStay();
        InputKeyUp();
        UpdateMoveAxis();
        MouseAxis();

        #region 인게임용
        //var manager = BackEndMatchManager.GetInstance();

        //bool canProcessInput = !manager.isServerConnected || (isSessionStart && !isGameOver);

        //if (!canProcessInput)
        //    return;

        //InputKeyDown();
        //InputKeyStay();
        //InputKeyUp();
        //MouseAxis();


        //if (Input.GetMouseButtonDown(0))
        //{
        //    //RangeUse(RangeTypeSetting.keys[0].GetComponent<IRangeEvent>().comp);
        //    //ItemSystem.Inst.UseItem(Gamemanager.Inst.currentPlayer.curItems);
        //}
        #endregion
    }

    // 승패가 정해졌거나 결과 화면으로 넘어갔는지
    bool IsPlayEnded
    {
        get
        {
            Gamemanager.GameState state = Gamemanager.Inst.GetGameState();
            return Gamemanager.Inst.IsGameEnd
                || state == Gamemanager.GameState.Over
                || state == Gamemanager.GameState.Result;
        }
    }

    // 게임 씬에 들어왔지만 아직 시작하지 않았는지 (다른 플레이어 대기, 시작 카운트다운)
    bool IsBeforeStart
    {
        get
        {
            Gamemanager.GameState state = Gamemanager.Inst.GetGameState();
            return state == Gamemanager.GameState.Ready || state == Gamemanager.GameState.Start;
        }
    }

    bool wasBeforeStart = false;

    // 카운트다운 중에 누른 달리기 키는 무시되므로, 누른 채로 시작하면 바로 달리게 한다
    void SyncRunOnStart()
    {
        bool isBeforeStart = IsBeforeStart;
        if (wasBeforeStart && !isBeforeStart && !IsPlayEnded && !MenuUI.IsOpen
            && Input.GetKey(KeySetting.keys[KeyAction.Run]))
        {
            Gamemanager.Inst.currentPlayer.SetRunning(true);
        }
        wasBeforeStart = isBeforeStart;
    }

    // 테스트 키(ItemCreate)로 아이템을 받을 수 있는지. 매치에서는 게임이 진행 중일 때만 받는다
    // 매치 없이 바로 연 테스트 씬은 상태가 처음 값(Login)에 머무르므로 그대로 허용한다
    bool CanCreateItem
    {
        get
        {
            Gamemanager.GameState state = Gamemanager.Inst.GetGameState();
            return state == Gamemanager.GameState.InGame || state == Gamemanager.GameState.Login;
        }
    }

    // 같은 축의 두 키가 함께 눌렸을 때 나중에 누른 쪽 (+1: 앞/오른쪽, -1: 뒤/왼쪽)
    int lastPressedY = 0;
    int lastPressedX = 0;

    /// <summary>
    /// 이동 축을 매 프레임 현재 눌린 방향키로 다시 계산한다.
    /// 키를 뗄 때 축을 0으로 지우면, 반대쪽 키를 누르고 있어도 그 프레임에 정지로 처리되어 애니메이션이 끊긴다.
    /// 같은 축의 두 키가 함께 눌리면 나중에 누른 키를 따른다
    /// </summary>
    void UpdateMoveAxis()
    {
        PlayerController player = Gamemanager.Inst.currentPlayer;
        if (player == null) return;

        // 승패 모션을 하는 채로 미끄러지지 않게 멈춘다. 시작하기 전과 메뉴가 열린 동안에도 멈춘다
        if (IsPlayEnded || IsBeforeStart || MenuUI.IsOpen)
        {
            player.AxisX = 0;
            player.AxisY = 0;
            return;
        }

        bool forward = Input.GetKey(KeySetting.keys[KeyAction.Forward]);
        bool backward = Input.GetKey(KeySetting.keys[KeyAction.Backward]);
        bool left = Input.GetKey(KeySetting.keys[KeyAction.Left]);
        bool right = Input.GetKey(KeySetting.keys[KeyAction.Right]);

        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Forward])) lastPressedY = +1;
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Backward])) lastPressedY = -1;
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Right])) lastPressedX = +1;
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Left])) lastPressedX = -1;

        int y = (forward && backward) ? lastPressedY : (forward ? 1 : (backward ? -1 : 0));
        int x = (left && right) ? lastPressedX : (right ? 1 : (left ? -1 : 0));

        // 키 반전 상태이상이면 방향을 뒤집는다 (기존 InputKeyStay와 같은 규칙)
        if (player.isKeyReverse)
        {
            x = -x;
            y = -y;
        }

        player.AxisX = x;
        player.AxisY = y;
    }

    public void MouseAxis()
    {
        CharacterCamera targetCamera = Gamemanager.Inst.currentPlayer.TargetCamera;
        if (targetCamera == null) return;

        // 마우스 좌우는 캐릭터의 몸도 돌리므로 시작하기 전과 승패가 정해진 뒤에는 받지 않는다
        if (IsBeforeStart || IsPlayEnded || MenuUI.IsOpen)
        {
            targetCamera.AxisX = 0;
            targetCamera.AxisY = 0;
            return;
        }

        targetCamera.AxisX = Input.GetAxis("Mouse X") * MouseSensitivity.Rate;
        targetCamera.AxisY = Input.GetAxis("Mouse Y") * MouseSensitivity.Rate;

        //Gamemanager.Inst.currentPlayer.GetComponentInChildren<CharacterCamera>().AxisX
        //    = Input.GetAxis("Mouse X");
        //Gamemanager.Inst.currentPlayer.GetComponentInChildren<CharacterCamera>().AxisY
        //    = Input.GetAxis("Mouse Y");
    }

    public void RangeUse(Component rangeChecker)
    {
        if(rangeChecker.GetComponent<IRangeEvent>() != null)
        {
            Ray ray = Gamemanager.Inst.currentPlayer.TargetCamera.myCam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                // 
                rangeChecker.GetComponent<IRangeEvent>().RouteStart(hit.point);
            }
            //rangeChecker.GetComponent<IRangeEvent>().RouteStart(Gamemanager.Inst.currentPlayer.TargetCamera.myCam.ScreenToWorldPoint(Input.mousePosition));
        }
    }

    public void InputKeyDown()
    {

        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Backward]))
        {

        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Left]))
        {

        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Right]))
        {

        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Jump]))
        {
            Gamemanager.Inst.currentPlayer.Jump();
            //Gamemanager.Inst.currentPlayer.CharacterJump();
        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Attack]))
        {

        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Selectskill]))
        {

            if (Gamemanager.Inst.currentPlayer == null) return;
            Gamemanager.Inst.currentPlayer.ItemReady();

            //ItemSystem.Inst.RangeViewer.gameObject.SetActive(!(ItemSystem.Inst.RangeViewer.gameObject.activeSelf));
        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Usingskill]))
        {
            if (Gamemanager.Inst.currentPlayer == null) return;
            Logger.Log("key check: 아이템 사용 버튼 눌리는 중");
            Gamemanager.Inst.currentPlayer.ItemUse();
        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Discard]))
        {
            Gamemanager.Inst.currentPlayer.DiscardItem();
        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Grab]))
        {
            Gamemanager.Inst.currentPlayer.Grab();
        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Menu]))
        {

        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.Run]))
        {
            Gamemanager.Inst.currentPlayer.SetRunning(true);
        }
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.ItemCreate]) && CanCreateItem)
        {
            Logger.Log("key check: 아이템 생성 버튼 눌리는 중");
            Gamemanager.Inst.currentPlayer.GetItem();
            //ItemSystem.Inst.GiveItem(Gamemanager.Inst.currentPlayer,ItemSystem.Inst.RandomItemSelect());
        }

    }

    public void InputKeyStay()
    {
        // 출발가속 미적용으로 변경
        if (Input.GetKey(KeySetting.keys[KeyAction.Forward]))
        {
            // 이동 축은 UpdateMoveAxis에서 매 프레임 현재 눌린 키로 계산한다

            // 출발가속 적용시 코드
            //Gamemanager.Inst.currentPlayer.AxisY - Time.deltaTime :
            //Gamemanager.Inst.currentPlayer.AxisY + Time.deltaTime;

            //Gamemanager.Inst.currentPlayer.AxisY += Time.deltaTime;
        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Backward]))
        {
            // 이동 축은 UpdateMoveAxis에서 매 프레임 현재 눌린 키로 계산한다
            // 출발가속 적용시 코드
            //Gamemanager.Inst.currentPlayer.AxisY + Time.deltaTime :
            //Gamemanager.Inst.currentPlayer.AxisY - Time.deltaTime;

            //Gamemanager.Inst.currentPlayer.AxisY -= Time.deltaTime;
        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Left]))
        {
            // 이동 축은 UpdateMoveAxis에서 매 프레임 현재 눌린 키로 계산한다
            // 출발가속 적용시 코드
            //Gamemanager.Inst.currentPlayer.AxisX + Time.deltaTime :
            //Gamemanager.Inst.currentPlayer.AxisX - Time.deltaTime;

            //Gamemanager.Inst.currentPlayer.AxisX -= Time.deltaTime;
        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Right]))
        {
            // 이동 축은 UpdateMoveAxis에서 매 프레임 현재 눌린 키로 계산한다

            // 출발가속 적용시 코드
            //Gamemanager.Inst.currentPlayer.AxisX - Time.deltaTime :
            //Gamemanager.Inst.currentPlayer.AxisX + Time.deltaTime;

            //Gamemanager.Inst.currentPlayer.AxisX += Time.deltaTime;
        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Jump]))
        {

        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Attack]))
        {

        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Selectskill]))
        {

        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Usingskill]))
        {

        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Grab]))
        {

        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Menu]))
        {

        }
        if (Input.GetKey(KeySetting.keys[KeyAction.Run]))
        {

        }

    }

    public void InputKeyUp()
    {

        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Forward]))
        {
            // 이동 축은 UpdateMoveAxis에서 다시 계산한다 (다른 방향키가 눌려 있으면 그 방향을 유지)
        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Backward]))
        {

            // 이동 축은 UpdateMoveAxis에서 다시 계산한다 (다른 방향키가 눌려 있으면 그 방향을 유지)
        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Left]))
        {
            // 이동 축은 UpdateMoveAxis에서 다시 계산한다 (다른 방향키가 눌려 있으면 그 방향을 유지)
        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Right]))
        {
            // 이동 축은 UpdateMoveAxis에서 다시 계산한다 (다른 방향키가 눌려 있으면 그 방향을 유지)
        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Jump]))
        {

        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Attack]))
        {

        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Selectskill]))
        {

        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Usingskill]))
        {

        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Grab]))
        {
            //Gamemanager.Inst.currentPlayer.isGrab = false;
            Gamemanager.Inst.currentPlayer.DeGrab();

        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Menu]))
        {

        }
        if (Input.GetKeyUp(KeySetting.keys[KeyAction.Run]))
        {
            Gamemanager.Inst.currentPlayer.SetRunning(false);

        }

    }

    public void InputMouseDrag()
    {

    }

    public void SetisSessionStart(bool IsSessionStart)
    {
        isSessionStart = IsSessionStart;
        Logger.Log($"test3: isSession: {IsSessionStart}");
    }

    public void SetGameOver(bool IsGameOver)
    {
        isGameOver = IsGameOver;
        Logger.Log($"test3: isGameOver: {isGameOver}");
    }
}
