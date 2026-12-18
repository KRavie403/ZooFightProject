using UnityEngine;

public class ScreenEffectScaler : MonoBehaviour
{
    [Header("Canvas")]
    [SerializeField] private RectTransform canvasRect;

    [Header("Particle Systems")]
    [SerializeField] private ParticleSystem particleSystem1;
    [SerializeField] private ParticleSystem particleSystem2;
    [SerializeField] private ParticleSystem particleSystem3;

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    private Vector2 lastSize;

    private void Start()
    {
        UpdateParticleSize();
    }

    private void LateUpdate()
    {
        if (canvasRect == null)
            return;

        Vector2 size = canvasRect.rect.size;

        if (size == lastSize)
            return;

        UpdateParticleSize();
    }

    private void UpdateParticleSize()
    {
        if (canvasRect == null)
            return;

        Vector2 size = canvasRect.rect.size;

        float scaleX = size.x / ReferenceWidth;
        float scaleY = size.y / ReferenceHeight;

        // 화면을 꽉 채우면서 가로세로 비율 유지
        float scale = Mathf.Max(scaleX, scaleY);

        UpdateParticle(particleSystem1, scale);
        UpdateParticle(particleSystem2, scale);
        UpdateParticle(particleSystem3, scale);

        lastSize = size;
    }

    private void UpdateParticle(ParticleSystem particleSystem, float scale)
    {
        if (particleSystem == null)
            return;

        var main = particleSystem.main;

        main.startSize3D = true;
        main.startSizeX = 1150f * scale;
        main.startSizeY = 642.8f * scale;
        main.startSizeZ = 500f;
    }
}
