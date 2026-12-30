using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 결과 화면이 나오기 전의 짧은 연출. GameSceneManager.ShowResultBase가 붙여서 시작한다.
/// 이긴 팀의 탈출구 → 내 캐릭터의 승패 모션과 WIN/LOSE 그림 → 순위 패널 순서로 보여 준다.
/// 이 클라이언트의 화면만 바꾸며 메시지를 보내지 않는다. 게임 시간도 건드리지 않는다
/// - 이긴 쪽은 고리, 색종이, 빛과 함께 글자가 튀어나오고, 진 쪽은 글자가 떨어지고 화면이 어두워지며 비가 내린다(ResultEffects)
/// - 화면 가장자리에 승패 색(승리 상아색, 패배 하늘색, 무승부 금색)의 연기가 일렁이고, 순위 패널이 나온 뒤에도 남는다
/// - 연출이 시작되면 타이머, 프로필, 미니맵을 숨긴다
/// - 무승부는 카메라를 옮기지 않고 그림과 패널만 보여 준다
/// - 지시자는 캐릭터가 없으므로 지시자 카메라를 탈출구 위로 옮긴 채 그림과 패널을 보여 준다
/// </summary>
public class ResultIntro : MonoBehaviour
{
    const float goalTime = 1.8f;        // 탈출구를 비추는 시간
    const float motionTime = 4.7f;      // 내 캐릭터의 모션과 그림을 보여 주는 시간. 패배 모션(4.7초)이 한 번 끝날 때까지다
    const float drawTime = 2.5f;        // 무승부와 지시자 화면에서 그림만 보여 주는 시간
    const float titleWinTime = 0.4f;
    const float titleLoseTime = 0.5f;
    const float titleLoseDrop = 900.0f;     // 진 쪽의 글자가 떨어지기 시작하는 높이
    const float titleCloseUpScale = 1.5f;   // 내 캐릭터와 함께 보일 때의 글자 크기. 패널이 나올 때 제 크기로 돌아간다
    // 지시자 화면에서는 가릴 캐릭터가 없으므로 승패 그림을 가운데에 크게 보여 준다
    static readonly Vector2 titleCenter = new Vector2(0.0f, 20.0f);
    const float titleCenterScale = 2.0f;
    const float hudFadeTime = 0.2f;
    const float panelSlideTime = 0.4f;
    const float panelSlideDistance = 900.0f;
    const float commanderPanTime = 0.6f;

    // 카메라 흔들림과 시야각. 시야각을 좁혀 캐릭터에게 다가간다
    const float shakeTime = 0.18f;
    const float winMotionView = 50.0f;
    const float loseMotionView = 55.0f;

    // 내 캐릭터를 비추는 거리와 높이
    const float motionDistance = 1.5f;
    const float motionMinDistance = 0.8f;
    const float motionHeight = 0.75f;
    const float lookHeight = 0.6f;
    const float motionCameraRadius = 0.1f;
    // 빛이 오는 쪽부터 차례로 옆으로 돌려 가며 블록에 막히지 않은 쪽을 찾는다
    static readonly float[] motionAngles = { 0.0f, 30.0f, -30.0f, 60.0f, -60.0f, 90.0f, -90.0f, 135.0f, -135.0f, 180.0f };
    // 캐릭터가 카메라를 정면에서 조금 비껴 보게 하는 각도
    const float motionBodyAngle = 15.0f;

    GameObject blur;
    RectTransform title;
    RectTransform panel;
    Vector2 panelPosition;
    Vector2 titlePosition;
    ResultEffects effects;
    // 진 쪽의 조명: 해와 주변 빛을 어둡고 푸르게 낮추고 캐릭터에게만 스포트라이트를 비춘다.
    // 장면이 바뀌면 원래 조명으로 돌아가므로 되돌리지 않는다
    static readonly Color loseSunColor = new Color(0.45f, 0.58f, 1.0f);
    static readonly Color loseSpotColor = new Color(1.0f, 0.93f, 0.8f);
    const float loseSunIntensity = 0.3f;
    const float loseAmbientRate = 0.35f;
    const float loseFloorIntensity = 9.0f;
    const float loseBodyIntensity = 0.8f;   // 캐릭터 셰이더는 빛을 세게 받아 바닥과 같은 세기면 하얗게 날아간다
    const float loseSpotAngle = 34.0f;
    const float loseLightTime = 0.35f;

