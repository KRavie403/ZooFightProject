using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 결과 연출(ResultIntro)에서 쓰는 파티클을 코드로 만든다. 텍스처 없이 ResultShape 셰이더로 도형을 그린다.
/// 연출이 끝나거나 건너뛰면 Clear로 모두 지운다
/// </summary>
public class ResultEffects
{
    enum Shape { Dot, Ring, Star, Paper, Rays, Glow, Wave, Mote, Twinkle, Streak, Ripple }

    const string shaderPath = "ResultIntro/ResultShape";
    const float driftSpeed = 2.5f;

    public static readonly Color ivory = new Color32(255, 252, 244, 255);
    static readonly Color champagne = new Color32(250, 238, 214, 255);
    static readonly Color red = new Color32(235, 77, 88, 255);
    static readonly Color blue = new Color32(77, 132, 240, 255);

    readonly Shader shader = Resources.Load<Shader>(shaderPath);
    readonly List<Object> created = new List<Object>();

    public static Color TeamColor(Team team)
    {
        return team == Team.RedTeam ? red : blue;
    }

    /// <summary>
    /// 한 번 퍼지고 사라지는 고리. 블록과 벽에 가리지 않는다
    /// </summary>
    public void Ring(Vector3 position, Color color, float size, float time, float delay = 0.0f)
    {
        ParticleSystem ps = Create(Shape.Ring, position, true);
        if (ps == null) return;
        ParticleSystem.MainModule main = ps.main;
        main.startDelay = delay;
        main.startLifetime = time;
        main.startSpeed = 0.0f;
        main.startSize = size;
        main.startColor = color;
        SetSize(ps, new Keyframe(0.0f, 0.1f, 0.0f, 3.0f), new Keyframe(1.0f, 1.0f, 0.0f, 0.0f));
        SetFade(ps, 0.4f);
        Emit(ps, 1);
    }

    /// <summary>
    /// 작게 뭉쳤다가 size까지 빠르게 부풀며 터지는 빛. view는 카메라가 보는 방향.
    /// 커질수록 투명해진다. 다 커지면 테두리가 화면 밖에 있으므로 빛 알갱이는 그 안쪽에서 튄다. sparkTime은 알갱이가 남아 있는 시간
    /// </summary>
    public void Burst(Vector3 position, Vector3 view, Color color, float size, float time, float sparkTime, float delay = 0.0f)
    {
        ParticleSystem ps = Create(Shape.Wave, position, true);
        if (ps == null) return;
        ParticleSystem.MainModule main = ps.main;
        main.startDelay = delay;
        main.startLifetime = time;
        main.startSpeed = 0.0f;
        main.startSize = size;
        main.startColor = color;
        // 잠깐 머물다가 점점 빠르게 커진다
        SetSize(ps, new Keyframe(0.0f, 0.02f, 0.0f, 0.8f), new Keyframe(0.4f, 0.17f, 0.15f, 0.15f), new Keyframe(1.0f, 1.0f, 3.0f, 0.0f));
        SetAlpha(ps, new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0.7f, 0.45f),
            new GradientAlphaKey(0.35f, 0.7f), new GradientAlphaKey(0.0f, 1.0f));
        Emit(ps, 1);

        // 테두리가 화면 가장자리를 지날 때 터진다
        float popTime = delay + time * 0.8f;
        // 터지는 순간 얇게 번지는 빛
        ParticleSystem flash = Create(Shape.Glow, position, true);
        main = flash.main;
        main.startDelay = popTime;
        main.startLifetime = 0.15f;
        main.startSpeed = 0.0f;
        main.startSize = size;
        main.startColor = new Color(0.9f, 0.97f, 1.0f, 0.1f);
        SetFade(flash, 0.0f);
        Emit(flash, 1);

