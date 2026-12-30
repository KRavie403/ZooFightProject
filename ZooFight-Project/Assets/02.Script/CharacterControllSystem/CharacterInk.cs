using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 먹물에 맞은 캐릭터의 몸에 얼룩을 묻힌다. 원래 재질은 그대로 두고 얼룩만 그리는 재질을 덧씌웠다가 뺀다.
/// 얼룩은 뼈를 중심으로 한 방향마다 하나씩 있어 움직여도 몸에 붙어 있다. 묻어 있는 동안 걸으면 발자국도 남긴다
/// </summary>
public class CharacterInk : MonoBehaviour
{
    const string shaderPath = "InkStain";
    const float popTime = 0.15f;
    const float shrinkTime = 0.35f;

    // 발자국 (캐릭터 크기 1 기준). 수명과 옅어지는 정도는 프리팹에서 정한다
    const string footprintPath = "Ink/InkFootprint";
    const float strideLength = 0.40f;
    const float footWidth = 0.11f;          // 가운데에서 발까지의 거리
    const float footprintSize = 0.32f;
    const float footprintHeight = 0.035f;   // 바닥 얼룩과 겹쳐도 깜빡이지 않도록 조금 띄운다
    const float maxStep = 1.5f;             // 한 프레임에 이보다 멀리 가면 걸은 것이 아니라 옮겨진 것이다
    static readonly RaycastHit[] groundHits = new RaycastHit[16];

    static readonly int useEmissionId = Shader.PropertyToID("_UseEmission");
    static readonly int countId = Shader.PropertyToID("_InkCount");
    static readonly int centerId = Shader.PropertyToID("_InkCenter");
    static readonly int axisId = Shader.PropertyToID("_InkAxis");
    static readonly int downId = Shader.PropertyToID("_InkDown");

    struct Stain
    {
        public string bone;
        public Vector3 center;      // 뼈에서 얼룩의 중심축이 시작하는 곳까지 (캐릭터 크기 1 기준)
        public Vector3 direction;   // 얼룩이 있는 쪽 (뼈 기준)
        public float angle;         // 얼룩의 크기(라디안)
        public float distance;      // 중심에서 이보다 먼 표면에는 묻지 않는다

        public Stain(string bone, Vector3 center, Vector3 direction, float angle, float distance)
        {
            this.bone = bone;
            this.center = center;
            this.direction = direction.normalized;
            this.angle = angle;
            this.distance = distance;
        }
    }

    static readonly Vector3 headCenter = new Vector3(0.0f, 0.15f, 0.01f);
    // 큰 얼룩. 어느 쪽에서 봐도 보이도록 앞뒤와 양옆에 나눠 둔다
    static readonly Stain[] bigStains =
    {
        new Stain("mixamorig:Head", headCenter, new Vector3(1.00f, 0.30f, 0.30f), 0.50f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(-1.00f, 0.10f, -0.10f), 0.50f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(-0.30f, 0.80f, 0.80f), 0.46f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(0.20f, 0.25f, -1.00f), 0.55f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(0.45f, 1.00f, -0.35f), 0.46f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(-0.65f, 0.55f, -0.80f), 0.46f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(-0.60f, -0.35f, 0.80f), 0.42f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(0.55f, -0.30f, 0.80f), 0.42f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(0.80f, -0.30f, -0.70f), 0.42f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(-0.50f, -0.40f, -0.90f), 0.40f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(0.00f, 1.00f, 0.10f), 0.55f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(0.40f, 0.80f, 0.80f), 0.46f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(-1.00f, 0.70f, 0.15f), 0.26f, 0.27f),
        new Stain("mixamorig:Head", headCenter, new Vector3(0.95f, 0.90f, -0.10f), 0.26f, 0.27f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(0.45f, 0.10f, 1.00f), 0.52f, 0.16f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(-0.30f, 0.20f, -1.00f), 0.58f, 0.16f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(-1.00f, -0.20f, 0.40f), 0.50f, 0.16f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(1.00f, 0.10f, -0.30f), 0.50f, 0.16f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(-0.50f, 0.70f, 0.80f), 0.42f, 0.16f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(0.60f, -0.70f, 0.70f), 0.44f, 0.16f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(0.60f, -0.60f, -0.90f), 0.46f, 0.16f),
        new Stain("mixamorig:Spine1", Vector3.zero, new Vector3(-0.70f, -0.70f, -0.50f), 0.44f, 0.16f),
        new Stain("mixamorig:LeftArm", Vector3.zero, new Vector3(0.30f, 0.70f, -1.00f), 0.75f, 0.08f),
        new Stain("mixamorig:RightArm", Vector3.zero, new Vector3(-0.30f, 0.70f, 1.00f), 0.75f, 0.08f),
        new Stain("mixamorig:LeftForeArm", Vector3.zero, new Vector3(0.30f, 0.20f, -1.00f), 0.95f, 0.07f),
        new Stain("mixamorig:RightForeArm", Vector3.zero, new Vector3(-0.30f, 0.60f, -1.00f), 0.95f, 0.07f),
        new Stain("mixamorig:LeftUpLeg", Vector3.zero, new Vector3(0.40f, 0.70f, 1.00f), 0.75f, 0.08f),
        new Stain("mixamorig:RightUpLeg", Vector3.zero, new Vector3(-0.40f, 0.70f, -1.00f), 0.75f, 0.08f),
        new Stain("mixamorig:LeftLeg", Vector3.zero, new Vector3(-1.00f, 0.20f, 0.40f), 0.90f, 0.08f),
        new Stain("mixamorig:RightLeg", Vector3.zero, new Vector3(1.00f, -0.20f, 0.50f), 0.90f, 0.08f),
    };

