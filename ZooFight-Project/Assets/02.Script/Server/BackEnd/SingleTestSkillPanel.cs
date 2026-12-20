using System;
using System.Collections;
using System.Collections.Generic;
using Protocol;
using UnityEngine;

/*
 * 개발용 싱글 테스트 스킬(아이템) 테스트 창 (SingleTestLauncher가 붙인다)
 * T: 창 열기/닫기. 열린 동안에는 마우스 입력(카메라 회전·줌, 공격·잡기)만 멈추고 마우스로 창을 조작한다
 *    키보드(이동, Q/E/F 등)는 창을 연 채로 그대로 쓸 수 있다
 * 목록: 아이콘 에셋(ItemInfo) 이름과 ItemCode로 만든다
 *   - 사용 가능: GameScene의 ItemSystem.ItemBase에 등록된 아이템
 *   - 미등록: ItemCode는 있지만 ItemBase에 없음 (GetItemByCode가 null)
 *   - 미구현: ItemCode 값이 없음
 * 사용: 목록에서 아이템을 고르고 Q(지급) → E(준비) → F(사용)
 *   아이템을 골라 둔 동안 Q는 무작위 대신 고른 아이템을 지급한다 (창을 닫아도 유지, 고른 항목을 다시 누르면 선택 해제)
 *   지급은 PlayerController.GetItem(code) + GetItem 메시지, 준비·사용은 게임의 E/F 입력 그대로다
 *   준비·사용 조건(기절, 상태, 사용 중인 아이템)은 기존 판정을 따른다
 *   테스트용 우회는 "무작위 지급 대신 고른 아이템 지급"과 "쓰지 않은 보유 아이템 교체" 두 가지뿐이다
 *   ClientInputManager의 Q(무작위 지급)보다 먼저 실행되어, 지급된 뒤에는 그쪽 지급이 무시된다 (ItemSystem.GiveItem은 보유 중이면 지급하지 않음)
 * 에디터와 Development Build의 싱글 테스트 모드에서만 동작한다
 */
