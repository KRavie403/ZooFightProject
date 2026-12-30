using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 블록을 밀거나 캐릭터를 잡는 동안의 자세. 애니메이션이 적용된 뒤 상체를 그쪽으로 돌리고 두 손을 블록 면이나 캐릭터의 몸에 붙인다.
/// 뼈만 돌리므로 캐릭터의 방향, 카메라, 충돌, 이동에는 영향이 없다. PlayerController가 Update에서 Restore, LateUpdate에서 Apply를 부른다
/// </summary>
public class PushPose
{
    private const float HipRatio = 1.0f / 6.0f;     // 블록 쪽으로 도는 각도 중 골반(하체)이 맡는 비율. 나머지는 허리 세 마디가 나눠 돈다 (90도면 골반 15도 + 상체 75도)
    private const float MaxAngle = 100.0f;
    private const float BlendTime = 0.15f;          // 자세가 들어가고 풀리는 시간(초)
    private const float TurnSpeed = 720.0f;         // 미는 방향이 바뀔 때 상체가 따라 도는 속도(도/초)

    // 아래 길이는 캐릭터 크기(lossyScale) 1 기준이다
    private const float HandSkin = 0.02f;           // 뼈에서 손 표면까지의 두께. 이만큼 띄워 손이 블록을 뚫지 않게 한다
    private const float PalmGap = 0.025f;           // 손바닥을 붙일 때 손목과 블록 면 사이의 거리
    private const float HandDrop = 0.02f;           // 어깨보다 이만큼 아래를 짚는다
    private const float NearDistance = 0.4f;        // 밀지 않을 때도 블록 면에서 이 거리 안에 있으면 흔드는 손이 블록을 뚫지 않게 한다
    private const float EdgeMargin = 0.05f;         // 블록 모서리에서 이만큼 안쪽을 짚는다
    private const float HoldRadiusRate = 0.6f;      // 캐릭터를 잡을 때 손이 닿는 자리. 옷을 입은 몸은 충돌 캡슐보다 가늘다
    private const float HeadFront = 0.21f;          // 머리 뼈에서 얼굴 앞까지의 거리. 얼굴이 블록에 묻히지 않게 몸을 뒤로 물릴 때 쓴다

    // 블록 그림은 충돌 상자보다 조금 튀어나와 있다. 보이는 면을 기준으로 하되, 이보다 더 튀어나온 것은 일부에만 있는 장식으로 보고 무시한다
    private const float MaxOverhang = 0.05f;

    private class Arm
    {
        public Transform upper;
        public Transform fore;
        public Transform hand;
        public Transform[] fingers;                 // 손 아래의 모든 뼈
        public float side;                          // 왼쪽 -1, 오른쪽 1
    }

    private static readonly Collider[] _nearColliders = new Collider[32];

    private readonly Transform _root;
    private readonly Transform _hips;
    private readonly Transform[] _spines;
    private readonly Transform _head;
    private readonly Arm _left;
    private readonly Arm _right;
    private readonly List<Transform> _bones = new List<Transform>();
    private readonly Quaternion[] _animated;        // Apply 직전의 회전. 화면 밖에서 Animator가 뼈를 갱신하지 않아도 회전이 쌓이지 않게 되돌린다
    private Vector3 _animatedHips;
    private bool _isApplied;

    private float _holdWeight;
    private Transform _holdTarget;                  // 잡고 있는 (또는 방금 놓은) 캐릭터
    private float _holdRadius;
    private float _weight;
    private float _angle;
    private BlockObject _block;
    private BoxCollider _blockCollider;
    private Vector3 _overhangMin;                   // 블록 그림이 충돌 상자보다 튀어나온 길이 (월드 -x, -y, -z 쪽)
    private Vector3 _overhangMax;                   // (+x, +y, +z 쪽)

    /// <summary>
    /// 필요한 뼈가 모두 있는 캐릭터인지. 없으면 자세를 바꾸지 않는다
    /// </summary>
    public bool IsValid { get; }

