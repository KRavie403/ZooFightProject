using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cinemachine;

public class CameraSwitch : MonoBehaviour
{
    [Header("UI Buttons")]
    public GameObject switchButton;
    public GameObject selectButton;

    [Header("Cameras")]
    public CinemachineVirtualCamera camA;    // 원래 있던 카메라
    public CinemachineVirtualCamera camB;    // 이동할 카메라
    public float transitionSpeed = 2f;                // 카메라 전환 속도
    [SerializeField] private CinemachineVirtualCamera _activeCam; // 현재 활성화된 카메라

    // UI(CanvasScaler)의 기준 해상도 비율. 씬의 FOV는 이 비율에 맞춰져 있다
    private const float REFERENCE_ASPECT = 1920f / 1080f;
    private float _baseFovA;
    private float _baseFovB;
    private float _lastAspect;

    private void Awake()
    {
        _baseFovA = camA.m_Lens.FieldOfView;
        _baseFovB = camB.m_Lens.FieldOfView;
        FitToAspect();
    }

    private void Update()
    {
        FitToAspect();
    }

    /// <summary>
    /// 기준보다 좁은 화면(16:10, 4:3)에서 가로 시야를 유지하는 함수.
    /// FOV는 세로 기준이라 그대로 두면 캐릭터가 화면 옆에서 잘리고, 폭에 맞춰 줄어드는 UI(화살표)와 어긋난다
    /// </summary>
    private void FitToAspect()
    {
        float aspect = (float)Screen.width / Screen.height;
        if (Mathf.Approximately(aspect, _lastAspect)) return;
        _lastAspect = aspect;

        camA.m_Lens.FieldOfView = GetFittedFov(_baseFovA, aspect);
        camB.m_Lens.FieldOfView = GetFittedFov(_baseFovB, aspect);
    }

    private static float GetFittedFov(float baseFov, float aspect)
    {
        if (aspect >= REFERENCE_ASPECT) return baseFov;
        float halfTan = Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) * REFERENCE_ASPECT / aspect;
        return Mathf.Atan(halfTan) * 2.0f * Mathf.Rad2Deg;
    }

    private void Start()
    {
        _activeCam = camA;    // 시작할 때 camA를 기본 카메라로 설정
        camA.Priority = 10;      // 우선 순위를 높게 설정
        camB.Priority = 0;       // 두 번째 카메라는 우선 순위를 낮게 설정
    }

    public void SwitchOn() => SetActiveCamera(camB);
    public void SwitchOff() => SetActiveCamera(camA);

    /// <summary>
    /// 지정한 카메라를 활성 카메라로 설정
    /// </summary>
    void SetActiveCamera(CinemachineVirtualCamera activeCamera)
    {
        camA.Priority = activeCamera == camA ? 10 : 0;
        camB.Priority = activeCamera == camB ? 10 : 0;
    }
}