[DefaultExecutionOrder(-100)]
public class SingleTestSkillPanel : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private enum EntryState
    {
        Available,      // 사용 가능
        NotRegistered,  // 미등록
        NotImplemented, // 미구현
    }

    private class Entry
    {
        public string name;
        public ItemCode code;
        public Sprite icon;
        public EntryState state;
    }

    private const KeyCode toggleKey = KeyCode.T;

    private ItemInfo[] icons = new ItemInfo[0];
    private readonly List<Entry> entries = new List<Entry>();
    private bool isOpen = false;
    private int selected = -1;
    private Vector2 scroll = Vector2.zero;
    private Rect windowRect = new Rect(20, 20, 380, 520);
    private string status = "";
    private bool isFiring = false;

    // 창을 연 동안 끈 마우스 입력과, 열기 전 상태 (닫을 때 그대로 되돌린다)
    private CharacterCamera playerCamera;
    private bool playerCameraWasEnabled;
    private KeyCode attackKey;
    private KeyCode grabKey;

    public void SetIcons(ItemInfo[] itemIcons)
    {
        icons = itemIcons ?? new ItemInfo[0];
    }

    // 고른 사용 가능 아이템 (SingleTestDummy가 F4로 쓸 아이템)
    public bool TryGetSelectedCode(out ItemCode code)
    {
        code = default;
        if (selected < 0 || selected >= entries.Count || entries[selected].state != EntryState.Available)
        {
            return false;
        }
        code = entries[selected].code;
        return true;
    }

    private static bool IsSingleTest()
    {
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        return match != null && match.IsOfflineMode;
    }

    private static PlayerController GetPlayer()
    {
        return Gamemanager.Inst != null ? Gamemanager.Inst.currentPlayer : null;
    }

    private void Update()
    {
        if (IsSingleTest() == false)
        {
            return;
        }

        if (Input.GetKeyDown(toggleKey))
        {
            if (isOpen) Close();
            else Open();
        }

        // 고른 아이템이 있으면 Q로 그 아이템을 지급한다 (캐릭터 입력이 켜져 있을 때만, F1 지시자 시점에서는 무시)
        if (Input.GetKeyDown(KeySetting.keys[KeyAction.ItemCreate])
            && selected >= 0 && entries[selected].state == EntryState.Available && isFiring == false)
        {
            ClientInputManager clientInput = FindObjectOfType<ClientInputManager>();
            if (clientInput != null && clientInput.enabled && GetPlayer() != null)
            {
                StartCoroutine(GiveSelected(entries[selected].code));
            }
        }
    }

    private void Open()
    {
        PlayerController player = GetPlayer();
        if (player == null)
        {
            Debug.LogWarning("스킬 테스트: 내 캐릭터가 아직 없습니다. GameScene이 열린 뒤 T를 누르세요.");
            return;
        }

        BuildEntries();

        playerCamera = player.TargetCamera;
        playerCameraWasEnabled = playerCamera != null && playerCamera.enabled;

        // 창을 누르는 마우스 클릭이 공격·잡기로 들어가지 않게 두 키를 잠시 비운다
        attackKey = KeySetting.keys[KeyAction.Attack];
        grabKey = KeySetting.keys[KeyAction.Grab];
        KeySetting.keys[KeyAction.Attack] = KeyCode.None;
        KeySetting.keys[KeyAction.Grab] = KeyCode.None;

        // 마우스 이동·휠로 카메라가 돌거나 줌되지 않게 캐릭터 카메라 갱신을 멈춘다 (카메라는 캐릭터 자식이라 따라가기는 유지된다)
        if (playerCamera != null)
        {
            playerCamera.AxisX = 0;
            playerCamera.AxisY = 0;
            playerCamera.enabled = false;
        }

        isOpen = true;
        status = "";
        Debug.Log("스킬 테스트 창 열림");
    }

    private void Close()
    {
        KeySetting.keys[KeyAction.Attack] = attackKey;
        KeySetting.keys[KeyAction.Grab] = grabKey;
        if (playerCamera != null) playerCamera.enabled = playerCameraWasEnabled;

        isOpen = false;
        Debug.Log("스킬 테스트 창 닫힘");
    }

    private void OnDisable()
    {
        if (isOpen) Close();
    }

    private void BuildEntries()
    {
        entries.Clear();
        ItemSystem itemSystem = FindObjectOfType<ItemSystem>();
        HashSet<string> added = new HashSet<string>();

        // ItemCode에 있는 아이템 (enum 순서)
        foreach (ItemCode code in Enum.GetValues(typeof(ItemCode)))
        {
            string name = code.ToString();
            Entry entry = new Entry
            {
                name = name,
                code = code,
                icon = FindIcon(name),
                state = itemSystem != null && itemSystem.GetItemByCode(code) != null
                    ? EntryState.Available
                    : EntryState.NotRegistered,
            };
            entries.Add(entry);
            added.Add(name);
        }

        // 아이콘 에셋만 있고 ItemCode가 없는 아이템
        foreach (ItemInfo info in icons)
        {
            if (info == null || added.Contains(info.name)) continue;
            entries.Add(new Entry { name = info.name, icon = info.icon, state = EntryState.NotImplemented });
            added.Add(info.name);
        }

        if (selected >= entries.Count) selected = -1;
    }

    private Sprite FindIcon(string name)
    {
        foreach (ItemInfo info in icons)
        {
            if (info != null && info.name == name) return info.icon;
        }
        return null;
    }

    private void OnGUI()
    {
        if (IsSingleTest() == false)
        {
            return;
        }

        if (isOpen == false)
        {
            // 창을 닫아도 고른 아이템은 Q로 지급되므로 화면 아래에 표시한다
            if (selected >= 0 && selected < entries.Count)
            {
                GUI.Label(new Rect(10, Screen.height - 54, 600, 24), $"스킬 테스트 선택: {entries[selected].name}  (Q 지급 · E 준비 · F 사용 · T 창)");
            }
            return;
        }

        float scale = Mathf.Max(1.0f, Screen.height / 720.0f);
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1.0f));
        windowRect = GUI.Window(GetInstanceID(), windowRect, DrawWindow, "스킬 테스트 (싱글 테스트 전용)  T: 닫기");
        GUI.matrix = oldMatrix;
    }

    private void DrawWindow(int id)
    {
        PlayerController player = GetPlayer();

        GUILayout.Label(player != null && player.curItems != null
            ? $"보유: {player.curItems.myCode}{(player.curItems.IsItemUsed ? " (사용 중)" : "")}   상태: {player.GetState()}"
            : $"보유: 없음   상태: {(player != null ? player.GetState().ToString() : "-")}");

        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(330));
        for (int i = 0; i < entries.Count; i++)
        {
            DrawEntry(i);
        }
        GUILayout.EndScrollView();

        GUILayout.Label(selected >= 0
            ? $"선택: {entries[selected].name}   Q 지급 · E 준비 · F 사용"
            : "아이템을 고른 뒤 Q 지급 · E 준비 · F 사용");
        GUILayout.Label("테스트 우회: Q가 고른 아이템을 지급, 쓰지 않은 보유 아이템은 교체\n창을 연 채로 이동·Q·E·F 사용 가능 (마우스만 창 조작)");
        SingleTestDummy dummy = GetComponent<SingleTestDummy>();
        if (dummy != null)
        {
            GUILayout.Label($"상대 팀 더미: F3 {(dummy.HasDummy ? "제거" : "생성")} · F4 고른 아이템을 나에게 사용");
            if (string.IsNullOrEmpty(dummy.Status) == false)
            {
                GUILayout.Label(dummy.Status);
            }
        }
        if (string.IsNullOrEmpty(status) == false)
        {
            GUILayout.Label(status);
        }

        GUI.DragWindow(new Rect(0, 0, 10000, 20));
    }

    private void DrawEntry(int index)
    {
        Entry entry = entries[index];
        bool isSelected = index == selected;
        bool isAvailable = entry.state == EntryState.Available;

        Color oldColor = GUI.color;
        Color oldBackground = GUI.backgroundColor;
        if (isAvailable == false) GUI.color = new Color(1f, 1f, 1f, 0.45f);
        if (isSelected) GUI.backgroundColor = new Color(0.35f, 0.8f, 1.0f);

        GUILayout.BeginHorizontal(GUI.skin.box);
        Rect iconRect = GUILayoutUtility.GetRect(36, 36, GUILayout.Width(36), GUILayout.Height(36));
        if (entry.icon != null)
        {
            Texture2D tex = entry.icon.texture;
            Rect r = entry.icon.textureRect;
            GUI.DrawTextureWithTexCoords(iconRect,
                tex, new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height));
        }

        string label = entry.name;
        if (entry.state == EntryState.NotRegistered) label += "  [미등록]";
        else if (entry.state == EntryState.NotImplemented) label += "  [미구현]";
        if (isSelected) label = "▶ " + label;

        if (GUILayout.Button(label, GUILayout.Height(36)) && isAvailable)
        {
            // 고른 항목을 다시 누르면 선택을 풀어 Q가 원래대로 무작위 지급을 하게 한다
            selected = isSelected ? -1 : index;
            status = "";
        }
        GUILayout.EndHorizontal();

        GUI.color = oldColor;
        GUI.backgroundColor = oldBackground;
    }

    /// <summary>
    /// 고른 아이템을 게임과 같은 경로로 지급한다 (준비·사용은 E, F로 직접 한다)
    /// </summary>
    private IEnumerator GiveSelected(ItemCode code)
    {
        isFiring = true;
        PlayerController player = GetPlayer();
        if (player == null)
        {
            status = "내 캐릭터가 없습니다";
            isFiring = false;
            yield break;
        }

        // 보유 아이템 처리
        if (player.curItems != null)
        {
            if (player.curItems.IsItemUsed)
            {
                status = $"{player.curItems.myCode} 사용 중 (효과가 끝난 뒤 다시 시도)";
                isFiring = false;
                yield break;
            }

            // 같은 아이템을 이미 들고 있으면 그대로 둔다 (준비 상태도 유지)
            if (player.curItems.myCode == code)
            {
                status = $"{code} 이미 보유 (E 준비 → F 사용)";
                isFiring = false;
                yield break;
            }

            // 준비 상태면 기존 준비 해제 경로로 내려놓는다
            if (player.GetState() == PlayerController.pState.ItemReady)
            {
                player.ItemReady();
                yield return null;
            }

            // 다른 아이템을 들고 있으면 풀로 돌려보내고 고른 아이템으로 교체한다 (테스트용 우회)
            if (player.curItems != null && player.curItems.myCode != code)
            {
                Items old = player.curItems;
                old.gameObject.SetActive(false);
                player.curItems = null;
                ObjectPoolingManager.instance.ReturnObject(old.gameObject);
            }
        }

        // 지급: PlayerController.GetItem(code)는 원격 플레이어 지급 경로라 메시지를 보내지 않으므로, 게임의 GetItem()과 같은 메시지를 보낸다
        if (player.curItems == null)
        {
            player.GetItem(code);
            if (player.curItems == null)
            {
                status = $"{code} 지급 실패";
                isFiring = false;
                yield break;
            }
            BackEndMatchManager.GetInstance().SendDataToInGame(
                new GetItem(BackEndMatchManager.GetInstance().GetMySessionId(), code));
        }

        status = $"{code} 지급 (E 준비 → F 사용)";
        Debug.Log($"스킬 테스트: {status}");
        isFiring = false;
    }
#endif
}
