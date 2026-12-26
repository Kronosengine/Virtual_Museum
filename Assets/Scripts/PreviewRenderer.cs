using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

// Рисует картинки-превью предметов для каталога: ставит предмет перед скрытой камерой далеко под сценой
// и снимает его в текстуру. Готовые превью хранятся, пока запущена игра.
// Создаётся редактором автоматически, настраивать ничего не нужно.
public class PreviewRenderer : MonoBehaviour
{
    private const int PreviewLayer = 31;   // слой, который видит только камера превью
    private const int Size = 256;

    private readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();
    private readonly HashSet<string> failed = new HashSet<string>();
    private Camera cam;

    void Awake()
    {
        transform.position = new Vector3(0f, -3000f, 0f);   // далеко от комнат

        GameObject camGo = new GameObject("PreviewCamera");
        camGo.transform.SetParent(transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.enabled = false;                                 // снимаем вручную, на экран эта камера не выводится
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.925f, 0.915f, 0.892f, 1f);
        cam.cullingMask = 1 << PreviewLayer;
        cam.fieldOfView = 28f;
        cam.nearClipPlane = 0.02f;

        MakeLight(Quaternion.Euler(45f, -35f, 0f), 1.0f);
        MakeLight(Quaternion.Euler(25f, 145f, 0f), 0.45f);
    }

    void MakeLight(Quaternion rot, float intensity)
    {
        GameObject go = new GameObject("PreviewLight");
        go.transform.SetParent(transform, false);
        go.transform.rotation = rot;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        l.cullingMask = 1 << PreviewLayer;   // светит только на предметы превью
    }

    void OnDestroy()
    {
        foreach (RenderTexture rt in cache.Values)
            if (rt != null) rt.Release();
        cache.Clear();
    }

    public RenderTexture Get(string key)
    {
        RenderTexture rt;
        return cache.TryGetValue(key, out rt) ? rt : null;
    }

    public bool Has(string key)
    {
        return cache.ContainsKey(key) || failed.Contains(key);
    }

    // Простая фигура или готовая мебель
    public void RenderShape(string key, string shape, Vector3 scale, Color color)
    {
        if (Has(key)) return;

        GameObject go = null;
        try
        {
            string shLow = (shape ?? "").ToLowerInvariant();
            if (shLow == "tv_screen")
            {
                go = TVScreenController.BuildProceduralShell("PreviewTV");
            }
            else if (shLow == "easel")
            {
                go = GalleryPropController.BuildProceduralEasel("PreviewEasel");
            }
            else if (ProceduralShapes.IsProcedural(shape))
            {
                go = ProceduralShapes.Build(shape, color, false);
            }
            else
            {
                go = GameObject.CreatePrimitive(ShapeToPrimitive(shape));
                go.GetComponent<Renderer>().material.color = color;
            }

            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = scale;
            Finish(key, go);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Превью фигуры '" + shape + "': " + e.Message);
            failed.Add(key);
            if (go != null) Destroy(go);
        }
    }

    // Модель .glb из папки Models/Items
    public async Task RenderModel(string key, string modelRel)
    {
        if (Has(key)) return;

        GltfImport gltf = null;
        GameObject go = null;
        bool ok = false;
        try
        {
            gltf = await ModelStore.LoadGltf(modelRel);
            ok = gltf != null;
            if (ok)
            {
                go = new GameObject("PreviewModel");
                go.transform.SetParent(transform, false);
                ok = await gltf.InstantiateMainSceneAsync(go.transform);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Превью модели '" + modelRel + "': " + e.Message);
            ok = false;
        }

        if (!ok || go == null || this == null)
        {
            failed.Add(key);
            if (go != null) Destroy(go);
            if (gltf != null) gltf.Dispose();
            return;
        }

        // Для превью серверного бильярдного стола добавляем шары в пирамиде прямо на сукно
        string lowModel = (modelRel ?? "").ToLowerInvariant();
        if (lowModel.Contains("billiard") && lowModel.Contains("table"))
        {
            Vector2[] positions = BilliardModels.GetInitialRackPositions();
            for (int i = 0; i < 16; i++)
            {
                GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sp.transform.SetParent(go.transform, false);
                sp.transform.localPosition = new Vector3(positions[i].x, BilliardModels.ClothY + BilliardModels.BallRadius, positions[i].y);
                sp.transform.localScale = Vector3.one * (BilliardModels.BallRadius * 2f);
                sp.GetComponent<Renderer>().sharedMaterial = BilliardModels.GetBallMaterial(i);
            }
        }

        Finish(key, go);
        await Task.Yield();     // дать кадру закончиться, потом освобождать данные модели
        gltf.Dispose();
    }

    void Finish(string key, GameObject go)
    {
        // Всё лишнее убираем: коллайдеры (чтобы не мешали лучу), камеры и лампы из модели
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
        foreach (Camera c in go.GetComponentsInChildren<Camera>()) DestroyImmediate(c);
        foreach (Light l in go.GetComponentsInChildren<Light>()) DestroyImmediate(l);
        SetLayer(go.transform);

        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0)
        {
            failed.Add(key);
            Destroy(go);
            return;
        }

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        // Камера смотрит на предмет чуть сверху и сбоку, предмет целиком помещается в кадр
        float radius = Mathf.Max(b.extents.magnitude, 0.05f);
        float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
        Vector3 dir = new Vector3(1f, 0.7f, -1.3f).normalized;
        cam.transform.position = b.center + dir * dist;
        cam.transform.LookAt(b.center);
        cam.farClipPlane = dist + radius * 3f;

        RenderTexture rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.filterMode = FilterMode.Bilinear;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;

        cache[key] = rt;
        Destroy(go);
    }

    static void SetLayer(Transform t)
    {
        t.gameObject.layer = PreviewLayer;
        foreach (Transform child in t) SetLayer(child);
    }

    static PrimitiveType ShapeToPrimitive(string shape)
    {
        switch ((shape ?? "").ToLower())
        {
            case "sphere": return PrimitiveType.Sphere;
            case "cylinder": return PrimitiveType.Cylinder;
            case "capsule": return PrimitiveType.Capsule;
            default: return PrimitiveType.Cube;
        }
    }
}