    static readonly Color loseRingColor = new Color(0.42f, 0.78f, 1.0f);
    const float loseBurstSize = 26.0f;     // 다 커졌을 때 테두리가 화면을 완전히 벗어나는 크기

    // 지시자 화면: 맵의 밝기는 그대로 두고 이긴 팀의 탈출구에 빛을 얹는다
    static readonly Color goalWinGlow = new Color(1.0f, 0.99f, 0.96f, 0.5f);
    static readonly Color goalWinRays = new Color(1.0f, 0.99f, 0.96f, 0.35f);
    static readonly Color goalLoseGlow = new Color(0.36f, 0.72f, 1.0f, 0.55f);    // 주황 바닥과 섞여 보라색이 되지 않게 하늘색에 가깝게 둔다
    static readonly Color goalDriftColor = new Color(0.78f, 0.92f, 1.0f, 0.9f);
    // 탈출구가 화면 맨 끝에 걸리지 않게 카메라가 맵 밖으로 더 나가는 거리
    const float goalViewMargin = 3.0f;
    Image shade;            // 진 쪽 화면을 어둡게 덮는 그림. 연출 동안만 있다
    static readonly Color shadeColor = new Color(0.05f, 0.09f, 0.22f, 0.15f);
    // 화면 가장자리의 연기. 승패가 정해진 순간에 가장 짙고, 캐릭터를 비출 때부터 옅어진 채로 결과 화면이 끝날 때까지 남는다
    Image smoke;
    const string smokeShaderPath = "ResultIntro/EdgeSmoke";
    static readonly Color smokeWinColor = new Color(1.0f, 0.99f, 0.96f);
    static readonly Color smokeLoseColor = new Color(0.42f, 0.78f, 1.0f);
    static readonly Color smokeDrawColor = new Color(1.0f, 0.73f, 0.26f);
    const float smokePeakAlpha = 0.8f;
    const float smokeRestAlpha = 0.6f;
    const float smokeLoseRestAlpha = 0.35f;     // 어두운 화면에서는 연기가 더 짙어 보인다
    const float smokeInTime = 0.25f;
    const float smokeCalmTime = 1.3f;
    float smokeAlpha = 0.0f;
    readonly List<CanvasGroup> hud = new List<CanvasGroup>();
    // 결과 화면에서 숨기는 HUD (결과 창과 같은 캔버스의 자식 이름)
    static readonly string[] hudNames = { "GameTimer", "CharacterStat", "MinimapUI" };
    bool isMyWin = false;
    bool isMyLose = false;      // 내 팀을 알 수 없으면 둘 다 false
    bool isCommander = false;
    bool isPlaying = false;
    bool hasPlayed = false;

    /// <summary>
    /// 연출을 시작한다. 결과 창(resultObject)은 켜진 상태여야 한다
    /// </summary>
    public void Play(GameObject resultObject, GameObject resultBlur)
    {
        // 결과 화면이 다시 불려도 연출은 한 번만 한다
        if (hasPlayed) return;
        hasPlayed = true;

        blur = resultBlur;
        title = FindChild(resultObject, "ResultTextImg");
        panel = FindChild(resultObject, "Result");
        if (title == null || panel == null)
        {
            // 결과 창의 구성이 바뀌었으면 연출 없이 바로 보여 준다
            blur.SetActive(true);
            return;
        }

        panelPosition = panel.anchoredPosition;
        titlePosition = title.anchoredPosition;
        effects = new ResultEffects();
        FindHud(resultObject.transform.parent);
        blur.SetActive(false);
        title.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        isPlaying = true;
        StartCoroutine(PlaySequence());
    }

    /// <summary>
    /// 연출 중이면 순위 패널까지 바로 보여 주고 true를 반환한다
    /// </summary>
    public bool Skip()
    {
        if (!isPlaying) return false;
        StopAllCoroutines();
        Finish();
        return true;
    }

    static RectTransform FindChild(GameObject root, string childName)
    {
        Transform child = root.transform.Find(childName);
        return child as RectTransform;
    }

    private void OnDestroy()
    {
        effects?.Clear();
        if (smoke != null) Destroy(smoke.material);
    }

    void FindHud(Transform canvas)
    {
        foreach (string hudName in hudNames)
        {
            Transform item = canvas != null ? canvas.Find(hudName) : null;
            if (item == null) continue;
            if (!item.TryGetComponent(out CanvasGroup group)) group = item.gameObject.AddComponent<CanvasGroup>();
            hud.Add(group);
        }
    }