    public PushPose(Transform root)
    {
        _root = root;
        Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
        {
            if (bone.name.StartsWith("mixamorig:")) bones[bone.name.Substring("mixamorig:".Length)] = bone;
        }

        bones.TryGetValue("Hips", out _hips);
        _spines = new[] { Find(bones, "Spine"), Find(bones, "Spine1"), Find(bones, "Spine2") };
        _head = Find(bones, "Head");
        _left = FindArm(bones, "Left", -1.0f);
        _right = FindArm(bones, "Right", 1.0f);
        IsValid = _hips != null && _head != null && System.Array.TrueForAll(_spines, x => x != null) && _left != null && _right != null;
        if (!IsValid) return;

        _bones.Add(_hips);
        _bones.AddRange(_spines);
        foreach (Arm arm in new[] { _left, _right }) _bones.AddRange(new[] { arm.upper, arm.fore, arm.hand });
        _animated = new Quaternion[_bones.Count];
    }

    private static Transform Find(Dictionary<string, Transform> bones, string name)
    {
        return bones.TryGetValue(name, out Transform bone) ? bone : null;
    }

    private static Arm FindArm(Dictionary<string, Transform> bones, string prefix, float side)
    {
        Arm arm = new Arm
        {
            upper = Find(bones, prefix + "Arm"),
            fore = Find(bones, prefix + "ForeArm"),
            hand = Find(bones, prefix + "Hand"),
            side = side
        };
        if (arm.upper == null || arm.fore == null || arm.hand == null) return null;

        List<Transform> fingers = new List<Transform>();
        foreach (KeyValuePair<string, Transform> bone in bones)
        {
            if (bone.Key.StartsWith(prefix + "Hand") && bone.Value != arm.hand) fingers.Add(bone.Value);
        }
        arm.fingers = fingers.ToArray();
        return arm;
    }

    /// <summary>
    /// 지난 프레임에 바꾼 뼈를 애니메이션 자세로 되돌린다. Animator가 갱신되기 전(Update)에 부른다
    /// </summary>
    public void Restore()
    {
        if (!_isApplied) return;
        _isApplied = false;
        _hips.localPosition = _animatedHips;
        for (int i = 0; i < _bones.Count; i++) _bones[i].localRotation = _animated[i];
    }

    /// <summary>
    /// 미는 자세를 적용한다. 애니메이션이 적용된 뒤(LateUpdate)에 부른다
    /// </summary>
    /// <param name="block">밀고 있는 블록. 밀지 않으면 null (자세를 천천히 푼다)</param>
    /// <param name="isUpperAction">마시기, 던지기 같은 상체 모션 중인지. 그동안은 손 위치를 고치지 않는다</param>
    /// <param name="isRightHandFree">오른손에 아이템이 없는지. 들고 있으면 오른손은 블록에 붙이지 않는다</param>
    /// <param name="holdTarget">잡고 있는 캐릭터. 없으면 null</param>
    /// <param name="holdRadius">잡고 있는 캐릭터의 몸 반지름</param>
    public void Apply(BlockObject block, bool isUpperAction, bool isRightHandFree, Transform holdTarget, float holdRadius)
    {
        if (!IsValid) return;

        if (ApplyHold(holdTarget, holdRadius, isRightHandFree)) return;

        _weight = Mathf.MoveTowards(_weight, block != null ? 1.0f : 0.0f, Time.deltaTime / BlendTime);
        if (_weight <= 0.0f)
        {
            if (isUpperAction) return;
            block = FindNearBlock();
            if (block == null) return;
        }

        if (block != null && block != _block)
        {
            _block = block;
            _blockCollider = System.Array.Find(block.GetComponentsInChildren<BoxCollider>(), x => !x.isTrigger);
            if (_blockCollider != null) MeasureOverhang(block);
        }
        if (_block == null || _blockCollider == null) return;

        Bounds bounds = GetBounds(_blockCollider);
        Vector3 pushDir = -GetFaceNormal(bounds, _root.position);
        float overhang = Mathf.Abs(Vector3.Dot(pushDir.x + pushDir.z > 0.0f ? _overhangMin : _overhangMax, pushDir));
        Vector3 facePoint = bounds.center - pushDir * (Mathf.Abs(Vector3.Dot(bounds.extents, pushDir)) + overhang);

        Vector3 forward = Vector3.ProjectOnPlane(_root.forward, Vector3.up);
        float target = Mathf.Clamp(Vector3.SignedAngle(forward, pushDir, Vector3.up), -MaxAngle, MaxAngle);
        // 새로 밀기 시작할 때는 바로 그 방향으로, 미는 중에 방향이 바뀌면 따라 돌게 한다
        if (block != null) _angle = _weight * BlendTime <= Time.deltaTime ? target : Mathf.MoveTowards(_angle, target, TurnSpeed * Time.deltaTime);

        SaveAnimated();

        float weight = Mathf.SmoothStep(0.0f, 1.0f, _weight);
        TurnBody(_angle * weight);

        // 머리가 커서 블록을 마주보면 얼굴이 블록에 묻힌다. 묻히는 만큼 몸을 뒤로 물린다
        float headOver = Vector3.Dot(_head.position - facePoint, pushDir) + HeadFront * _root.lossyScale.y;
        if (headOver > 0.0f) _hips.position -= pushDir * (headOver * weight);

        if (isUpperAction) return;
        float halfWidth = Mathf.Abs(Vector3.Dot(bounds.extents, Vector3.Cross(Vector3.up, pushDir)));
        PlaceHand(_left, bounds.center, halfWidth, bounds.max.y, facePoint, pushDir, weight, true);
        PlaceHand(_right, bounds.center, halfWidth, bounds.max.y, facePoint, pushDir, weight, isRightHandFree);
    }

