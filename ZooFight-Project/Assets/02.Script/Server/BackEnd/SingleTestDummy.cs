using System.Collections;
using UnityEngine;

/*
 * 개발용 싱글 테스트 상대 팀 더미 (SingleTestLauncher가 붙인다)
 * 아이템 효과는 맞은 캐릭터 본인의 클라이언트(Gamemanager.currentPlayer)에서만 적용되므로,
 * 1인 테스트에서 효과를 보려면 상대 팀 캐릭터가 내 캐릭터에게 아이템을 써야 한다
 * F3: 내 앞에 상대 팀 더미 생성 / 제거
 * F4: 더미가 스킬 테스트 창(T)에서 고른 아이템을 나에게 사용
 *   - 더미는 원격 캐릭터처럼 움직인다: 받은 위치(curNetPos/curNetRot)를 따라가고, 아이템은
 *     WorldManager가 다른 플레이어의 메시지를 받았을 때와 같은 GetItem(code) → ExecuteItemReady(true) → ExecuteItemUse()로 쓴다
 *   - 메시지를 보내지 않고, WorldManager의 플레이어 목록과 매치 세션에도 넣지 않는다 (동기화, 점수, UI 영향 없음)
 *   - 사용 직전에 아이템 사거리(Value5)만큼 떨어진 내 정면으로 옮겨 나를 바라보게 한다
 * 에디터와 Development Build의 싱글 테스트 모드에서만 동작한다
 */
