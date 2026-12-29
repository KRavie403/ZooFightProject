using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Cysharp.Threading.Tasks;

public class KeyController : Singleton<KeyController>
{
    public Button[] keyButtons;
    public GameObject[] keyBindingPopup; // 0: 기본 팝업, 1: 키 변경 완료 팝업, 2: 중복 경고 팝업

    private KeyAction currentKeyAction;
    private bool isListeningForKey = false; // 키 입력 대기 중인지 여부

    // 중복 처리용 임시 저장
    private KeyAction duplicatedAction;
    private KeyCode pendingKeyCode;

    private int escUsedFrame = -1;

    private bool IsConfirmingDuplicate => keyBindingPopup != null && keyBindingPopup.Length > 2 && keyBindingPopup[2].activeSelf;

    /// <summary>
    /// 이번 프레임의 ESC나 메뉴 키를 키 설정이 쓰는지(입력 대기, 중복 확인 취소, 키 지정). 이때 설정 창은 닫지 않는다
    /// </summary>
    public bool IsUsingEsc => isListeningForKey || IsConfirmingDuplicate || escUsedFrame == Time.frameCount;

    private void Start()
    {
#if DEBUG || UNITY_EDITOR
        // KeySetting.keys 초기화가 완료되었는지 확인
        if (KeySetting.keys == null || KeySetting.keys.Count == 0)
        {
            Debug.LogError("KeySetting.keys가 초기화되지 않았습니다.");
            return;
        }
#endif

        for (int i = 0; i < keyButtons.Length; i++)
        {
            KeyAction action = (KeyAction)i;

            keyButtons[i].GetComponentInChildren<TMP_Text>().text = KeySetting.keys[action].ToString();
            keyButtons[i].onClick.AddListener(() => OnKeyButtonClick(action));
        }

        // 저장된 키 설정을 불러오기 (PlayerPrefs 기반)
        LoadAllKeyBindings();
    }