        // 넓게 번지는 빛 알갱이, 빠르게 튀는 빛줄기, 드문드문 반짝이는 빛을 섞는다
        Spray(Shape.Mote, position, view, color, 40, size * 0.012f, size * 0.04f, size * 0.12f, size * 0.55f, size * 0.17f, sparkTime, popTime);
        ParticleSystem streaks = Spray(Shape.Mote, position, view, color, 16, size * 0.007f, size * 0.013f, size * 0.5f, size * 1.0f, size * 0.12f, sparkTime * 0.7f, popTime);
        // 빠를 때 길고 느려지면서 짧아진다
        ParticleSystemRenderer renderer = streaks.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.05f;
        renderer.lengthScale = 1.5f;
        Spray(Shape.Twinkle, position, view, color, 8, size * 0.02f, size * 0.04f, size * 0.05f, size * 0.15f, size * 0.17f, sparkTime * 0.8f, popTime);
    }

    // view를 마주 보는 원 안에서 빛이 바깥으로 튀었다가 금방 힘이 빠지며 사라진다
    ParticleSystem Spray(Shape shape, Vector3 position, Vector3 view, Color color, int count, float minSize, float maxSize, float minSpeed, float maxSpeed, float radius, float time, float delay)
    {
        ParticleSystem ps = Create(shape, position, true);
        ps.transform.rotation = Quaternion.LookRotation(view, Mathf.Abs(view.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
        ParticleSystem.MainModule main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(time * 0.5f, time);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));

        ParticleSystem.ShapeModule area = ps.shape;
        area.enabled = true;
        area.shapeType = ParticleSystemShapeType.Circle;
        area.radius = radius;
        area.radiusThickness = 1.0f;

        ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = maxSpeed;
        drag.dampen = 0.0f;
        drag.drag = 5.0f;
        ParticleSystem.NoiseModule sway = ps.noise;
        sway.enabled = true;
        sway.strength = minSpeed * 0.4f;
        sway.frequency = 0.8f;

        SetSize(ps, new Keyframe(0.0f, 0.5f, 0.0f, 5.0f), new Keyframe(0.15f, 1.0f, 0.0f, 0.0f), new Keyframe(1.0f, 0.25f, -0.6f, 0.0f));
        SetAlpha(ps, new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(1.0f, 0.12f), new GradientAlphaKey(0.6f, 0.45f),
            new GradientAlphaKey(0.2f, 0.75f), new GradientAlphaKey(0.0f, 1.0f));
        // 한꺼번에 나오지 않게 네 번으로 나눈다
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)((count + 3) / 4), (short)((count + 3) / 4), 4, 0.025f) });
        ps.Play();
        return ps;
    }

    /// <summary>
    /// 별과 색종이를 direction으로 뿜는다
    /// </summary>
    public void Confetti(Vector3 position, Vector3 direction, Color teamColor, int count, float speed, float size, float delay = 0.0f)
    {
        foreach (Shape shape in new[] { Shape.Star, Shape.Paper })
        {
            ParticleSystem ps = Create(shape, position, false);
            if (ps == null) return;
            ps.transform.rotation = Quaternion.LookRotation(direction);
            ParticleSystem.MainModule main = ps.main;
            main.startDelay = delay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0.0f, Mathf.PI * 2.0f);
            main.gravityModifier = speed * 0.12f;
            main.startColor = RandomColor(ivory, champagne, teamColor, Color.white);

            ParticleSystem.ShapeModule cone = ps.shape;
            cone.enabled = true;
            cone.shapeType = ParticleSystemShapeType.Cone;
            cone.angle = 24.0f;
            cone.radius = 0.05f;

            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-5.0f, 5.0f);

            // 위로 솟은 뒤 천천히 떨어지게 한다
            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = speed;
            drag.dampen = 0.0f;
            drag.drag = 1.2f;

            SetFade(ps, 0.75f);
            Emit(ps, count / 2);
        }
    }

    /// <summary>
    /// 캐릭터 뒤에서 천천히 도는 빛
    /// </summary>
    public void Rays(Vector3 position, Color color, float size, float time, float floorHeight)
    {
        ParticleSystem ps = Create(Shape.Rays, position, false);
        if (ps == null) return;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Floor", floorHeight);
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = time;
        main.startSpeed = 0.0f;
        main.startSize = size;
        main.startColor = color;
        ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = 0.35f;
        SetSize(ps, new Keyframe(0.0f, 0.2f, 0.0f, 8.0f), new Keyframe(0.12f, 1.0f, 0.0f, 0.0f), new Keyframe(1.0f, 1.0f));
        SetFade(ps, 0.9f);
        Emit(ps, 1);
    }

    /// <summary>
    /// 캐릭터 주위에 내리는 비. 카메라에서 먼 쪽부터 뒤, 중간, 앞 세 겹으로 색, 굵기, 속도를 다르게 한다.
    /// 바닥에 닿은 비는 작게 튄다(RainSplash). feet는 캐릭터의 발 위치, toCamera는 카메라를 향하는 수평 방향
    /// </summary>
    public void Rain(Vector3 feet, Vector3 toCamera, float time)
    {
        Vector3 right = Vector3.Cross(toCamera, Vector3.up);
        RainLayer(feet - toCamera * 1.6f + Vector3.up * 2.9f, toCamera, new Vector3(6.4f, 0.6f, 1.2f), time, 90.0f, 1.0f,
            new Color32(104, 132, 134, 64), 0.006f, 0.009f, 2.8f, 3.2f, 0.04f);
        RainLayer(feet - toCamera * 0.5f + Vector3.up * 2.2f, toCamera, new Vector3(4.4f, 0.5f, 0.7f), time, 90.0f, 0.7f,
            new Color32(130, 160, 161, 92), 0.008f, 0.012f, 3.5f, 4.0f, 0.045f);
        // 앞쪽 비는 좌우로 나눠 캐릭터의 얼굴을 가리지 않게 한다
        foreach (float side in new[] { -0.8f, 0.8f })
        {
            RainLayer(feet + toCamera * 0.5f + right * side + Vector3.up * 1.8f, toCamera, new Vector3(0.9f, 0.4f, 0.5f), time, 17.0f, 0.55f,
                new Color32(148, 171, 170, 76), 0.009f, 0.013f, 4.1f, 4.6f, 0.05f);
        }
        RainSplash(feet - toCamera * 0.6f + Vector3.up * 0.02f, toCamera, new Vector3(4.6f, 0.0f, 3.2f), time);
    }

    // 바닥에 떨어진 비. 얇은 물결이 잠깐 번지고, 물결마다 물방울이 튄다. area는 바닥의 가로, 카메라 방향 깊이
    void RainSplash(Vector3 position, Vector3 toCamera, Vector3 area, float time)
    {
        const float firstDropTime = 0.45f;      // 첫 빗줄기가 바닥에 닿을 때까지 걸리는 시간
        ParticleSystem ripple = Create(Shape.Ripple, position, false);
        if (ripple == null) return;
        // 물결의 회전은 따라 나오는 물방울에도 곱해지므로 눕히지 않고 수평으로만 돌린다
        ripple.transform.rotation = Quaternion.LookRotation(toCamera);
        ParticleSystem.MainModule main = ripple.main;
        main.startDelay = firstDropTime;
        main.duration = time - firstDropTime;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.4f);
        main.startSpeed = 0.0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.17f);
        main.startColor = (Color)new Color32(170, 192, 194, 120);
        ParticleSystem.ShapeModule box = ripple.shape;
        box.enabled = true;
        box.shapeType = ParticleSystemShapeType.Box;
        box.scale = area;
        SetSize(ripple, new Keyframe(0.0f, 0.15f, 0.0f, 2.5f), new Keyframe(1.0f, 1.0f, 0.0f, 0.0f));
        SetFade(ripple, 0.2f);
        ripple.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

        ParticleSystem drops = Create(Shape.Dot, position, false);
        drops.transform.SetParent(ripple.transform);
        main = drops.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.011f);
        main.startColor = (Color)new Color32(188, 208, 210, 165);
        main.gravityModifier = 0.8f;
        ParticleSystem.ShapeModule cone = drops.shape;
        cone.enabled = true;
        cone.shapeType = ParticleSystemShapeType.Cone;
        cone.angle = 35.0f;
        cone.rotation = new Vector3(-90.0f, 0.0f, 0.0f);
        cone.radius = 0.008f;
        SetFade(drops, 0.6f);
        ParticleSystem.EmissionModule emission = drops.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 3, 5) });

        ParticleSystem.SubEmittersModule sub = ripple.subEmitters;
        sub.enabled = true;
        sub.AddSubEmitter(drops, ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing);

        emission = ripple.emission;
        emission.rateOverTime = 85.0f;
        ripple.Play();
    }

    // 비 한 겹. area는 비가 생기는 상자(가로, 높이, 카메라 방향 깊이), stretch는 속도에 곱해 줄기의 길이가 되는 값
    void RainLayer(Vector3 position, Vector3 toCamera, Vector3 area, float time, float rate, float lifetime,
        Color color, float minWidth, float maxWidth, float minSpeed, float maxSpeed, float stretch)
    {
        ParticleSystem ps = Create(Shape.Streak, position, false);
        if (ps == null) return;
        ps.transform.rotation = Quaternion.LookRotation(toCamera);
        ParticleSystem.MainModule main = ps.main;
        main.duration = time;
        main.startLifetime = lifetime;
        main.startSpeed = 0.0f;
        main.startSize = new ParticleSystem.MinMaxCurve(minWidth, maxWidth);
        Color faint = color;
        faint.a *= 0.6f;
        main.startColor = new ParticleSystem.MinMaxGradient(faint, color);

        ParticleSystem.ShapeModule box = ps.shape;
        box.enabled = true;
        box.shapeType = ParticleSystemShapeType.Box;
        box.scale = area;

        // 화면 오른쪽으로 조금 기울여 내린다(약 5~8도)
        Vector3 wind = Vector3.Cross(toCamera, Vector3.up) * ((minSpeed + maxSpeed) * 0.5f);
        ParticleSystem.VelocityOverLifetimeModule fall = ps.velocityOverLifetime;
        fall.enabled = true;
        fall.space = ParticleSystemSimulationSpace.World;
        fall.x = new ParticleSystem.MinMaxCurve(wind.x * 0.09f, wind.x * 0.14f);
        fall.y = new ParticleSystem.MinMaxCurve(-maxSpeed, -minSpeed);
        fall.z = new ParticleSystem.MinMaxCurve(wind.z * 0.09f, wind.z * 0.14f);

        // 떨어지는 방향으로 길게 늘인다
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = stretch;
        renderer.lengthScale = 1.0f;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;
        ps.Play();
    }

    /// <summary>
    /// 서서히 켜졌다가 꺼지는 둥근 빛. 블록과 벽에 가리지 않는다
    /// </summary>
    public void Glow(Vector3 position, Color color, float size, float fadeIn, float time, float fadeOut)
    {
        ParticleSystem ps = Create(Shape.Glow, position, true);
        if (ps == null) return;
        // 고리와 별보다 먼저 그린다
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = -1;
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = time;
        main.startSpeed = 0.0f;
        main.startSize = size;
        main.startColor = color;

        SetAlpha(ps, new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(1.0f, fadeIn / time),
            new GradientAlphaKey(1.0f, 1.0f - fadeOut / time), new GradientAlphaKey(0.0f, 1.0f));
        Emit(ps, 1);
    }

    /// <summary>
    /// position 둘레에서 direction으로 천천히 흘러가는 빛 알갱이. 블록과 벽에 가리지 않는다
    /// </summary>
    public void Drift(Vector3 position, Vector3 direction, Color color, int count, float time)
    {
        ParticleSystem ps = Create(Shape.Mote, position, true);
        if (ps == null) return;
        ParticleSystem.MainModule main = ps.main;
        main.duration = time;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
        main.startSpeed = 0.0f;
        main.startSize = new ParticleSystem.MinMaxCurve(2.0f * 0.45f, 0.95f);
        main.startColor = color;

        ParticleSystem.ShapeModule box = ps.shape;
        box.enabled = true;
        box.shapeType = ParticleSystemShapeType.Box;
        box.scale = new Vector3(10.0f, 0.1f, 5.0f);

        ParticleSystem.VelocityOverLifetimeModule flow = ps.velocityOverLifetime;
        flow.enabled = true;
        flow.space = ParticleSystemSimulationSpace.World;
        flow.x = direction.x * driftSpeed;
        flow.y = direction.y * driftSpeed;
        flow.z = direction.z * driftSpeed;

        SetFade(ps, 0.4f);
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = count / time;
        ps.Play();
    }

    public void Clear()
    {
        foreach (Object item in created)
        {
            if (item != null) Object.Destroy(item);
        }
        created.Clear();
    }

    ParticleSystem Create(Shape shape, Vector3 position, bool isOnTop)
    {
        if (shader == null) return null;

        Material material = new Material(shader);
        material.SetFloat("_Shape", (int)shape);
        material.SetFloat("_ZTest", (float)(isOnTop ? UnityEngine.Rendering.CompareFunction.Always : UnityEngine.Rendering.CompareFunction.LessEqual));
        created.Add(material);

        // 꺼진 채로 만들어 설정이 끝나기 전에 재생되지 않게 한다
        GameObject obj = new GameObject("ResultEffect_" + shape);
        obj.SetActive(false);
        obj.transform.position = position;
        created.Add(obj);

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.1f;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.ShapeModule area = ps.shape;
        area.enabled = false;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0.0f;

        ParticleSystemRenderer renderer = obj.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.maxParticleSize = 10.0f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        obj.SetActive(true);
        return ps;
    }

    static void Emit(ParticleSystem ps, int count)
    {
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)count) });
        ps.Play();
    }

    static void SetSize(ParticleSystem ps, params Keyframe[] keys)
    {
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1.0f, new AnimationCurve(keys));
    }

    // 수명의 start 지점부터 흐려진다
    static void SetFade(ParticleSystem ps, float start)
    {
        SetAlpha(ps, new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, start), new GradientAlphaKey(0.0f, 1.0f));
    }

    // 수명에 따른 투명도
    static void SetAlpha(ParticleSystem ps, params GradientAlphaKey[] keys)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(Color.white, 1.0f) }, keys);
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }

    static ParticleSystem.MinMaxGradient RandomColor(params Color[] colors)
    {
        GradientColorKey[] keys = new GradientColorKey[colors.Length];
        for (int i = 0; i < colors.Length; i++) keys[i] = new GradientColorKey(colors[i], (i + 1.0f) / colors.Length);
        Gradient gradient = new Gradient { mode = GradientMode.Fixed };
        gradient.SetKeys(keys, new[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(1.0f, 1.0f) });
        return new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
    }
}
