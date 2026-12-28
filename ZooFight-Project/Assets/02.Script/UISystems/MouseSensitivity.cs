using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 환경설정의 마우스 감도. 슬라이더 가운데(0.5)가 원래 감도(1배)이고, 양 끝이 1/4배와 4배다
/// </summary>
public class MouseSensitivity : MonoBehaviour
{
    [SerializeField] private Slider slider;

    private const string saveKey = "MouseSensitivity";
    private const float defaultValue = 0.5f;
    private const float maxRate = 4.0f;

    private static float rate = 0.0f;   // 0이면 아직 저장된 값을 읽지 않았다

    /// <summary>마우스 이동량에 곱하는 배율</summary>
    public static float Rate
    {
        get
        {
            if (rate <= 0.0f) rate = ToRate(PlayerPrefs.GetFloat(saveKey, defaultValue));
            return rate;
        }
    }

    private void Start()
    {
        slider.SetValueWithoutNotify(PlayerPrefs.GetFloat(saveKey, defaultValue));
        slider.onValueChanged.AddListener(OnValueChanged);
    }

    private void OnValueChanged(float value)
    {
        rate = ToRate(value);
        PlayerPrefs.SetFloat(saveKey, value);
    }

    private static float ToRate(float value)
    {
        return Mathf.Pow(maxRate, (Mathf.Clamp01(value) - defaultValue) / (1.0f - defaultValue));
    }
}
