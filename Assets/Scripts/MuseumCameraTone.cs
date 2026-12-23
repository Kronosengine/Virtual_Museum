using UnityEngine;

// Лёгкий ACES Filmic Tonemapping + мягкое свечение HDR-ламп для Main Camera.
// Убирает резкие пересветы (жёлтые/белые выжженные пятна) и делает свет и отражения
// в Built-in RP близкими к физическим рендерам Blender Cycles.
// Не затрагивает Canvas и IMGUI (они рисуются поверх OnRenderImage).
[RequireComponent(typeof(Camera))]
public class MuseumCameraTone : MonoBehaviour
{
    public float exposure = 0.94f;
    public float glowStrength = 0.09f;
    public float glowThreshold = 1.40f;

    private Material mat;

    void OnEnable()
    {
        Camera cam = GetComponent<Camera>();
        if (cam != null) cam.allowHDR = true;

        Shader shader = Resources.Load<Shader>("MuseumTonemap");
        if (shader == null) shader = Shader.Find("Hidden/MuseumTonemap");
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
        if (mat == null)
        {
            Graphics.Blit(src, dst);
            return;
        }

        mat.SetFloat("_Exposure", exposure);
        mat.SetFloat("_GlowStrength", glowStrength);
        mat.SetFloat("_GlowThreshold", glowThreshold);
        Graphics.Blit(src, dst, mat);
    }
}
