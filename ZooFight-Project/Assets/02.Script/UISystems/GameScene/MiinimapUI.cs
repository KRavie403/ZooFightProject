using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MiinimapUI : MonoBehaviour
{
    public GameObject background;
    public GameObject minimap;
    public GameObject minimapActivateBtn;
    public GameObject minimapOpenClose;

    public RectTransform minimapPanel; // 맵 전체
    public RectTransform minimapBar;
    [SerializeField] private TextMeshProUGUI mapBtnText;

    private bool _isOpen = true;

    private float minimapRatio = 0.2f;      // 화면 비율
    private Vector2 _openMinimapPos;
    private Vector2 _closedMinimapPos;
    private Vector2 _openBarPos;
    private Vector2 _closedBarPos;


    private void Start()
    {
        // 초기 위치 저장 (좌표는 anchoredPosition 기준)
        _openMinimapPos = minimapPanel.anchoredPosition;
        _closedMinimapPos = new Vector2(_openMinimapPos.x, _openMinimapPos.y - minimapPanel.rect.height);   // 아래로 내려감

        _openBarPos = minimapBar.anchoredPosition;
        _closedBarPos = new Vector2(_openBarPos.x, _openMinimapPos.y); // 맨 위로 옴 (맵 안 보이게)

        // 화면 픽셀 기준으로 미니맵 크기를 바꾸면 CanvasScaler 배율과 겹치고, 안쪽 맵 이미지(고정 크기)가 Mask에 잘린다.
        // 크기는 CanvasScaler가 해상도에 맞추고, 맵 비율은 MinimapViewport가 맞춘다
        //AdjustMinimapUI();
    }

    private void Update()
    {
        // 지시자는 ClientInputManager가 꺼져 있으므로 미니맵 키는 여기서 받는다
        if (!MenuUI.IsOpen && Input.GetKeyDown(KeySetting.keys[KeyAction.Map])) ToggleMinimap();
    }

    public void ToggleMinimap()
    {
        _isOpen = !_isOpen;

        if (_isOpen)
        {
            minimapPanel.anchoredPosition = _openMinimapPos;
            minimapBar.anchoredPosition = _openBarPos;
            mapBtnText.text = "-";
        }
        else
        {
            minimapPanel.anchoredPosition = _closedMinimapPos;
            minimapBar.anchoredPosition = _closedBarPos;
            mapBtnText.text = "+";
        }
    }

    void AdjustMinimapUI()
    {
        RectTransform rt = minimap.GetComponent<RectTransform>();
        float screenWidth = Screen.width;
        float screenHeight = Screen.height;

        // 화면 크기의 비율에 따라 UI 크기를 정함 (예: 화면의 20%)
        rt.sizeDelta = new Vector2(screenWidth * minimapRatio, screenHeight * minimapRatio);
    }
}