    /// <summary>
    /// 지금 상체가 캐릭터의 정면에서 돌아간 각도(도). 미는 자세일 때만 0이 아니다
    /// </summary>
    public float BodyAngle => _angle * Mathf.SmoothStep(0.0f, 1.0f, _weight);

    /// <summary>
    /// 아이템을 드는 오른손을 targetPoint로 옮긴다. point는 손과 함께 움직이는 자리(ItemPoint)다. Apply 다음에 부른다
    /// </summary>
    public void CarryRight(Transform point, Vector3 targetPoint, float weight)
    {
        if (!IsValid || weight <= 0.0f) return;
        if (!_isApplied) SaveAnimated();

        Vector3 wrist = _right.hand.position + (targetPoint - point.position) * weight;
        Quaternion rotation = _right.hand.rotation;
        Bend(_right, wrist, Vector3.down - _root.forward + _root.right);
        _right.hand.rotation = rotation;
    }

    // 잡은 캐릭터 쪽으로 상체를 돌리고 손을 뻗는다. 적용했으면 true
    private bool ApplyHold(Transform target, float radius, bool isRightHandFree)
    {
        if (target != null)
        {
            _holdTarget = target;
            _holdRadius = radius * HoldRadiusRate;
        }
        _holdWeight = _holdTarget == null ? 0.0f : Mathf.MoveTowards(_holdWeight, target != null ? 1.0f : 0.0f, Time.deltaTime / BlendTime);
        if (_holdWeight <= 0.0f)
        {
            _holdTarget = null;
            return false;
        }

        Vector3 dir = Vector3.ProjectOnPlane(_holdTarget.position - _root.position, Vector3.up).normalized;
        if (dir == Vector3.zero) return false;

        SaveAnimated();
        _weight = 0.0f;
        float weight = Mathf.SmoothStep(0.0f, 1.0f, _holdWeight);
        Vector3 forward = Vector3.ProjectOnPlane(_root.forward, Vector3.up);
        TurnBody(Mathf.Clamp(Vector3.SignedAngle(forward, dir, Vector3.up), -MaxAngle, MaxAngle) * weight);

        Vector3 center = _holdTarget.position;
        Vector3 facePoint = center - dir * _holdRadius;
        PlaceHand(_left, center, _holdRadius, float.MaxValue, facePoint, dir, weight, true);
        PlaceHand(_right, center, _holdRadius, float.MaxValue, facePoint, dir, weight, isRightHandFree);
        return true;
    }

