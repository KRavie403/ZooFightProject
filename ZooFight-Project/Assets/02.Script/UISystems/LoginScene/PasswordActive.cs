using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PasswordActive : MonoBehaviour
{
    public TMP_InputField password;
    public GameObject pwIcon;

    [SerializeField] private Image pwImage;
    [SerializeField] private Sprite _defaultSprite;
    [SerializeField] private Sprite _selectedSprite;
    private bool _isShown;

    // 이 폰트의 *는 글자 위쪽에 붙어 있어 입력 칸 가운데에 오지 않으므로 동그라미로 가린다.
    // 동그라미는 글자 크기 그대로면 너무 커서 가린 동안에만 줄인다
    private const char MaskChar = '\u25CF';
    private const float MaskSizeRate = 0.62f;
    private float _textSize;

    private void Start()
    {
        _textSize = password.textComponent.fontSize;
        password.asteriskChar = MaskChar;
        ApplyTextSize();
    }

    private void ApplyTextSize()
    {
        bool isMasked = password.contentType == TMP_InputField.ContentType.Password;
        password.textComponent.fontSize = isMasked ? _textSize * MaskSizeRate : _textSize;
        password.ForceLabelUpdate();
    }


    public void ClickPWIcon()
    {
        if (!_isShown && password.contentType == TMP_InputField.ContentType.Password)
        {
            password.contentType = TMP_InputField.ContentType.Standard;
            pwImage.sprite = _selectedSprite;
            _isShown = !_isShown;
        }
        else
        {
            password.contentType = TMP_InputField.ContentType.Password;
            pwImage.sprite = _defaultSprite;
            _isShown = !_isShown;
        }
        ApplyTextSize();
    }
}
