using UnityEngine;

/// <summary>
/// 맵을 위에서 내려다볼 때 보여 줄 영역 (월드 XZ). 플레이 영역 둘레의 테두리까지 포함한다
/// - 지시자 시점 카메라(CameraMovement)는 화면 가장자리가 이 영역 밖으로 나가지 않게 움직인다
/// - 미니맵(MinimapViewport)은 기본으로 이 영역을 표시한다
/// 기본값: 플레이 영역(x 0~60, z 0~40)과 그 둘레 테두리 벽 한 줄(Map 프리팹 Wall_Side 중심 -1.25, 61.25, 41.25, 폭 2.5)의 바깥 끝. 그 너머(바깥 벽 줄)는 보이지 않게 한다
/// </summary>
public static class MapArea
{
    public static readonly Vector2 Min = new Vector2(-2.5f, -2.5f);
    public static readonly Vector2 Max = new Vector2(62.5f, 42.5f);
}
