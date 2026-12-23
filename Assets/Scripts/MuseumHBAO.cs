using UnityEngine;

// Реальный экранный HBAO (Horizon-Based Ambient Occlusion) для Built-in RP Deferred Shading.
// Выполняется через [ImageEffectOpaque] сразу после непрозрачного освещения (до прозрачного стекла)
// с использованием _CameraDepthTexture и мировых нормалей _CameraGBufferTexture2 + двустороннего размытия по глубине.
[RequireComponent(typeof(Camera))]
[ImageEffectOpaque]
public class MuseumHBAO : MonoBehaviour
{
    [Range(0.2f, 4.0f)] public float radius = 1.65f;
    [Range(0.0f, 3.0f)] public float intensity = 1.45f;
    [Range(0.05f, 0.45f)] public float bias = 0.16f;
    [Range(16f, 64f)] public float maxRadiusPixels = 44f;
    [Range(1.0f, 20.0f)] public float blurSharpness = 6.5f;
    public Color aoTint = new Color(0.08f, 0.07f, 0.065f, 1f);
    public bool halfResolution = true;

    private Camera cam;
    private Material mat;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
            cam.depthTextureMode |= DepthTextureMode.Depth;

        Shader shader = Resources.Load<Shader>("MuseumHBAO");
        if (shader == null) shader = Shader.Find("Hidden/MuseumHBAO");
        if (shader != null && shader.isSupported)
        {
            mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
    }

    void OnDisable()
    {
        if (mat != null)
        {
            Destroy(mat);
            mat = null;
        }
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null || cam == null || intensity <= 0.001f)
        {
            Graphics.Blit(src, dst);
            return;
        }

        if ((cam.depthTextureMode & DepthTextureMode.Depth) == 0)
            cam.depthTextureMode |= DepthTextureMode.Depth;

        int w = halfResolution ? Mathf.Max(2, src.width / 2) : src.width;
        int h = halfResolution ? Mathf.Max(2, src.height / 2) : src.height;

        float tanHalfFovY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float tanHalfFovX = tanHalfFovY * cam.aspect;
        float projScale = h / (2f * Mathf.Max(tanHalfFovY, 0.001f));

        mat.SetVector("_UVToView", new Vector4(tanHalfFovX * 2f, tanHalfFovY * 2f, -tanHalfFovX, -tanHalfFovY));
        mat.SetVector("_AOTexelSize", new Vector4(1f / w, 1f / h, w, h));
        mat.SetVector("_CamRight", cam.transform.right);
        mat.SetVector("_CamUp", cam.transform.up);
        mat.SetVector("_CamForward", cam.transform.forward);

        mat.SetFloat("_Radius", radius);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_Bias", bias);
        mat.SetFloat("_MaxRadiusPixels", halfResolution ? maxRadiusPixels * 0.55f : maxRadiusPixels);
        mat.SetFloat("_ProjScale", projScale);
        mat.SetFloat("_BlurSharpness", blurSharpness);
        mat.SetFloat("_UseGBuffer", cam.actualRenderingPath == RenderingPath.DeferredShading ? 1f : 0f);
        mat.SetColor("_AOTint", aoTint);

        RenderTextureFormat aoFmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
            ? RenderTextureFormat.RGHalf
            : RenderTextureFormat.ARGBHalf;

        RenderTexture aoRaw = RenderTexture.GetTemporary(w, h, 0, aoFmt);
        RenderTexture aoBlurH = RenderTexture.GetTemporary(w, h, 0, aoFmt);
        RenderTexture aoBlurV = RenderTexture.GetTemporary(w, h, 0, aoFmt);
        aoRaw.filterMode = FilterMode.Bilinear;
        aoBlurH.filterMode = FilterMode.Bilinear;
        aoBlurV.filterMode = FilterMode.Bilinear;

        // Pass 0: Расчёт HBAO (R = AO, G = EyeDepth)
        Graphics.Blit(src, aoRaw, mat, 0);

        // Pass 1 (H) + Pass 1 (V): Двустороннее размытие с сохранением краёв по глубине
        mat.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f));
        Graphics.Blit(aoRaw, aoBlurH, mat, 1);

        mat.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f));
        Graphics.Blit(aoBlurH, aoBlurV, mat, 1);

        // Pass 2: Композит мягкого HBAO на сцену до рендера прозрачного стекла
        mat.SetTexture("_AOTex", aoBlurV);
        Graphics.Blit(src, dst, mat, 2);

        RenderTexture.ReleaseTemporary(aoRaw);
        RenderTexture.ReleaseTemporary(aoBlurH);
        RenderTexture.ReleaseTemporary(aoBlurV);
    }
}