    void SetHudAlpha(float alpha)
    {
        foreach (CanvasGroup group in hud)
        {
            if (group != null) group.alpha = alpha;
        }
    }

    IEnumerator FadeHud()
    {
        for (float t = 0.0f; t < hudFadeTime; t += Time.unscaledDeltaTime)
        {
            SetHudAlpha(1.0f - t / hudFadeTime);
            yield return null;
        }
        SetHudAlpha(0.0f);
    }

    IEnumerator PlaySequence()
    {
        Team winner = Gamemanager.Inst.VictoryTeam;
        PlayerController player = Gamemanager.Inst.currentPlayer;
        bool hasWinner = winner == Team.RedTeam || winner == Team.BlueTeam;
        Team myTeam = GetMyTeam(player);
        isMyWin = hasWinner && myTeam == winner;
        isMyLose = hasWinner && myTeam != Team.NotSetting && myTeam != winner;
        isCommander = player == null;
        StartCoroutine(FadeHud());
        CreateSmoke(hasWinner == false ? smokeDrawColor : isMyLose ? smokeLoseColor : smokeWinColor);
        StartCoroutine(PlaySmoke());

        if (!hasWinner)
        {
            yield return ShowTitle(drawTime, null, false);
        }
        else if (player != null && player.TargetCamera != null && player.TargetCamera.myCam != null)
        {
            // 화면을 그리는 카메라를 그대로 옮겨 쓴다. 테두리 이펙트 카메라가 여기에 쌓여 있다
            player.TargetCamera.CameraChange = true;
            CameraCollision collision = player.TargetCamera.GetComponent<CameraCollision>();
            if (collision != null) collision.enabled = false;
            Camera cam = player.TargetCamera.myCam;

            if (TryGetGoalPoint(winner, out Vector3 goal))
            {
                PlayGoalEffect(goal, winner, 1.0f, new Vector3(0.0f, -4.0f, -4.2f * GetInwardSign(goal)), 0.68f);
                yield return ShowGoal(cam.transform, goal);
            }
            effects.Clear();
            PlaceMotionCamera(cam.transform, player.transform, collision != null ? collision.obstacleMask : player.TargetCamera.crashMask);
            // 승패가 정해질 때 시작한 모션은 탈출구를 비추는 동안 거의 끝나므로 내 화면에서 처음부터 다시 보여 준다
            if (isMyWin)
            {
                player.WinAction();
                PlayWinEffect(cam.transform, player.transform, winner);
            }
            else if (isMyLose)
            {
                player.LoseAction();
                StartDark(cam.transform, player.transform);
            }
            yield return ShowTitle(motionTime, cam, isMyLose);
        }
        else
        {
            if (TryGetGoalPoint(winner, out Vector3 goal))
            {
                PlayGoalEffect(goal, winner, 2.5f, Vector3.down, 1.4f);
                float lightTime = goalTime + drawTime + panelSlideTime;
                effects.Glow(goal, isMyLose ? goalLoseGlow : goalWinGlow, 14.0f, commanderPanTime, lightTime, panelSlideTime);
                // 빛살은 벽 위로 띄워 가리지 않게 한다
                if (isMyWin) effects.Rays(goal + Vector3.up * 8.0f, goalWinRays, 26.0f, lightTime, goal.y);
                // 지시자 화면의 아래쪽은 월드의 -z다
                if (isMyLose) effects.Drift(goal, Vector3.back, goalDriftColor, 14, lightTime);
                yield return PanCommanderCamera(goal);
            }
            yield return ShowTitle(drawTime, null, isMyLose);
        }

        blur.SetActive(true);
        panel.gameObject.SetActive(true);
        Vector2 fromPosition = title.anchoredPosition;
        Vector3 fromScale = title.localScale;
        for (float t = 0.0f; t < panelSlideTime; t += Time.unscaledDeltaTime)
        {
            float rate = t / panelSlideTime;
            float left = 1.0f - rate;
            panel.anchoredPosition = panelPosition + Vector2.down * (panelSlideDistance * left * left * left);
            title.anchoredPosition = Vector2.Lerp(titlePosition, fromPosition, left * left);
            title.localScale = Vector3.Lerp(Vector3.one, fromScale, left * left);
            SetShadeAlpha(left);
            yield return null;
        }
        Finish();
    }

