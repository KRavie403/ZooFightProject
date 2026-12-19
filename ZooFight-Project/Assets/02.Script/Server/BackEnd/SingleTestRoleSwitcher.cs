using UnityEngine;

/*
 * 개발용 싱글 테스트 역할 전환 (SingleTestLauncher가 붙인다)
 * F1: 지시자 시점 - 내 캐릭터 카메라와 입력을 끄고, 씬의 Main Camera(위에서 내려다보는 시점, CameraMovement: 방향키, W/A/S/D, 화면 끝 마우스)를 쓴다
 *     미니맵은 그대로 두고, 시야 표시를 Main Camera가 보는 영역으로 바꾼다
 * F2: 수행자 시점 - 원래대로 내 캐릭터 카메라와 입력을 켠다
 * 시점과 조작만 바꾼다. 캐릭터는 맵에 그대로 두고, 네트워크 메시지나 역할 정보는 바꾸지 않는다
 * 에디터와 Development Build의 싱글 테스트 모드에서만 동작한다
 */
public class SingleTestRoleSwitcher : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private enum Role
    {
        Performer,  // 수행자
        Commander,  // 지시자
    }

    private Role role = Role.Performer;
    private bool isCameraMovementReady = false;   // GameScene이 열린 뒤 수행자 상태로 지시자 카메라 이동을 한 번 꺼 두었는지

    private void Update()
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        if (match == null || match.IsOfflineMode == false)
        {
            return;
        }

        // 시작은 수행자이므로, GameScene의 Main Camera를 찾으면 그 카메라 이동부터 꺼 둔다
        if (isCameraMovementReady == false)
        {
            Camera screenCamera = FindCommanderCamera();
            if (screenCamera != null)
            {
                CameraMovement movement = screenCamera.GetComponent<CameraMovement>();
                if (movement != null) movement.enabled = false;
                isCameraMovementReady = true;
            }
        }

        if (Input.GetKeyDown(KeyCode.F1))
        {
            SetRole(Role.Commander);
        }
        else if (Input.GetKeyDown(KeyCode.F2))
        {
            SetRole(Role.Performer);
        }
    }

    private void SetRole(Role next)
    {
        role = next;
        bool isPerformer = role == Role.Performer;

        // 내 캐릭터 카메라 (depth 0). 끄면 depth -1인 씬의 Main Camera가 보인다
        PlayerController player = Gamemanager.Inst != null ? Gamemanager.Inst.currentPlayer : null;
        Camera playerCamera = player != null ? player.GetComponentInChildren<Camera>(true) : null;
        if (playerCamera != null)
        {
            playerCamera.enabled = isPerformer;
        }
        else
        {
            Debug.LogWarning("싱글 테스트: 내 캐릭터 카메라를 찾지 못했습니다. (캐릭터 생성 전)");
        }

        Camera commanderCamera = isPerformer ? null : FindCommanderCamera();
        if (isPerformer == false && commanderCamera == null)
        {
            Debug.LogWarning("싱글 테스트: 지시자 시점 카메라(CameraMovement가 있는 화면 카메라)를 찾지 못했습니다.");
        }

        // 지시자 카메라 이동(CameraMovement: 방향키, W/A/S/D, 화면 끝 마우스)은 지시자일 때만 켠다
        // 수행자일 때 켜 두면 캐릭터를 W/A/S/D로 움직이는 동안 보이지 않는 Main Camera도 같이 움직인다
        Camera screenCamera = FindCommanderCamera();
        if (screenCamera != null)
        {
            CameraMovement movement = screenCamera.GetComponent<CameraMovement>();
            if (movement != null) movement.enabled = !isPerformer;
        }

        // 미니맵 시야 표시: 지시자는 Main Camera가 보는 영역, 수행자는 내 캐릭터 카메라 영역
        MinimapViewport minimap = FindObjectOfType<MinimapViewport>(true);
        if (minimap != null)
        {
            minimap.SetViewCamera(commanderCamera);
        }

        // 캐릭터 입력: 클라이언트 입력(ClientInputManager)과 이동 키 메시지(InputManager)
        ClientInputManager clientInput = FindObjectOfType<ClientInputManager>();
        if (clientInput != null)
        {
            clientInput.enabled = isPerformer;
        }
        InputManager keyInput = FindObjectOfType<InputManager>();
        if (keyInput != null)
        {
            keyInput.enabled = isPerformer;
        }

        Debug.Log($"싱글 테스트 역할 전환: {(isPerformer ? "수행자" : "지시자")}");
    }

    // 화면에 그리는(렌더 텍스처가 없는) CameraMovement 카메라. 미니맵용 Minimap Main Camera는 제외한다
    private Camera FindCommanderCamera()
    {
        foreach (CameraMovement movement in FindObjectsOfType<CameraMovement>())
        {
            Camera cam = movement.GetComponent<Camera>();
            if (cam != null && cam.enabled && cam.targetTexture == null)
            {
                return cam;
            }
        }
        return null;
    }

    private void OnGUI()
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        if (match == null || match.IsOfflineMode == false)
        {
            return;
        }

        string roleName = role == Role.Performer ? "수행자" : "지시자";
        GUI.Label(new Rect(10, Screen.height - 30, 400, 24), $"싱글 테스트 · {roleName}  (F1 지시자 / F2 수행자)");
    }
#endif
}
