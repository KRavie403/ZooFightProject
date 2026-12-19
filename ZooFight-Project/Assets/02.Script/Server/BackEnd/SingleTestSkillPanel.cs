using System;
using System.Collections;
using System.Collections.Generic;
using Protocol;
using UnityEngine;

/*
 * 개발용 싱글 테스트 스킬(아이템) 테스트 창 (SingleTestLauncher가 붙인다)
 * T: 창 열기/닫기. 열린 동안에는 캐릭터 입력(이동, 마우스 카메라 회전, 공격·잡기)을 멈추고 마우스로 창을 조작한다
 * 목록: 아이콘 에셋(ItemInfo) 이름과 ItemCode로 만든다
 *   - 사용 가능: GameScene의 ItemSystem.ItemBase에 등록된 아이템
 *   - 미등록: ItemCode는 있지만 ItemBase에 없음 (GetItemByCode가 null)
 *   - 미구현: ItemCode 값이 없음
 * 발동: 실제 게임 경로를 그대로 쓴다
 *   지급 PlayerController.GetItem(code) + GetItem 메시지 → 준비 PlayerController.ItemReady() → 다음 프레임 사용 PlayerController.ItemUse()
 *   준비·사용 조건(기절, 상태, 사용 중인 아이템)은 기존 판정을 따른다
 *   테스트용 우회는 "무작위 지급 대신 고른 아이템 지급"과 "쓰지 않은 보유 아이템 교체" 두 가지뿐이다
 * 에디터와 Development Build의 싱글 테스트 모드에서만 동작한다
 */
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

    // 창을 연 동안 끈 입력과, 열기 전 켜져 있던 상태 (닫을 때 그대로 되돌린다)
    private ClientInputManager clientInput;
    private InputManager keyInput;
    private CharacterCamera playerCamera;
    private bool clientInputWasEnabled;
    private bool keyInputWasEnabled;
    private bool playerCameraWasEnabled;

    public void SetIcons(ItemInfo[] itemIcons)
    {
        icons = itemIcons ?? new ItemInfo[0];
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

        if (isOpen)
        {
            // 창을 연 동안에는 이동과 카메라 회전 입력을 계속 0으로 둔다
            PlayerController player = GetPlayer();
            if (player != null)
            {
                player.AxisX = 0;
                player.AxisY = 0;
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

        clientInput = FindObjectOfType<ClientInputManager>();
        keyInput = FindObjectOfType<InputManager>();
        playerCamera = player.TargetCamera;

        clientInputWasEnabled = clientInput != null && clientInput.enabled;
        keyInputWasEnabled = keyInput != null && keyInput.enabled;
        playerCameraWasEnabled = playerCamera != null && playerCamera.enabled;

        if (clientInput != null) clientInput.enabled = false;
        if (keyInput != null) keyInput.enabled = false;
        // 마우스 이동·휠로 카메라가 돌거나 줌되지 않게 캐릭터 카메라 갱신을 멈춘다
        if (playerCamera != null)
        {
            playerCamera.AxisX = 0;
            playerCamera.AxisY = 0;
            playerCamera.enabled = false;
        }

        player.AxisX = 0;
        player.AxisY = 0;
        player.SetRunning(false);

        isOpen = true;
        status = "";
        Debug.Log("스킬 테스트 창 열림");
    }

    private void Close()
    {
        if (clientInput != null) clientInput.enabled = clientInputWasEnabled;
        if (keyInput != null) keyInput.enabled = keyInputWasEnabled;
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
        if (isOpen == false || IsSingleTest() == false)
        {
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

        bool canFire = selected >= 0 && entries[selected].state == EntryState.Available && isFiring == false;
        GUI.enabled = canFire;
        if (GUILayout.Button(selected >= 0 ? $"발동: {entries[selected].name}" : "발동 (아이템을 고르세요)", GUILayout.Height(32)))
        {
            StartCoroutine(Fire(entries[selected].code));
        }
        GUI.enabled = true;

        GUILayout.Label("테스트 우회: 고른 아이템을 바로 지급, 쓰지 않은 보유 아이템은 교체");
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
            selected = index;
            status = "";
        }
        GUILayout.EndHorizontal();

        GUI.color = oldColor;
        GUI.backgroundColor = oldBackground;
    }

    /// <summary>
    /// 고른 아이템을 실제 게임과 같은 경로로 지급 → 준비 → 사용한다
    /// </summary>
    private IEnumerator Fire(ItemCode code)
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

        // 준비 → 다음 프레임 사용 (E, F를 누른 것과 같은 호출)
        player.ItemReady();
        if (player.GetState() != PlayerController.pState.ItemReady)
        {
            status = $"{code} 준비 불가 (상태: {player.GetState()})";
            isFiring = false;
            yield break;
        }
        yield return null;

        player.ItemUse();
        bool used = player.curItems != null && player.curItems.IsItemUsed;
        status = used ? $"{code} 발동" : $"{code} 사용 불가 (상태: {player.GetState()})";
        Debug.Log($"스킬 테스트: {status}");
        isFiring = false;
    }
#endif
}