    // 몸통의 큰 얼룩 사이에 흩뿌리는 작은 얼룩의 수. 머리에는 큰 얼룩만 묻힌다. 큰 얼룩과 더해 셰이더의 MAX_INK를 넘으면 안 된다
    const int bodyDots = 6;
    static readonly string[] limbDots =
    {
        "mixamorig:LeftArm", "mixamorig:RightArm", "mixamorig:LeftForeArm", "mixamorig:RightForeArm",
        "mixamorig:LeftUpLeg", "mixamorig:RightUpLeg", "mixamorig:LeftLeg", "mixamorig:RightLeg",
    };

    readonly List<Renderer> renderers = new List<Renderer>();
    Stain[] stains;
    Transform[] bones;
    float[] seeds;
    Vector4[] centers;
    Vector4[] axes;
    Vector4[] downs;
    Material material;
    float startTime = 0.0f;
    float endTime = 0.0f;
    ParticleSystem footprints;
    Vector3 lastPosition;
    float walked = 0.0f;
    bool isLeftFoot = false;

    /// <summary>
    /// time초 동안 character의 몸에 먹물을 묻힌다. 묻어 있는 동안 또 맞으면 시간만 다시 센다
    /// </summary>
    public static void Play(GameObject character, float time)
    {
        CharacterInk ink = character.GetComponent<CharacterInk>();
        if (ink == null)
        {
            Shader shader = Resources.Load<Shader>(shaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError($"먹물 얼룩 셰이더를 쓸 수 없습니다: Resources/{shaderPath}");
                return;
            }
            ink = character.AddComponent<CharacterInk>();
            ink.Begin(shader);
        }
        ink.endTime = Time.time + time;
    }

    // 작은 얼룩은 맞을 때마다 자리와 크기가 다르다
    static Stain[] CreateStains()
    {
        List<Stain> list = new List<Stain>(bigStains);
        for (int i = 0; i < bodyDots; i++)
        {
            // 한쪽에 몰리지 않게 빙 둘러 가며 놓는다
            float turn = (i + Random.Range(-0.4f, 0.4f)) * Mathf.PI * 2.0f / bodyDots * 3.0f;
            Vector3 direction = new Vector3(Mathf.Sin(turn), Random.Range(-0.8f, 0.7f), Mathf.Cos(turn));
            list.Add(new Stain("mixamorig:Spine1", Vector3.zero, direction, Random.Range(0.14f, 0.30f), 0.16f));
        }
        foreach (string bone in limbDots)
        {
            float turn = Random.Range(0.0f, Mathf.PI * 2.0f);
            Vector3 direction = new Vector3(Mathf.Sin(turn), Random.Range(0.4f, 1.2f), Mathf.Cos(turn));
            list.Add(new Stain(bone, Vector3.zero, direction, Random.Range(0.35f, 0.60f), 0.08f));
        }
        return list.ToArray();
    }

    void Begin(Shader shader)
    {
        stains = CreateStains();
        bones = new Transform[stains.Length];
        seeds = new float[stains.Length];
        centers = new Vector4[stains.Length];
        axes = new Vector4[stains.Length];
        downs = new Vector4[stains.Length];
        startTime = Time.time;
        material = new Material(shader);
        foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            // 덧씌운 재질은 마지막 서브메시에만 그려지므로 재질이 하나인 메시만 쓴다 (캐릭터는 모두 하나다)
            Material source = renderer.sharedMaterial;
            if (source == null || renderer.sharedMaterials.Length != 1) continue;
            if (renderer.GetComponentInParent<Items>(true) != null || renderer.GetComponentInParent<EffectPlayer>(true) != null) continue;
            // 눈(발광 재질)에는 묻히지 않아 표정이 보이게 한다
            if (source.HasProperty(useEmissionId) && source.GetFloat(useEmissionId) == 1.0f) continue;

            for (int i = 0; i < stains.Length; i++)
            {
                if (bones[i] != null) continue;
                foreach (Transform bone in renderer.bones)
                {
                    if (bone != null && bone.name == stains[i].bone) { bones[i] = bone; break; }
                }
            }
            renderer.sharedMaterials = new Material[] { source, material };
            renderers.Add(renderer);
        }
        for (int i = 0; i < seeds.Length; i++) seeds[i] = Random.Range(0.0f, Mathf.PI * 2.0f);
        UpdateStains();

