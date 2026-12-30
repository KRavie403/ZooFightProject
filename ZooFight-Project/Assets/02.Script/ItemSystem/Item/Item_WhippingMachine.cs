using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아이템명 : 휘핑기
/// Value 1 밀려나는 속도
/// Value 2 바람을 내는 시간
/// Value 3 바람의 반경
/// Value 4 바람의 길이
/// 앞에 있는 캐릭터를 팀 구분 없이 바람으로 날려 보내고(한 번 쓸 때 한 번씩), 블록은 바람을 내는 동안 조금씩 민다
/// </summary>

public class Item_WhippingMachine : Items
{
    public Item_WhippingMachine(PlayerController player) : base(player)
    {

    }

    // 총구에서 나오는 바람 이펙트. 바람을 내는 동안만 켠다
    [SerializeField] GameObject wind;

    /// <summary>
    /// 맞은 캐릭터가 밀려나는 지점까지의 거리 (바람 끝보다 조금 더 멀리)
    /// </summary>
    public float PushDistance => Value4 + 1.0f;

    // 블록이 바람에 밀리는 속도. 걸어서 미는 속도(0.6)보다 조금 느리다
    const float blockPushSpeed = 0.5f;
    // 쓰는 사람이 반동으로 뒤로 밀리는 속도. 한 번 쓰면 0.25쯤 물러난다
    const float recoilSpeed = 0.25f;

    // 벽이나 블록에 부딪힌 바람이 면을 따라 퍼지는 이펙트
    const string splashPath = "EffectPrefabs/WindSplash";
    const float windViewLength = 12.0f;     // 바람 이펙트가 날아가는 가장 먼 거리보다 길게 본다
    const float splashGap = 0.06f;          // 면과 겹쳐 깜빡이지 않도록 띄우는 거리
    const float ringDepth = 0.4f;           // 휘어진 바람 고리의 앞뒤 두께. 이만큼 앞에서 지워야 면을 뚫지 않는다
    static ParticleSystem.Particle[] windParticles = new ParticleSystem.Particle[256];
    ParticleSystem[] winds;
    ParticleSystem splash;

    protected override IEnumerator ItemActions()
    {
        yield return base.ItemActions();

        if (wind != null) wind.SetActive(true);
        AudioManager.Inst.PlayItemSound("Whipping Gun", transform.position);

        HashSet<PlayerController> hitTargets = new HashSet<PlayerController>();
        float duringTime = 0;
        // 쓰던 플레이어가 쓰러지거나 나가면 바람도 멈춘다
        while (duringTime < Value2 && myPlayer != null && !myPlayer.IsDown)
        {
            duringTime += Time.deltaTime;
            foreach (PlayerController target in ScanEnemiesAhead(Value4, Value3, true))
            {
                if (hitTargets.Add(target)) ((IHitScanTarget)target).Hit(this);
            }
            // 블록과 자기 위치는 쓴 사람의 클라이언트가 정해서 보낸다 (걸어서 밀기와 같음)
            if (myPlayer == Gamemanager.Inst.currentPlayer && !Gamemanager.Inst.IsGameEnd)
            {
                PushBlocksAhead(Value4, Value3, blockPushSpeed * Time.deltaTime);
                myPlayer.Recoil(recoilSpeed * Time.deltaTime);
            }
            yield return null;
        }

        ReturnItem();
    }

    // 파티클이 움직인 뒤에 확인해야 면을 뚫고 나간 모습이 보이지 않는다
    void LateUpdate()
    {
        if (wind == null || !wind.activeInHierarchy || myPlayer == null) return;

        Vector3 origin = ShootOrigin;
        Vector3 forward = myPlayer.transform.forward;
        float distance = GetClearDistance(origin, forward, windViewLength, out Vector3 normal);
        if (normal == Vector3.zero)
        {
            StopSplash();
            return;
        }

        Vector3 point = origin + forward * distance;
        bool isHit = StopWindAt(new Plane(normal, point + normal * splashGap));
        // 첫 바람이 면에 닿을 때부터 퍼진다
        if (isHit && splash == null)
        {
            GameObject prefab = Resources.Load<GameObject>(splashPath);
            if (prefab == null) return;
            splash = Instantiate(prefab).GetComponent<ParticleSystem>();
        }
        // 블록이 밀리면 이펙트도 면을 따라간다
        if (splash != null) splash.transform.SetPositionAndRotation(point + normal * splashGap, Quaternion.LookRotation(normal));
    }

    // 면 너머로 간 바람 파티클을 지운다. 지운 것이 있으면 true
    bool StopWindAt(Plane surface)
    {
        if (winds == null) winds = wind.GetComponentsInChildren<ParticleSystem>(true);
        bool isHit = false;
        foreach (ParticleSystem system in winds)
        {
            if (windParticles.Length < system.particleCount) windParticles = new ParticleSystem.Particle[system.particleCount];
            int count = system.GetParticles(windParticles);
            bool isWorld = system.main.simulationSpace == ParticleSystemSimulationSpace.World;
            bool isRing = system.GetComponent<ParticleSystemRenderer>().renderMode == ParticleSystemRenderMode.Mesh;
            float margin = isRing ? ringDepth : 0.0f;
            int left = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 position = windParticles[i].position;
                if (!isWorld) position = system.transform.TransformPoint(position);
                if (surface.GetDistanceToPoint(position) > margin) windParticles[left++] = windParticles[i];
            }
            if (left == count) continue;
            system.SetParticles(windParticles, left);
            isHit = true;
        }
        return isHit;
    }

    // 퍼지던 이펙트는 마저 사라지고, 다 사라지면 프리팹 설정(Stop Action)으로 스스로 없어진다
    void StopSplash()
    {
        if (splash != null) splash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        splash = null;
    }

    public override void ItemEnd()
    {
        StopSplash();
        if (wind != null) wind.SetActive(false);
        base.ItemEnd();
    }

    protected override void PlayUseMotion()
    {
        myPlayer.PlayShoot();
    }
}
