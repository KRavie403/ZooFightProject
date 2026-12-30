using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 포물선 경로 설정하는 클래스
/// 
/// </summary>


public class Route_Arc : Route , IRoute  
{
    public Route_Arc() : base()
    {

    }

    
    RouteTypes IRoute.Type { get => myRouteType; }

    Component IRoute.Comp => this as Component;

    protected override void Awake()
    {
        base.Awake();

    }
    protected override void Start()
    {
        base.Start();
    }
    protected override void Update()
    {
        base.Update();
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
    }

    IEnumerator RouteCoroutine = null;

    protected override void RouteStart(Transform Target, Vector3 Dir, float Speed,float Dist, UnityAction e = null)
    {
        base.RouteStart(Target, Dir,Dist ,Speed);

        RouteCoroutine = RouteMaker2(Target, Dir, Speed,Dist,e);
        if (RouteCoroutine != null)
        {
            StartCoroutine(RouteCoroutine);
        }
        //e?.Invoke();
    }


    void IRoute.RouteStart(Transform Target, Vector3 Dir, float Speed,float Dist, UnityAction e = null)
    {

        RouteStart(Target, Dir, Speed, Dist, e);
    }

    public IEnumerator RouteMaker(Vector3 Value, Transform Target, PlayerController player, float4 Rinfo, UnityAction e = null)
    {
        // 변수 초기화
        float duringTime = 0;

        //DrawRoute(Value,Target,player);

        // 기본벡터 정의
        Vector3 startPos = player.transform.position;
        Vector3 dir = Value - startPos;

        //startPos.y = dir.y = startHeight;
        startPos.y = dir.y = Rinfo.x;

        Vector3 dirUp = Vector3.up;

        float dist = dir.magnitude;
        float VelX = dist / (Mathf.Cos(Mathf.Deg2Rad * Rinfo.w) * Rinfo.z);
        float VelY = dist / Mathf.Sin(Mathf.Deg2Rad * Rinfo.w);

        float downForce = (VelY * 2) / Rinfo.z;

        float distX = 0.0f;
        float distY = 0.0f;

        Vector3 dirN = Vector3.Normalize(dir);

        while (Target.position.y < Rinfo.y)
        {
            duringTime += Time.deltaTime;

            VelY -= Time.deltaTime * downForce;

            distX += VelX * Time.deltaTime;
            distY += VelY * Time.deltaTime;
            Target.position = startPos + dirN * distX + dirUp * distY;

            yield return null;
        }
    }

    /// <summary>
    /// 던진 물건이 지나는 위치. rate가 0이면 start, PI이면 던진 높이로 돌아와 착지한다 (ThrowPreview도 같은 식으로 그린다)
    /// </summary>
    public static Vector3 GetPoint(Vector3 start, Vector3 dir, float dist, float rate)
    {
        return start + dir * (dist * rate) + Vector3.up * (dist * Mathf.Sin(rate));
    }

    /// <summary>
    /// 중력에 끌려 떨어지는 포물선. 높이와 거리는 GetPoint와 같고, rate가 PI를 넘으면 던진 높이 아래로 계속 떨어진다
    /// </summary>
    public static Vector3 GetFallPoint(Vector3 start, Vector3 dir, float dist, float rate)
    {
        float t = rate / Mathf.PI;
        return start + dir * (dist * rate) + Vector3.up * (dist * 4.0f * t * (1.0f - t));
    }

    public IEnumerator RouteMaker2(Transform Target,Vector3 Dir,float Speed,float Dist, UnityAction e = null)
    {
        float duringTime = 0;

        Debug.Log($"{Target.name} move {Dir} ,Speed {Speed}");
        // 플레이어의 전방벡터를 가져옴
        Vector3 dir = Vector3.Normalize(Dir);
        Vector3 StartPos = Target.position;
        Vector3 pos = Vector3.zero;

        float WholeTime = Dist / Speed;

        // 종료 판정은 던질 때마다 새로 시작한다 (Route_Arc 하나를 모든 던지기가 함께 쓰므로 필드 isEnd를 쓰면 첫 던지기 뒤로는 바로 끝난다)
        bool isRouteEnd = false;
        Items item = Target.GetComponent<Items>();
        Vector3 lastPos = StartPos;
        
        while (!isRouteEnd)
        {
            duringTime += Time.deltaTime;

            float rate = duringTime / WholeTime;
            pos = item != null ? item.GetThrowPoint(StartPos, dir, Dist, rate) : GetPoint(StartPos, dir, Dist, rate);

            // 벽이나 블록에 닿으면 거기서 멈춘다
            if (item != null && item.TryStopThrow(lastPos, pos, out Vector3 stopPos))
            {
                Target.position = stopPos;
                break;
            }
            lastPos = pos;
            Target.position = pos;

            // 지면보다 낮아지면 멈추게하기
            if(rate >= (item != null ? item.ThrowEndRate : Mathf.PI))
            {
                isRouteEnd = true;
            }

            yield return null;  
        }

        e?.Invoke();
    }


}