    private void SaveAnimated()
    {
        for (int i = 0; i < _bones.Count; i++) _animated[i] = _bones[i].localRotation;
        _animatedHips = _hips.localPosition;
        _isApplied = true;
    }

    // 상체를 angle만큼 돌린다. 골반과 허리 세 마디가 나눠 돈다
    private void TurnBody(float angle)
    {
        Turn(_hips, angle * HipRatio);
        foreach (Transform spine in _spines) Turn(spine, angle * (1.0f - HipRatio) / _spines.Length);
    }

    // 캐릭터가 옆면 바로 앞에 서 있는 가장 가까운 블록. 블록 위나 아래에 있으면 해당하지 않는다
    private BlockObject FindNearBlock()
    {
        Vector3 position = _root.position;
        float scale = _root.lossyScale.y;
        float nearest = NearDistance * scale;
        BlockObject result = null;

        int count = Physics.OverlapSphereNonAlloc(position + Vector3.up * (nearest * 0.5f), nearest, _nearColliders, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!(_nearColliders[i] is BoxCollider box)) continue;
            BlockObject block = box.GetComponentInParent<BlockObject>();
            if (block == null) continue;

            Bounds bounds = GetBounds(box);
            if (position.y > bounds.max.y - EdgeMargin * scale) continue;

            Vector3 normal = GetFaceNormal(bounds, position);
            float distance = Vector3.Dot(position - bounds.center, normal) - Mathf.Abs(Vector3.Dot(bounds.extents, normal));
            if (distance <= 0.0f || distance >= nearest) continue;
            nearest = distance;
            result = block;
        }
        return result;
    }

    private static void Turn(Transform bone, float angle)
    {
        bone.rotation = Quaternion.AngleAxis(angle, Vector3.up) * bone.rotation;
    }

    // 면의 가운데(center), 절반 폭, 윗면 높이로 정해지는 면 안쪽을 짚는다
    private void PlaceHand(Arm arm, Vector3 center, float halfWidth, float top, Vector3 facePoint, Vector3 pushDir, float weight, bool isOnBlock)
    {
        float scale = _root.lossyScale.y;
        Vector3 position = arm.hand.position;
        Quaternion rotation = arm.hand.rotation;
        Vector3 pole = Vector3.down + Vector3.Cross(Vector3.up, pushDir) * (arm.side * 0.6f);   // 팔꿈치는 아래 바깥쪽으로 굽힌다

        if (isOnBlock && weight > 0.0f)
        {
            // 어깨 앞의 면을 짚는다. 팔이 짧아 손목이 면에서 떨어지면 손끝이 면에 닿도록 손을 눕힌다
            Vector3 side = Vector3.Cross(Vector3.up, pushDir);
            Vector3 point = arm.upper.position + Vector3.down * (HandDrop * scale);
            float margin = EdgeMargin * scale;
            float reachWidth = Mathf.Max(0.0f, halfWidth - margin);
            float offset = Vector3.Dot(point - center, side);
            point += side * (Mathf.Clamp(offset, -reachWidth, reachWidth) - offset);
            point.y = Mathf.Min(point.y, top - margin);
            point += pushDir * (Vector3.Dot(facePoint - point, pushDir) - PalmGap * scale);

            Vector3 reach = point - arm.upper.position;
            float length = GetLength(arm) * 0.98f;
            if (reach.magnitude > length) point = arm.upper.position + reach.normalized * length;

            float gap = Vector3.Dot(facePoint - point, pushDir) - HandSkin * scale;
            float handLength = 0.0f;
            foreach (Transform finger in arm.fingers) handLength = Mathf.Max(handLength, Vector3.Distance(finger.position, arm.hand.position));
            float tilt = handLength > 0.0f ? Mathf.Asin(Mathf.Clamp01(gap / handLength)) : 0.0f;
            // 손 뼈의 +Y는 손가락 쪽, +Z는 손바닥 쪽이다
            Vector3 fingerDir = Vector3.up * Mathf.Cos(tilt) + pushDir * Mathf.Sin(tilt);
            Vector3 palmDir = pushDir * Mathf.Cos(tilt) - Vector3.up * Mathf.Sin(tilt);

            position = Vector3.Lerp(position, point, weight);
            rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(palmDir, fingerDir), weight);
        }

        arm.hand.rotation = rotation;
        // 손가락 끝까지 면 바깥에 남도록, 면을 넘은 만큼 손을 되돌린다
        float over = Vector3.Dot(position - facePoint, pushDir);
        foreach (Transform finger in arm.fingers) over = Mathf.Max(over, Vector3.Dot(position + finger.position - arm.hand.position - facePoint, pushDir));
        over += HandSkin * scale;
        if (over > 0.0f) position -= pushDir * over;
        else if (!isOnBlock || weight <= 0.0f) return;

        Bend(arm, position, pole);
        arm.hand.rotation = rotation;
    }

    private static float GetLength(Arm arm)
    {
        return Vector3.Distance(arm.upper.position, arm.fore.position) + Vector3.Distance(arm.fore.position, arm.hand.position);
    }

    // 손이 target에 오도록 위팔과 아래팔을 굽힌다
    private static void Bend(Arm arm, Vector3 target, Vector3 pole)
    {
        Vector3 shoulder = arm.upper.position;
        float upper = Vector3.Distance(shoulder, arm.fore.position);
        float fore = Vector3.Distance(arm.fore.position, arm.hand.position);
        Vector3 dir = target - shoulder;
        float dist = Mathf.Clamp(dir.magnitude, Mathf.Abs(upper - fore) + 1e-4f, (upper + fore) * 0.999f);
        dir.Normalize();

        float along = (upper * upper - fore * fore + dist * dist) / (2.0f * dist);
        float bend = Mathf.Sqrt(Mathf.Max(0.0f, upper * upper - along * along));
        Vector3 elbow = shoulder + dir * along + Vector3.ProjectOnPlane(pole, dir).normalized * bend;

        arm.upper.rotation = Quaternion.FromToRotation(arm.fore.position - shoulder, elbow - shoulder) * arm.upper.rotation;
        arm.fore.rotation = Quaternion.FromToRotation(arm.hand.position - arm.fore.position, shoulder + dir * dist - arm.fore.position) * arm.fore.rotation;
    }

    private void MeasureOverhang(BlockObject block)
    {
        Bounds box = GetBounds(_blockCollider);
        _overhangMin = Vector3.zero;
        _overhangMax = Vector3.zero;
        foreach (MeshRenderer renderer in block.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled) continue;
            _overhangMin = Vector3.Max(_overhangMin, box.min - renderer.bounds.min);
            _overhangMax = Vector3.Max(_overhangMax, renderer.bounds.max - box.max);
        }
        _overhangMin = Vector3.Min(_overhangMin, Vector3.one * MaxOverhang);
        _overhangMax = Vector3.Min(_overhangMax, Vector3.one * MaxOverhang);
    }

    // Collider.bounds는 물리 갱신 때만 바뀌어 움직이는 블록보다 늦으므로 Transform으로 계산한다. 블록은 0°/90°로만 배치된다
    private static Bounds GetBounds(BoxCollider box)
    {
        Vector3 size = box.transform.TransformVector(box.size);
        return new Bounds(box.transform.TransformPoint(box.center), new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
    }

    /// <summary>
    /// position이 블록의 어느 옆면 바깥에 있는지 그 면의 법선(월드 ±x, ±z)을 돌려준다
    /// </summary>
    public static Vector3 GetFaceNormal(Bounds bounds, Vector3 position)
    {
        Vector3 rel = position - bounds.center;
        float outX = Mathf.Abs(rel.x) - bounds.extents.x;
        float outZ = Mathf.Abs(rel.z) - bounds.extents.z;
        if (outX >= outZ) return rel.x >= 0.0f ? Vector3.right : Vector3.left;
        return rel.z >= 0.0f ? Vector3.forward : Vector3.back;
    }
}
