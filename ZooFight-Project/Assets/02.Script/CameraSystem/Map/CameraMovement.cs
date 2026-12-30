using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class CameraMovement : MonoBehaviour
{
    public float moveSpeed = 10f;
    private float boundary = 20f;

    // 정사각형의 테두리 정보 (직교 카메라가 아니면 이 값으로 카메라 위치를 제한한다)
    public float boundaryXMin = 13.7f;
    public float boundaryXMax = 46.3f;
    public float boundaryZMin = 6.0f;
    public float boundaryZMax = 33.2f;

    Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void Update()
    {
        if (MenuUI.IsOpen) return;
        // 결과 화면에서는 움직이지 않는다
        Gamemanager.GameState state = Gamemanager.Inst.GetGameState();
        if (state == Gamemanager.GameState.Over || state == Gamemanager.GameState.Result) return;

        CameraHandler();
        HandleKeyboardInput();
    }

    public void CameraHandler()
    {
        // 마우스 위치 감지
        Vector2 mousePos = Input.mousePosition;

        // 이동 조건 검사 및 이동
        if (mousePos.x < boundary)
            transform.Translate(Vector3.left * moveSpeed * Time.deltaTime);
        else if (mousePos.x > Screen.width - boundary)
            transform.Translate(Vector3.right * moveSpeed * Time.deltaTime);

        if (mousePos.y < boundary)
            transform.Translate(Vector3.down * moveSpeed * 0.8f * Time.deltaTime);
        else if (mousePos.y > Screen.height - boundary)
            transform.Translate(Vector3.up * moveSpeed * 0.8f * Time.deltaTime);

        // 경계값을 넘어가지 않도록 제한
        ClampPosition();
    }

    private void HandleKeyboardInput()
    {
        // 키보드 입력 감지
        float horizontal = 0;
        float vertical = 0;

        // 방향키 또는 W/A/S/D 입력
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A))
            horizontal -= 1;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D))
            horizontal += 1;
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W))
            vertical += 1;
        if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S))
            vertical -= 1;

        Vector3 moveDirection = new Vector3(horizontal, vertical, 0).normalized;
        transform.Translate(moveDirection * moveSpeed * Time.deltaTime);

        // 경계값을 넘어가지 않도록 제한
        ClampPosition();
    }

    // 직교 카메라는 화면 가장자리가 MapArea(테두리 바깥 끝)에 닿는 곳까지만 움직인다 (화면 비율이 바뀌어도 같다)
    void ClampPosition()
    {
        Vector3 pos = transform.position;
        if (cam != null && cam.orthographic)
        {
            float halfZ = cam.orthographicSize;
            float halfX = halfZ * cam.aspect;
            pos.x = ClampCenter(pos.x, MapArea.Min.x + halfX, MapArea.Max.x - halfX);
            pos.z = ClampCenter(pos.z, MapArea.Min.y + halfZ, MapArea.Max.y - halfZ);
        }
        else
        {
            pos.x = Mathf.Clamp(pos.x, boundaryXMin, boundaryXMax);
            pos.z = Mathf.Clamp(pos.z, boundaryZMin, boundaryZMax);
        }
        transform.position = pos;
    }

    // 화면이 영역보다 크면 영역 가운데에 둔다
    static float ClampCenter(float value, float min, float max)
    {
        if (min > max) return (min + max) * 0.5f;
        return Mathf.Clamp(value, min, max);
    }
}