    void Finish()
    {
        isPlaying = false;
        effects.Clear();
        if (shade != null) Destroy(shade.gameObject);
        // 건너뛰면 연기가 옅어지는 중에 멈추므로 남을 짙기로 맞춘다
        SetSmokeAlpha(SmokeRestAlpha);
        SetHudAlpha(0.0f);
        blur.SetActive(true);
        title.gameObject.SetActive(true);
        title.localScale = Vector3.one;
        title.anchoredPosition = titlePosition;
        panel.gameObject.SetActive(true);
        panel.anchoredPosition = panelPosition;
    }

    static Team GetMyTeam(PlayerController player)
    {
        if (player != null) return player.myTeam;
        // 지시자는 캐릭터가 없어 매치 정보에서 팀을 찾는다
        BackEndMatchManager match = BackEndMatchManager.GetInstance();
        if (match == null || match.AmICommander() == false) return Team.NotSetting;
        return match.ConvertTeamNumberToEnum(match.GetTeamInfo(match.GetMySessionId()));
    }

    // 탈출구에서 퍼지는 고리. 우리 팀이 이겼으면 상아색이고 별과 색종이도 솟는다. scale은 멀리서 보는 지시자 화면을 위한 배율
    void PlayGoalEffect(Vector3 goal, Team winner, float scale, Vector3 view, float sparkTime)
    {
        Color teamColor = ResultEffects.TeamColor(winner);
        Vector3 center = goal + Vector3.up * 0.5f;
        if (isMyLose)
        {
            // 진 쪽은 하늘색 빛이 화면 밖까지 부풀며 터진다
            effects.Burst(center, view, loseRingColor, loseBurstSize * scale, 0.65f, sparkTime, 0.1f);
            return;
        }
        // 내 팀을 알 수 없으면 이긴 팀의 색을 쓴다
        effects.Ring(center, isMyWin ? ResultEffects.ivory : teamColor, 5.0f * scale, 0.6f, 0.1f);
        if (isMyWin == false) return;
        effects.Confetti(center, Vector3.up, teamColor, 40, 6.0f * scale, 0.3f * scale, 0.1f);
    }

    // 진 쪽: 비가 내리고 주변이 어두워진다
    void StartDark(Transform cam, Transform player)
    {
        Vector3 body = player.position + Vector3.up * lookHeight;
        Vector3 toCamera = Vector3.ProjectOnPlane(cam.position - body, Vector3.up).normalized;
        effects.Rain(player.position, toCamera, motionTime);
        CreateShade();
        LightLoser(cam, player, body);
    }

    // 이긴 쪽: 캐릭터 뒤의 빛과 좌우에서 솟는 별과 색종이
    void PlayWinEffect(Transform cam, Transform player, Team winner)
    {
        Vector3 body = player.position + Vector3.up * lookHeight;
        Color teamColor = ResultEffects.TeamColor(winner);
        Vector3 right = cam.right;
        Vector3 behind = body - (cam.position - body).normalized * 0.5f;
        effects.Rays(behind, new Color(1.0f, 0.99f, 0.96f, 0.45f), 2.8f, motionTime + panelSlideTime, body.y - lookHeight);
        foreach (float delay in new[] { 0.1f, 1.3f, 2.5f })
        {
            effects.Confetti(behind + right * 0.9f + Vector3.down * 0.4f, Vector3.up * 2.0f - right * 0.5f, teamColor, 20, 2.6f, 0.08f, delay);
            effects.Confetti(behind - right * 0.9f + Vector3.down * 0.4f, Vector3.up * 2.0f + right * 0.5f, teamColor, 20, 2.6f, 0.08f, delay);
        }
    }

    // 진 쪽: 바닥은 머리 위에서, 캐릭터는 얼굴이 그늘지지 않게 카메라 쪽 앞에서 비춘다
    void LightLoser(Transform cam, Transform player, Vector3 body)
    {
        Vector3 toCamera = cam.position - body;
        toCamera.y = 0.0f;
        toCamera.Normalize();
        int bodyMask = 0;
        foreach (Renderer item in player.GetComponentsInChildren<Renderer>()) bodyMask |= 1 << item.gameObject.layer;
        Light floorSpot = CreateSpot(body + Vector3.up * 2.6f + toCamera * 1.1f, body, loseSpotColor, loseSpotAngle, ~bodyMask);
        Light bodySpot = CreateSpot(body + toCamera * 1.6f + Vector3.up * 0.9f, body, loseSpotColor, loseSpotAngle, bodyMask);
        StartCoroutine(DimLight(loseSunColor, loseSunIntensity, loseAmbientRate, loseLightTime,
            (floorSpot, loseFloorIntensity), (bodySpot, loseBodyIntensity)));
    }

