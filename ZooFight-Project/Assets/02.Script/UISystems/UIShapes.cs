using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 그림 파일 없이 UI에 쓰는 흰색 둥근 사각형을 만든다. 색은 Image의 color로 정한다
/// </summary>
public static class UIShapes
{
    const int textureScale = 2;     // 화면이 커도 모서리가 거칠지 않게 두 배 크기로 그린다

    static readonly Dictionary<int, Sprite> roundedSprites = new Dictionary<int, Sprite>();

    /// <summary>
    /// 모서리 반지름이 radius인 둥근 사각형을 image에 넣는다. 크기를 바꿔도 모서리는 그대로다
    /// </summary>
    public static void SetRounded(Image image, int radius, Color color)
    {
        image.sprite = GetRounded(radius);
        image.type = Image.Type.Sliced;
        image.color = color;
    }

    static Sprite GetRounded(int radius)
    {
        if (roundedSprites.TryGetValue(radius, out Sprite sprite) && sprite != null) return sprite;

        int border = radius * textureScale;
        int size = border * 2 + 2;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 모서리 원의 중심에서 떨어진 거리로 가장자리를 부드럽게 한다
                float dx = Mathf.Max(border - (x + 0.5f), x + 0.5f - (size - border), 0.0f);
                float dy = Mathf.Max(border - (y + 0.5f), y + 0.5f - (size - border), 0.0f);
                float alpha = Mathf.Clamp01(border - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255.0f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100.0f * textureScale, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        roundedSprites[radius] = sprite;
        return sprite;
    }
}