public class SingleTestDummy : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const KeyCode toggleKey = KeyCode.F3;
    private const KeyCode useKey = KeyCode.F4;
    // 사거리 값이 없는 아이템(두루마리, 음료)을 쓸 때 더미를 둘 거리
    private const float defaultDistance = 3.0f;
    private const float minDistance = 1.0f;

    private PlayerController dummy;
    private bool isUsing = false;

    public string Status { get; private set; } = "";
    public bool HasDummy => dummy != null;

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
            if (dummy == null) Spawn();
            else Remove();
        }

        if (Input.GetKeyDown(useKey) && isUsing == false)
        {
            SingleTestSkillPanel panel = GetComponent<SingleTestSkillPanel>();
            if (panel == null || panel.TryGetSelectedCode(out ItemCode code) == false)
            {
                SetStatus("더미: 스킬 테스트 창(T)에서 사용 가능한 아이템을 먼저 고르세요");
                return;
            }
            StartCoroutine(UseItem(code));
        }
    }

    private void SetStatus(string text)
    {
        Status = text;
        Debug.Log($"스킬 테스트 {text}");
    }

    private void Spawn()
    {
        PlayerController me = GetPlayer();
        WorldManager world = WorldManager.Inst;
        if (me == null || world == null || world.playerPrefeb == null || world.playerPrefeb.Length == 0 || world.playerPrefeb[0] == null)
        {
            SetStatus("더미: 내 캐릭터나 캐릭터 프리팹이 없어 만들 수 없습니다");
            return;
        }

        // 꺼진 부모 아래에서 만들어 카메라를 끈 뒤 켠다 (더미 카메라의 Awake·OnEnable이 실행되지 않게)
        GameObject holder = new GameObject("SingleTestDummy Holder");
        holder.SetActive(false);
        GameObject obj = Instantiate(world.playerPrefeb[0], holder.transform);
        obj.name = "SingleTestDummy (상대 팀)";

        CharacterCamera cam = obj.GetComponentInChildren<CharacterCamera>(true);
        if (cam != null) cam.gameObject.SetActive(false);
        foreach (AudioListener listener in obj.GetComponentsInChildren<AudioListener>(true))
        {
            listener.enabled = false;
        }

        dummy = obj.GetComponent<PlayerController>();
        dummy.myTeam = me.GetEnemyTeam();
        Place(me, defaultDistance);

        obj.transform.SetParent(null, true);
        Destroy(holder);

        SetStatus($"더미 생성 ({dummy.myTeam}, 내 팀 {me.myTeam})");
    }

    private void Remove()
    {
        if (dummy.curItems != null && dummy.curItems.IsItemUsed)
        {
            SetStatus($"더미: {dummy.curItems.myCode} 사용 중이라 지금은 제거할 수 없습니다");
            return;
        }

        ReturnHeldItem();
        Destroy(dummy.gameObject);
        dummy = null;
        SetStatus("더미 제거");
    }

    // 내 정면 distance 거리에 두고 나를 바라보게 한다. 원격 캐릭터는 curNetPos/curNetRot을 따라가므로 같이 넣는다
    private void Place(PlayerController me, float distance)
    {
        Vector3 forward = me.transform.forward;
        forward.y = 0;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();

        Vector3 position = me.transform.position + forward * distance;
        Quaternion rotation = Quaternion.LookRotation(-forward, Vector3.up);

        dummy.transform.SetPositionAndRotation(position, rotation);
        dummy.curNetPos = position;
        dummy.curNetRot = rotation.eulerAngles;
        dummy.curNetAxis = Vector2.zero;
    }

    // 쓰지 않은 보유 아이템을 풀로 돌려보낸다
    private void ReturnHeldItem()
    {
        if (dummy == null || dummy.curItems == null) return;

        dummy.ExecuteItemReady(false);
        Items old = dummy.curItems;
        old.gameObject.SetActive(false);
        dummy.curItems = null;
        ObjectPoolingManager.instance.ReturnObject(old.gameObject);
    }

    private static float GetDistance(ItemCode code)
    {
        float range = 0;
        if (ItemSystem.Inst != null && ItemSystem.Inst.ItemKeys.TryGetValue(code, out Items origin) && origin != null)
        {
            range = origin.GetValues()[4];  // Value5: 던지는 아이템의 사거리, ToyHammer의 타격 거리
        }
        return range > 0 ? Mathf.Max(range, minDistance) : defaultDistance;
    }

    private IEnumerator UseItem(ItemCode code)
    {
        PlayerController me = GetPlayer();
        if (dummy == null || me == null)
        {
            SetStatus("더미: F3으로 더미를 먼저 만드세요");
            yield break;
        }
        if (dummy.curItems != null && dummy.curItems.IsItemUsed)
        {
            SetStatus($"더미: {dummy.curItems.myCode} 사용 중 (효과가 끝난 뒤 다시 시도)");
            yield break;
        }

        isUsing = true;
        ReturnHeldItem();

        float distance = GetDistance(code);
        Place(me, distance);
        yield return null;

        dummy.GetItem(code);
        if (dummy.curItems == null)
        {
            SetStatus($"더미: {code} 지급 실패");
            isUsing = false;
            yield break;
        }

        // 준비 상태에서 아이템이 손에 보이고 사용 방향(더미 정면 = 나)이 정해진다
        dummy.ExecuteItemReady(true);
        yield return new WaitForSeconds(0.3f);
        dummy.ExecuteItemUse();

        SetStatus($"더미가 {code} 사용 (거리 {distance:F1}m)");

        // 뿅망치는 휘두른 플레이어의 클라이언트가 내리찍을 때 보내는 확인(HammerImpactMessage)을 받아야 타격한다.
        // 더미에는 그 클라이언트가 없으므로, 더미가 쓰러지지 않았으면 같은 시점에 확인을 대신 넣는다
        if (dummy.curItems is Item_ToyHammer hammer)
        {
            yield return new WaitForSeconds(PlayerController.SmashImpactDelay);
            if (dummy != null && !dummy.IsDown && dummy.curItems == hammer)
                hammer.ConfirmImpact();
        }
        isUsing = false;
    }

    private void OnDestroy()
    {
        if (dummy != null)
        {
            Destroy(dummy.gameObject);
        }
    }
#endif
}
