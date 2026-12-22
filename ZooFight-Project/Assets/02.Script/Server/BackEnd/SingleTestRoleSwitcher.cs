using UnityEngine;

/*
 * 개발용 싱글 테스트 역할 전환 (SingleTestLauncher가 붙인다)
 * F1: 지시자 시점 - 내 캐릭터 카메라와 입력을 끄고, 씬의 Main Camera(위에서 내려다보는 시점, CameraMovement: 방향키, W/A/S/D, 화면 끝 마우스)를 쓴다
 *     미니맵은 그대로 두고, 시야 표시를 Main Camera가 보는 영역으로 바꾼다
 *     지시자 시점에서는 블록을 누르고 끌어 블록 지시(BlockOrderMessage)를 보낼 수 있다 (Commander)
 * F2: 수행자 시점 - 원래대로 내 캐릭터 카메라와 입력을 켠다
 * 시점과 조작만 바꾼다. 캐릭터는 맵에 그대로 두고, 역할 정보는 바꾸지 않는다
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
            Camera screenCamera = Commander.FindCommanderCamera();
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
        // 시점, 카메라 이동, 미니맵 시야, 캐릭터 입력 전환과 블록 지시 입력은 정식 지시자와 같은 Commander가 처리한다
        Commander.GetOrCreate().SetCommanderView(role == Role.Commander);
        Debug.Log($"싱글 테스트 역할 전환: {(role == Role.Performer ? "수행자" : "지시자")}");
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