    private void Update()
    {
        if (IsConfirmingDuplicate && Input.GetKeyDown(KeyCode.Escape))
        {
            escUsedFrame = Time.frameCount;
            CancelBinding();
            return;
        }

        if (isListeningForKey)
        {
            // ESC 키 처리: 팝업창 닫기 및 대기 해제
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                escUsedFrame = Time.frameCount;
                CancelBinding();
                return;
            }

            // 모든 키코드를 검사하여 어떤 키가 눌렸는지 확인
            foreach (KeyCode keyCode in System.Enum.GetValues(typeof(KeyCode)))
            {
                if (Input.GetKeyDown(keyCode))
                {
                    AssignKey(keyCode);
                    break;
                }
            }
        }
    }



    // 입력 대기 중에 누른 키를 지금 고른 동작에 지정한다
    private void AssignKey(KeyCode keyCode)
    {
        // 메뉴 키로 지정하려고 누른 키가 같은 프레임에 설정 창을 닫지 않게 한다
        escUsedFrame = Time.frameCount;

        // 이미 이 동작에 지정된 키면 바꿀 것이 없다
        if (KeySetting.keys[currentKeyAction] == keyCode)
        {
            CancelBinding();
            return;
        }

        isListeningForKey = false;

        // 중복 → 변경/취소를 고를 때까지 확인 팝업을 띄워 둔다
        if (IsKeyCodeAlreadyAssigned(keyCode))
        {
            keyBindingPopup[0].SetActive(false);
            keyBindingPopup[2].SetActive(true);
            return;
        }

        KeySetting.keys[currentKeyAction] = keyCode;
        UpdateKeyText(currentKeyAction);
        SaveAllKeyBindings();
        ShowKeyChangePopupAsync().Forget();
    }

    // 버튼이 없는 동작(ItemCreate)도 있다
    private void UpdateKeyText(KeyAction action)
    {
        if ((int)action >= keyButtons.Length) return;
        keyButtons[(int)action].GetComponentInChildren<TMP_Text>().text = KeySetting.keys[action].ToString();
    }

    /// <summary>
    /// 키 입력 대기와 중복 확인을 취소하고 팝업을 닫는다
    /// </summary>
    public void CancelBinding()
    {
        isListeningForKey = false;
        if (keyBindingPopup == null || keyBindingPopup.Length < 3) return;
        keyBindingPopup[0].SetActive(false);
        keyBindingPopup[2].SetActive(false);
    }

    // PlayerPrefs 기반으로 모든 키 바인딩 저장
    private void SaveAllKeyBindings()
    {
        foreach (var entry in KeySetting.keys)
        {
            PlayerPrefs.SetInt($"KeyBinding_{entry.Key}", (int)entry.Value);
        }
        PlayerPrefs.Save();
    }

    // PlayerPrefs 기반으로 모든 키 바인딩 불러오기
    private void LoadAllKeyBindings()
    {
        foreach (KeyAction action in System.Enum.GetValues(typeof(KeyAction)))
        {
            if (action == KeyAction.KeyCount)
                continue;

            string key = $"KeyBinding_{action}";

            if (PlayerPrefs.HasKey(key))
            {
                // 저장된 키가 있다면 그 값으로 설정
                KeyCode code = (KeyCode)PlayerPrefs.GetInt(key);
                KeySetting.keys[action] = code;
            }
            else
            {
                PlayerPrefs.SetInt(
                    key,
                    (int)KeySetting.keys[action]
                );
                //// 저장된 키가 없다면 기본값 설정
                //KeyCode defaultKey = GetDefaultKeyForAction(action);
                //KeySetting.keys[action] = defaultKey;
                //PlayerPrefs.SetInt(key, (int)defaultKey); // 기본값도 저장
            }
        }

        // 저장된 설정에서 한 키가 두 동작에 걸려 있으면 바로잡아 다시 저장한다
        if (KeySetting.ResolveDuplicateKeys()) SaveAllKeyBindings();

        for (int i = 0; i < keyButtons.Length; i++)
        {
            keyButtons[i].GetComponentInChildren<TMP_Text>().text = KeySetting.keys[(KeyAction)i].ToString();
        }

        PlayerPrefs.Save();
    }

    // 중복된 키 확인
    private bool IsKeyCodeAlreadyAssigned(KeyCode keyCode)
    {
        foreach (var entry in KeySetting.keys)
        {
            if (entry.Value == keyCode)
            {
                duplicatedAction = entry.Key;
                pendingKeyCode = keyCode;

                return true;
            }
        }

        return false;
    }

    public void ConfirmDuplicateKey()
    {
        // 기존 키 제거
        KeySetting.keys[duplicatedAction] = KeyCode.None;

        // 새 키 적용
        KeySetting.keys[currentKeyAction] = pendingKeyCode;

        // UI 갱신
        UpdateKeyText(duplicatedAction);
        UpdateKeyText(currentKeyAction);

        SaveAllKeyBindings();
        ShowKeyChangePopupAsync().Forget();
    }

    public void CancelDuplicateKey()
    {
        CancelBinding();
    }



    #region 팝업 처리

    // 비동기 팝업 처리 함수 (1: 키 변경 완료)
    private async UniTaskVoid ShowKeyChangePopupAsync()
    {
        // 기존 팝업 모두 비활성화
        keyBindingPopup[0].SetActive(false);
        keyBindingPopup[2].SetActive(false);

        // 단축키 변경 완료 팝업 활성화
        keyBindingPopup[1].SetActive(true);

        await UniTask.Delay(2000); // 2초 대기

        keyBindingPopup[1].SetActive(false); // 팝업 비활성화
    }

    private void OnKeyButtonClick(KeyAction action)
    {
        currentKeyAction = action;
        isListeningForKey = true;
        keyBindingPopup[0].SetActive(true); // 키 변경 대기 팝업 활성화

        Logger.Log($"{action}을 설정하기 위해 아무 키나 눌러주세요.");
    }

    #endregion
}