        lastPosition = transform.position;
        GameObject prefab = Resources.Load<GameObject>(footprintPath);
        if (prefab == null) Debug.LogError($"먹물 발자국을 찾을 수 없습니다: Resources/{footprintPath}");
        else footprints = Instantiate(prefab).GetComponent<ParticleSystem>();
    }

    // 애니메이션으로 뼈가 움직인 뒤에 따라간다
    void LateUpdate()
    {
        if (Time.time >= endTime + shrinkTime)
        {
            Destroy(this);
            return;
        }
        UpdateStains();
        UpdateFootprints();
    }

    // 걸은 거리마다 왼발과 오른발을 번갈아 찍는다. 보이기만 하고 밟아도 효과는 없다
    void UpdateFootprints()
    {
        Vector3 move = transform.position - lastPosition;
        lastPosition = transform.position;
        move.y = 0.0f;
        if (footprints == null || Time.time > endTime || move.magnitude > maxStep) return;

        float size = transform.lossyScale.x;
        walked += move.magnitude;
        if (walked < strideLength * size) return;
        walked = 0.0f;
        isLeftFoot = !isLeftFoot;

        Vector3 forward = move.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, forward) * (isLeftFoot ? -footWidth : footWidth) * size;
        if (!TryGetFloor(transform.position + side, size, out float floorY)) return;

        ParticleSystem.EmitParams print = new ParticleSystem.EmitParams();
        print.position = new Vector3(transform.position.x + side.x, floorY + footprintHeight, transform.position.z + side.z);
        print.rotation = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg + Random.Range(-8.0f, 8.0f);
        print.startSize = footprintSize * size * Random.Range(0.9f, 1.1f);
        footprints.Emit(print, 1);
    }

    // 발밑의 바닥이나 블록 윗면을 찾는다. 공중에 떠 있으면 false
    static bool TryGetFloor(Vector3 foot, float size, out float floorY)
    {
        bool found = false;
        floorY = 0.0f;
        int count = Physics.RaycastNonAlloc(foot + Vector3.up * 0.3f * size, Vector3.down, groundHits, 0.45f * size, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider hit = groundHits[i].collider;
            if (hit.GetComponentInParent<PlayerController>() != null || hit.GetComponentInParent<Items>() != null) continue;
            if (!found || groundHits[i].point.y > floorY) floorY = groundHits[i].point.y;
            found = true;
        }
        return found;
    }

    void UpdateStains()
    {
        float size = transform.lossyScale.x;
        float rate = Mathf.Clamp01((Time.time - startTime) / popTime);
        if (Time.time > endTime && endTime > 0.0f) rate = Mathf.Min(rate, 1.0f - (Time.time - endTime) / shrinkTime);

        int count = 0;
        for (int i = 0; i < stains.Length; i++)
        {
            if (bones[i] == null) continue;
            Quaternion rotation = bones[i].rotation;
            Vector3 center = bones[i].position + rotation * stains[i].center * size;
            Vector3 axis = rotation * stains[i].direction;
            Vector3 down = -transform.up;
            centers[count] = new Vector4(center.x, center.y, center.z, stains[i].distance * size);
            axes[count] = new Vector4(axis.x, axis.y, axis.z, stains[i].angle * Mathf.Max(rate, 0.0f));
            downs[count] = new Vector4(down.x, down.y, down.z, seeds[i]);
            count++;
        }
        material.SetInt(countId, count);
        material.SetVectorArray(centerId, centers);
        material.SetVectorArray(axisId, axes);
        material.SetVectorArray(downId, downs);
    }

    void OnDestroy()
    {
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;
            renderer.sharedMaterials = new Material[] { renderer.sharedMaterials[0] };
        }
        renderers.Clear();
        // 이미 찍힌 발자국은 차례로 사라지고, 다 사라지면 프리팹 설정(Stop Action)으로 스스로 없어진다
        if (footprints != null) footprints.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (material != null) Destroy(material);
    }
}
