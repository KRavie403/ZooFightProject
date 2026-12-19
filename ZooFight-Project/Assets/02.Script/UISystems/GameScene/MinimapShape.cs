using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 미니맵 위에 볼록 다각형(플레이어 마커, 시야 범위)을 그리는 UI 그래픽.
/// MinimapViewport가 실행 중에 만들어 붙이고, 꼭짓점은 이 RectTransform의 로컬 좌표로 넘긴다.
/// MaskableGraphic이라 미니맵의 Mask 밖으로 나간 부분은 잘린다.
/// </summary>
public class MinimapShape : MaskableGraphic
{
    const int maxPoints = 8;
    readonly Vector2[] points = new Vector2[maxPoints];
    int pointCount = 0;

    /// <summary>
    /// 다각형 꼭짓점 설정. 볼록 다각형을 순서대로 넘긴다 (첫 꼭짓점 기준 부채꼴로 삼각형을 만든다)
    /// </summary>
    public void SetPoints(Vector2[] src, int count)
    {
        count = Mathf.Clamp(count, 0, maxPoints);

        bool changed = count != pointCount;
        for (int i = 0; i < count; i++)
        {
            if (!changed && (points[i] - src[i]).sqrMagnitude > 0.0001f) changed = true;
            points[i] = src[i];
        }
        pointCount = count;

        // 꼭짓점이 바뀐 프레임에만 메시를 다시 만든다
        if (changed) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (pointCount < 3) return;

        UIVertex v = UIVertex.simpleVert;
        v.color = color;
        for (int i = 0; i < pointCount; i++)
        {
            v.position = points[i];
            vh.AddVert(v);
        }
        for (int i = 1; i < pointCount - 1; i++)
        {
            vh.AddTriangle(0, i, i + 1);
        }
    }
}