    // 해와 주변 빛을 time 동안 낮추고, 다 어두워지면 spots를 켠다
    IEnumerator DimLight(Color toColor, float toIntensity, float ambientRate, float time, params (Light light, float intensity)[] spots)
    {
        Light sun = null;
        foreach (Light item in FindObjectsOfType<Light>())
        {
            if (item.type == LightType.Directional) sun = item;
        }

        Color sunColor = sun != null ? sun.color : Color.white;
        float sunIntensity = sun != null ? sun.intensity : 0.0f;
        Color sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor;
        for (float t = 0.0f; t <= 1.0f; t = Mathf.Min(t + Time.unscaledDeltaTime / time, 1.0f))
        {
            if (sun != null)
            {
                sun.color = Color.Lerp(sunColor, toColor, t);
                sun.intensity = Mathf.Lerp(sunIntensity, toIntensity, t);
            }
            float ambient = Mathf.Lerp(1.0f, ambientRate, t);
            RenderSettings.ambientSkyColor = sky * ambient;
            RenderSettings.ambientEquatorColor = equator * ambient;
            RenderSettings.ambientGroundColor = ground * ambient;
            if (t >= 1.0f) break;
            yield return null;
        }
        foreach ((Light light, float intensity) in spots) light.intensity = intensity;
    }

    Light CreateSpot(Vector3 position, Vector3 target, Color color, float angle, int mask)
    {
        GameObject obj = new GameObject("ResultSpotLight");
        obj.transform.SetParent(transform);
        obj.transform.position = position;
        obj.transform.LookAt(target);
        Light spot = obj.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = color;
        spot.range = Vector3.Distance(position, target) * 2.0f;
        spot.spotAngle = angle;
        spot.innerSpotAngle = angle * 0.75f;
        spot.renderMode = LightRenderMode.ForcePixel;
        spot.cullingMask = mask;
        spot.intensity = 0.0f;
        return spot;
    }

    void CreateSmoke(Color color)
    {
        Shader shader = Resources.Load<Shader>(smokeShaderPath);
        if (shader == null) return;
        smoke = CreateFullImage("ResultSmoke");
        smoke.material = new Material(shader);
        smoke.color = new Color(color.r, color.g, color.b, 0.0f);
    }

    float SmokeRestAlpha => isMyLose ? smokeLoseRestAlpha : smokeRestAlpha;

    IEnumerator PlaySmoke()
    {
        float restAlpha = SmokeRestAlpha;
        for (float t = 0.0f; t < smokeInTime; t += Time.unscaledDeltaTime)
        {
            smokeAlpha = smokePeakAlpha * t / smokeInTime;
            SetSmokeAlpha(smokeAlpha);
            yield return null;
        }
        for (float t = 0.0f; t < smokeCalmTime; t += Time.unscaledDeltaTime)
        {
            smokeAlpha = Mathf.Lerp(smokePeakAlpha, restAlpha, t / smokeCalmTime);
            SetSmokeAlpha(smokeAlpha);
            yield return null;
        }
        smokeAlpha = restAlpha;
        SetSmokeAlpha(smokeAlpha);
    }

    void SetSmokeAlpha(float alpha)
    {
        if (smoke != null) smoke.color = new Color(smoke.color.r, smoke.color.g, smoke.color.b, alpha);
    }

    void CreateShade()
    {
        shade = CreateFullImage("ResultShade");
        SetShadeAlpha(0.0f);
    }

