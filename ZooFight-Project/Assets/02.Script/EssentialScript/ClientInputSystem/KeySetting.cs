using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.IO;


public enum KeyAction
{
    Forward = 0, Backward, Left, Right,
    Jump, Run, Attack, Selectskill, Usingskill, Grab,
    Discard,
    Map,
    Menu,
    ItemCreate,     // ItemCreate(테스트용)
    KeyCount
}

#region 기존 (확인 후 제거)
//public enum KeyAction
//{
//    Forward = 0, Backward, Left, Right,
//    Jump, Attack, Selectskill, Usingskill, Grab,
//    Menu, Run,
//    ItemCreate, PickupOrHold, Equip, Drop,
//    // 맵열기 = M
//    KeyCount
//}

//public static class KeySetting
//{
//    public static Dictionary<KeyAction, KeyCode> keys = new Dictionary<KeyAction, KeyCode>();
//}
#endregion

public static class KeySetting
{
    public static readonly Dictionary<KeyAction, KeyCode> keys;

    static readonly KeyCode[] defaultKeys =
    {
            KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D,
            KeyCode.Space, KeyCode.LeftShift, KeyCode.Mouse0, KeyCode.E, KeyCode.F, KeyCode.Mouse1,
            KeyCode.R,
            KeyCode.M,
            KeyCode.Escape,
            KeyCode.Q,
            KeyCode.None
    };

    static KeySetting()
    {
        keys = new Dictionary<KeyAction, KeyCode>();

        for (int i = 0; i < (int)KeyAction.KeyCount; i++)
        {
            keys[(KeyAction)i] = defaultKeys[i];
            Logger.Log($"key check: {keys[(KeyAction)i]} : {defaultKeys[i]}");
        }

        Logger.Log("KeySetting initialized");
    }

    /// <summary>
    /// 한 키가 두 동작에 걸려 있으면, 그 키가 기본 키가 아닌 동작을 기본 키로 되돌린다. 바꾼 것이 있으면 true.
    /// 예전 버전에서 저장한 설정에는 달리기와 잡기가 모두 Mouse1인 경우가 있어 Shift로 달릴 수 없었다
    /// </summary>
    public static bool ResolveDuplicateKeys()
    {
        bool isChanged = false;
        for (int i = 0; i < (int)KeyAction.KeyCount; i++)
        {
            KeyAction action = (KeyAction)i;
            KeyCode key = keys[action];
            if (key == KeyCode.None || key == defaultKeys[i] || !IsUsedByOther(action, key)) continue;

            // 기본 키도 다른 동작이 쓰고 있으면 비워 둔다
            keys[action] = IsUsedByOther(action, defaultKeys[i]) ? KeyCode.None : defaultKeys[i];
            isChanged = true;
        }
        return isChanged;
    }

    static bool IsUsedByOther(KeyAction action, KeyCode key)
    {
        foreach (KeyValuePair<KeyAction, KeyCode> pair in keys)
        {
            if (pair.Key != action && pair.Value == key) return true;
        }
        return false;
    }


    #region 기존 (확인 후 제거)
    //public class KeyInputMapper : MonoBehaviour
    //{
    //    KeyCode[] defaultKeys = new KeyCode[]
    //    {
    //        KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D,
    //        KeyCode.Space, KeyCode.LeftShift, KeyCode.Mouse0, KeyCode.E, KeyCode.F, KeyCode.Mouse1, 
    //        KeyCode.R,
    //        KeyCode.M,
    //        KeyCode.Escape,
    //        KeyCode.Q,
    //        KeyCode.None
    //    };

    //    private void Awake()
    //    {
    //        for (int i = 0; i < (int)KeyAction.KeyCount; i++)
    //        {
    //            KeySetting.keys.Add((KeyAction)i, defaultKeys[i]);
    //            Debug.Log("keys" + KeySetting.keys);
    //        }

    //    }


    //    public void KeycodeToInt(string keycode)
    //    {

    //    }
    //    public void TargetKeySetting(KeyAction KeyType,KeyCode keyCode) 
    //    {
    //        KeySetting.keys[KeyType] = keyCode;
    //    }

    #endregion(수정함)
}