    // 화면을 덮는 그림을 결과 창의 맨 뒤에 깔아 글자보다 뒤에 보이게 한다
    Image CreateFullImage(string objectName)
    {
        GameObject obj = new GameObject(objectName, typeof(RectTransform));
        obj.transform.SetParent(title.parent, false);
        obj.transform.SetAsFirstSibling();
        RectTransform rect = (RectTransform)obj.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        Image image = obj.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    void SetShadeAlpha(float rate)
    {
        if (shade != null) shade.color = new Color(shadeColor.r, shadeColor.g, shadeColor.b, shadeColor.a * rate);
    }

    // 승패 그림을 보여 주고 duration이 지날 때까지 기다린다. isDrop이면 위에서 떨어뜨리고, 아니면 튀어나오게 한다.
    // cam이 있으면 시야각을 좁혀 캐릭터에게 다가간다
    IEnumerator ShowTitle(float duration, Camera cam, bool isDrop)
    {
        float fromView = cam != null ? cam.fieldOfView : 0.0f;
        Vector3 camPosition = cam != null ? cam.transform.position : Vector3.zero;
        // 진 쪽의 글자가 바닥에 닿는 순간 화면이 흔들린다
        float shakeStart = isDrop ? titleLoseTime * dropHitRate : 0.1f;

        Vector2 position = isCommander ? titleCenter : titlePosition;
        float size = isCommander ? titleCenterScale : titleCloseUpScale;

        title.gameObject.SetActive(true);
        for (float t = 0.0f; t < duration; t += Time.unscaledDeltaTime)
        {
            if (isDrop)
            {
                float rate = Mathf.Clamp01(t / titleLoseTime);
                title.anchoredPosition = position + Vector2.up * (titleLoseDrop * DropHeight(rate));
                title.localScale = Vector3.one * size;
            }
            else
            {
                title.anchoredPosition = position;
                title.localScale = Vector3.one * (size * Mathf.LerpUnclamped(0.4f, 1.0f, EaseOutBack(Mathf.Clamp01(t / titleWinTime))));
            }

            if (cam != null)
            {
                float rate = t / duration;
                SetShadeAlpha(Mathf.Clamp01(t / titleLoseTime));
                cam.fieldOfView = Mathf.Lerp(isDrop ? loseMotionView : winMotionView, fromView, (1.0f - rate) * (1.0f - rate) * (1.0f - rate));
                cam.transform.position = camPosition + ShakeOffset(cam.transform, t - shakeStart, 0.025f);
            }
            yield return null;
        }
        if (cam != null) cam.transform.position = camPosition;
    }

    // 떨어지는 그림이 처음 닿는 시점 (떨어지는 시간에 대한 비율)
    const float dropHitRate = 0.55f;

    // 떨어져서 한 번 작게 튀는 높이. 1에서 시작해 0으로 끝난다
    static float DropHeight(float rate)
    {
        if (rate < dropHitRate)
        {
            float fall = rate / dropHitRate;
            return 1.0f - fall * fall;
        }
        float bounce = (rate - dropHitRate) / (1.0f - dropHitRate);
        return 0.08f * 4.0f * bounce * (1.0f - bounce);
    }

    // 목표를 조금 지나쳤다가 돌아온다
    static float EaseOutBack(float rate)
    {
        float x = rate - 1.0f;
        return 1.0f + 3.2f * x * x * x + 2.2f * x * x;
    }

    // time(흔들림이 시작된 뒤 지난 시간)에 따라 줄어드는 흔들림
    static Vector3 ShakeOffset(Transform cam, float time, float size)
    {
        if (time < 0.0f || time > shakeTime) return Vector3.zero;
        float power = size * (1.0f - time / shakeTime);
        return cam.up * (Mathf.Sin(time * 90.0f) * power) + cam.right * (Mathf.Cos(time * 70.0f) * power * 0.6f);
    }

    // 이긴 팀의 탈출구. 팀 블록은 위치 수신이 늦어 아직 도착하지 않았을 수 있으므로 쓰지 않는다
    static bool TryGetGoalPoint(Team winner, out Vector3 point)
    {
        if (VictoryDecision.TryGetGoalBounds(winner, out Bounds bounds))
        {
            point = bounds.center;
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    // 맵 안쪽 위에서 탈출구를 내려다보며 천천히 다가간다
    // 탈출구에서 맵 안쪽으로 가는 z 방향
    static float GetInwardSign(Vector3 goal)
    {
        return (MapArea.Min.y + MapArea.Max.y) * 0.5f > goal.z ? 1.0f : -1.0f;
    }

    IEnumerator ShowGoal(Transform cam, Vector3 goal)
    {
        // 탈출구는 맵의 긴 변에 있으므로 그 변의 안쪽(z 방향)에서 본다
        Vector3 inward = Vector3.forward * GetInwardSign(goal);
        Vector3 from = goal + inward * 7.5f + Vector3.up * 6.5f;
        Vector3 to = goal + inward * 4.2f + Vector3.up * 4.0f;

        for (float t = 0.0f; t < goalTime; t += Time.unscaledDeltaTime)
        {
            float left = 1.0f - t / goalTime;
            cam.position = Vector3.Lerp(to, from, left * left * left);
            cam.LookAt(goal + Vector3.up * 0.5f);
            cam.position += ShakeOffset(cam, t - 0.1f, 0.12f);
            yield return null;
        }
    }

    // 내 캐릭터를 앞에서 비춘다. 얼굴이 그늘지지 않게 빛이 오는 쪽에 카메라를 두고, 캐릭터가 카메라를 보게 돌린다
    // 카메라는 캐릭터의 자식이라 캐릭터를 먼저 돌리고 한 번만 놓으면 함께 움직인다
    static void PlaceMotionCamera(Transform cam, Transform player, LayerMask obstacleMask)
    {
        Vector3 look = player.position + Vector3.up * lookHeight;
        Vector3 front = GetLightSide(player.forward);

        Vector3 bestDir = front;
        float bestDistance = 0.0f;
        foreach (float angle in motionAngles)
        {
            Vector3 offset = Quaternion.Euler(0.0f, angle, 0.0f) * front * motionDistance + Vector3.up * (motionHeight - lookHeight);
            float distance = GetClearDistance(look, offset, player, obstacleMask);
            if (distance > bestDistance + 0.05f)
            {
                bestDistance = distance;
                bestDir = offset.normalized;
            }
        }

        if (bestDistance < motionMinDistance)
        {
            // 사방이 막혀 있으면 앞쪽 위에서 내려다본다
            bestDir = (front + Vector3.up * 2.0f).normalized;
            bestDistance = motionDistance;
        }

        Vector3 flat = new Vector3(bestDir.x, 0.0f, bestDir.z);
        player.rotation = Quaternion.LookRotation(flat) * Quaternion.Euler(0.0f, motionBodyAngle, 0.0f);
        cam.position = look + bestDir * bestDistance;
        cam.LookAt(look);
    }

    // 빛이 오는 쪽의 수평 방향. 방향광이 없거나 바로 위에서 비추면 fallback
    static Vector3 GetLightSide(Vector3 fallback)
    {
        foreach (Light sun in FindObjectsOfType<Light>())
        {
            if (sun.type != LightType.Directional) continue;
            Vector3 side = new Vector3(-sun.transform.forward.x, 0.0f, -sun.transform.forward.z);
            if (side.sqrMagnitude > 0.01f) return side.normalized;
        }
        return fallback;
    }

    // from에서 offset만큼 가는 동안 막히지 않는 거리. 캐릭터 자신과 손에 든 아이템은 무시한다
    static float GetClearDistance(Vector3 from, Vector3 offset, Transform self, LayerMask obstacleMask)
    {
        float clear = offset.magnitude;
        foreach (RaycastHit hit in Physics.SphereCastAll(from, motionCameraRadius, offset.normalized, clear, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.transform.IsChildOf(self)) clear = Mathf.Min(clear, hit.distance);
        }
        return clear;
    }

    // 지시자 카메라(위에서 내려다보는 화면)를 탈출구가 보이는 곳으로 옮긴다
    static IEnumerator PanCommanderCamera(Vector3 goal)
    {
        Camera cam = null;
        foreach (CameraMovement movement in FindObjectsOfType<CameraMovement>())
        {
            // 텍스처에 그리는 카메라는 화면 카메라가 아니다
            if (movement.TryGetComponent(out Camera found) && found.isActiveAndEnabled && found.targetTexture == null) cam = found;
        }
        if (cam == null) yield break;

        Vector3 from = cam.transform.position;
        Vector2 half = new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize);
        Vector3 to = new Vector3(ClampInside(goal.x, MapArea.Min.x + half.x, MapArea.Max.x - half.x), from.y,
            ClampInside(goal.z, MapArea.Min.y + half.y - goalViewMargin, MapArea.Max.y - half.y + goalViewMargin));

        for (float t = 0.0f; t < commanderPanTime; t += Time.unscaledDeltaTime)
        {
            cam.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0.0f, 1.0f, t / commanderPanTime));
            yield return null;
        }
        cam.transform.position = to;
        yield return new WaitForSecondsRealtime(goalTime - commanderPanTime);
    }

    // 화면이 맵보다 넓으면 가운데에 둔다
    static float ClampInside(float value, float min, float max)
    {
        return min > max ? (min + max) * 0.5f : Mathf.Clamp(value, min, max);
    }
}
