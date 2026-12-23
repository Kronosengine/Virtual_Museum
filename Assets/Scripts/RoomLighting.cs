using System;
using UnityEngine;
using UnityEngine.Rendering;

// Автоматическая настройка физически сбалансированного освещения и отражений (Box-Projected HDR ReflectionProbe)
// для динамически загружаемых .glb комнат в Unity Built-in RP.
//
// Почему без этого комнаты из Blender выглядели тёмными и с выжженными пятнами:
// 1. glTF не экспортирует Blender Area-лампы (люстры, дневной свет из окон, отражённый свет GI).
// 2. Экспортированные KHR_lights_punctual споты/бра приходят с огромной физической мощностью (тысячи кандел)
//    и коротким range=10 м (не достают до пола в 15-метровом зале, но выжигают стены рядом с бра).
// 3. В динамической .glb комнате нет ReflectionProbe -> глянцевый мрамор, гранит, паркет и латунь
//    отражают пустой фон вместо люстр, окон и стен зала.
public static class RoomLighting
{
    private enum Mood { WarmClassic, CoolTech, BrightDaylight, DeepGallery, Neutral }

    private struct MoodPalette
    {
        public Color sky;
        public Color equator;
        public Color ground;
        public Color fillLight;
        public Color windowLight;
        public float fillIntensity;
        public float reflectionIntensity;
    }

    public static void EnsureRenderQuality()
    {
        if (QualitySettings.pixelLightCount < 16)
            QualitySettings.pixelLightCount = 16;
        QualitySettings.realtimeReflectionProbes = true;

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.allowHDR = true;
            if (mainCam.GetComponent<MuseumCameraTone>() == null)
                mainCam.gameObject.AddComponent<MuseumCameraTone>();
        }
    }

    // Вызывается после загрузки модели комнаты и BuildLights.
    // Возвращает созданный ReflectionProbe, чтобы RoomLoader мог перерисовать его после спавна мебели/наград.
    public static ReflectionProbe EnhanceRoom(Transform roomRoot, Transform roomModelRoot, RoomData d, Bounds roomBounds, float floorY)
    {
        if (roomRoot == null || roomModelRoot == null || d == null) return null;

        EnsureRenderQuality();

        bool hasCustomJsonLights = d.lights != null && d.lights.Length > 0;
        Mood mood = DetectMood(d);
        MoodPalette pal = GetPalette(mood);

        // Для .glb-комнат без вручную расставленных JSON-ламп (все 8 корпусов, 5 примеров, новые комнаты)
        // восстанавливаем мягкий рассеянный свет (Trilight GI), нормализуем Blender-лампы и добавляем потолочный/оконный fill.
        if (!hasCustomJsonLights)
        {
            ApplyTrilightAmbient(pal);
            int broadCeilingPoints = NormalizeImportedLights(roomModelRoot, roomBounds, floorY, d);
            AddCeilingAndWindowFill(roomRoot, roomModelRoot, roomBounds, floorY, pal, broadCeilingPoints);
            EnhanceEmissiveMaterials(roomModelRoot);
        }

        EnableProbesOnRenderers(roomModelRoot);

        float reflIntensity = hasCustomJsonLights ? 0.85f : pal.reflectionIntensity;
        ReflectionProbe probe = CreateRoomReflectionProbe(roomRoot, roomBounds, floorY, reflIntensity);
        if (probe != null) probe.RenderProbe();
        return probe;
    }

    public static void EnableProbesOnRenderers(Transform root)
    {
        if (root == null) return;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }
    }

    static Mood DetectMood(RoomData d)
    {
        string key = ((d.roomModel ?? "") + " " + (d.id ?? "") + " " + (d.title ?? "")).ToLowerInvariant();
        if (key.Contains("ifmen") || key.Contains("ифмен") || key.Contains("ivitsh") || key.Contains("ивитш") || key.Contains("витш"))
            return Mood.CoolTech;
        if (key.Contains("navy"))
            return Mood.DeepGallery;
        if (key.Contains("ignist") || key.Contains("игнист") || key.Contains("ipp") || key.Contains("ипп")
            || key.Contains("alabaster") || key.Contains("lavender") || key.Contains("terracotta") || key.Contains("sage") || key.Contains("example"))
            return Mood.BrightDaylight;
        if (key.Contains("iuef") || key.Contains("иуэф") || key.Contains("yin") || key.Contains("uin") || key.Contains("юин")
            || key.Contains("iki") || key.Contains("ики") || key.Contains("iptd") || key.Contains("иптд"))
            return Mood.WarmClassic;
        return Mood.Neutral;
    }

    static MoodPalette GetPalette(Mood m)
    {
        switch (m)
        {
            case Mood.WarmClassic:
                return new MoodPalette
                {
                    sky = new Color(0.76f, 0.71f, 0.62f),
                    equator = new Color(0.58f, 0.52f, 0.44f),
                    ground = new Color(0.38f, 0.34f, 0.28f),
                    fillLight = new Color(1.00f, 0.94f, 0.84f),
                    windowLight = new Color(0.96f, 0.97f, 1.00f),
                    fillIntensity = 0.56f,
                    reflectionIntensity = 1.25f
                };
            case Mood.CoolTech:
                return new MoodPalette
                {
                    sky = new Color(0.74f, 0.80f, 0.88f),
                    equator = new Color(0.54f, 0.59f, 0.66f),
                    ground = new Color(0.34f, 0.38f, 0.44f),
                    fillLight = new Color(0.93f, 0.97f, 1.00f),
                    windowLight = new Color(0.94f, 0.97f, 1.00f),
                    fillIntensity = 0.58f,
                    reflectionIntensity = 1.35f
                };
            case Mood.BrightDaylight:
                return new MoodPalette
                {
                    sky = new Color(0.86f, 0.85f, 0.82f),
                    equator = new Color(0.69f, 0.68f, 0.65f),
                    ground = new Color(0.49f, 0.48f, 0.45f),
                    fillLight = new Color(1.00f, 0.98f, 0.94f),
                    windowLight = new Color(0.96f, 0.98f, 1.00f),
                    fillIntensity = 0.64f,
                    reflectionIntensity = 1.20f
                };
            case Mood.DeepGallery:
                return new MoodPalette
                {
                    sky = new Color(0.66f, 0.69f, 0.76f),
                    equator = new Color(0.47f, 0.50f, 0.56f),
                    ground = new Color(0.32f, 0.34f, 0.40f),
                    fillLight = new Color(0.98f, 0.96f, 0.91f),
                    windowLight = new Color(0.94f, 0.96f, 1.00f),
                    fillIntensity = 0.48f,
                    reflectionIntensity = 1.25f
                };
            default:
                return new MoodPalette
                {
                    sky = new Color(0.78f, 0.77f, 0.75f),
                    equator = new Color(0.60f, 0.59f, 0.57f),
                    ground = new Color(0.40f, 0.39f, 0.38f),
                    fillLight = new Color(1.00f, 0.97f, 0.92f),
                    windowLight = new Color(0.96f, 0.98f, 1.00f),
                    fillIntensity = 0.58f,
                    reflectionIntensity = 1.20f
                };
        }
    }

    static void ApplyTrilightAmbient(MoodPalette pal)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = pal.sky;
        RenderSettings.ambientEquatorColor = pal.equator;
        RenderSettings.ambientGroundColor = pal.ground;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = 1f;
    }

    // Нормализует лампы, пришедшие из Blender (.glb KHR_lights_punctual), чтобы они:
    // - доставали с потолка до пола с учётом реального масштаба комнаты,
    // - не выжигали стены/шкафы пересвеченными пятнами.
    // Возвращает число широких потолочных/оконных Point-ламп, уже присутствующих в модели.
    static int NormalizeImportedLights(Transform roomModelRoot, Bounds roomBounds, float floorY, RoomData d)
    {
        Light[] lights = roomModelRoot.GetComponentsInChildren<Light>(true);
        if (lights.Length == 0) return 0;

        if (d.modelLightScale <= 0f)
        {
            foreach (Light l in lights) UnityEngine.Object.Destroy(l);
            return 0;
        }

        float roomH = Mathf.Max(roomBounds.size.y, 6f);
        float roomSpan = Mathf.Max(roomBounds.size.x, roomBounds.size.z, 12f);
        int broadPoints = 0;

        foreach (Light l in lights)
        {
            if (l == null) continue;
            string ln = l.name.ToLowerInvariant();
            l.shadows = LightShadows.None;

            if (l.type == LightType.Spot)
            {
                // Потолочные трековые споты — мягкие музейные акценты на пол/витрины
                l.intensity = 0.85f;
                l.range = Mathf.Max(roomH * 1.55f, 24f);
                l.spotAngle = Mathf.Clamp(l.spotAngle * 1.45f, 54f, 84f);
                l.renderMode = LightRenderMode.Auto;
            }
            else if (l.type == LightType.Point)
            {
                bool isWallSconce = ln.Contains("бра") || ln.Contains("sconce")
                    || (l.transform.position.y < floorY + roomH * 0.62f && !ln.Contains("окн"));

                if (isWallSconce)
                {
                    // Настенные бра — мягкий тёплый акцент без пережога книжных шкафов и пола
                    l.intensity = 0.42f;
                    l.range = Mathf.Max(roomH * 0.85f, 13f);
                    l.renderMode = LightRenderMode.Auto;
                }
                else
                {
                    // Потолочные / оконные Point-лампы (например в Example_01..05)
                    l.intensity = 0.52f;
                    l.range = Mathf.Max(roomSpan * 0.92f, 34f);
                    l.renderMode = LightRenderMode.ForcePixel;
                    broadPoints++;
                }
            }
            else if (l.type == LightType.Directional)
            {
                l.intensity = Mathf.Clamp(l.intensity * 0.01f, 0.25f, 0.85f);
            }
        }
        return broadPoints;
    }

    // Имитирует мягкие потолочные и оконные Area-светильники Blender Cycles, которых нет в glTF
    static void AddCeilingAndWindowFill(Transform roomRoot, Transform roomModelRoot, Bounds roomBounds, float floorY, MoodPalette pal, int existingBroadPoints)
    {
        float roomW = Mathf.Max(roomBounds.size.x, 8f);
        float roomH = Mathf.Max(roomBounds.size.y, 6f);
        float roomL = Mathf.Max(roomBounds.size.z, 8f);
        float roomSpan = Mathf.Max(roomW, roomL);

        GameObject rig = new GameObject("AutoLightingRig");
        rig.transform.SetParent(roomRoot, false);

        if (existingBroadPoints < 4)
        {
            // 6 мягких потолочных заполняющих источников (2x3) под уровнем люстр/светильников
            float y = floorY + roomH * 0.74f;
            float[] xs = { roomBounds.center.x - roomW * 0.23f, roomBounds.center.x + roomW * 0.23f };
            float[] zs = { roomBounds.center.z - roomL * 0.29f, roomBounds.center.z, roomBounds.center.z + roomL * 0.29f };
            float range = Mathf.Max(roomSpan * 0.90f, 34f);

            int idx = 0;
            foreach (float x in xs)
            {
                foreach (float z in zs)
                {
                    CreateFillPoint(rig.transform, "CeilingFill_" + (++idx), new Vector3(x, y, z), pal.fillLight, pal.fillIntensity, range);
                }
            }
        }

        // Проверяем, есть ли у комнаты панорамные или арочные окна, и добавляем 2 мягких дневных отблеска со стороны окон
        Bounds winBounds = new Bounds();
        bool hasWindows = false;
        foreach (Renderer r in roomModelRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            if (n.Contains("окно") || n.Contains("остекл") || n.Contains("витраж") || n.Contains("панорам") || n.Contains("window") || n.Contains("vista"))
            {
                if (!hasWindows) { winBounds = r.bounds; hasWindows = true; }
                else winBounds.Encapsulate(r.bounds);
            }
        }

        if (hasWindows && existingBroadPoints < 6)
        {
            Vector3 fromWin = roomBounds.center - winBounds.center;
            fromWin.y = 0f;
            Vector3 inward = fromWin.sqrMagnitude > 0.01f ? fromWin.normalized : Vector3.right;
            Vector3 tangent = new Vector3(-inward.z, 0f, inward.x);
            float spread = Mathf.Clamp((Mathf.Abs(tangent.x) > 0.5f ? roomW : roomL) * 0.24f, 3f, 12f);
            float inset = Mathf.Clamp(roomSpan * 0.14f, 2.5f, 6f);
            float winY = floorY + roomH * 0.52f;
            float winRange = Mathf.Max(roomSpan * 0.85f, 32f);

            Vector3 basePos = new Vector3(winBounds.center.x, winY, winBounds.center.z) + inward * inset;
            CreateFillPoint(rig.transform, "WindowFill_1", basePos - tangent * spread, pal.windowLight, 0.45f, winRange);
            CreateFillPoint(rig.transform, "WindowFill_2", basePos + tangent * spread, pal.windowLight, 0.45f, winRange);
        }
    }

    static void CreateFillPoint(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.ForcePixel;
    }

    // Усиливает HDR-эмиссию только на чистых светильниках/окнах/LED-полосах (не трогая экраны и стенды с текстом),
    // чтобы HDR ReflectionProbe захватывал яркие блики светильников для отражений на полу и металле.
    static void EnhanceEmissiveMaterials(Transform roomModelRoot)
    {
        foreach (Renderer r in roomModelRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            if (mats == null) continue;

            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null || !mat.HasProperty("emissiveFactor")) continue;

                Color em = mat.GetColor("emissiveFactor");
                float peak = Mathf.Max(em.r, Mathf.Max(em.g, em.b));
                if (peak < 0.08f) continue;

                string mn = (mat.name ?? "").ToLowerInvariant();
                // Экраны, стенды, панорамы и графику не пересвечиваем, чтобы текст и картинки оставались чёткими
                if (mn.Contains("видеостен") || mn.Contains("oled") || mn.Contains("экран")
                    || mn.Contains("стенд") || mn.Contains("график") || mn.Contains("портал")
                    || mn.Contains("витраж") || mn.Contains("панорам") || mn.Contains("таблич"))
                    continue;

                bool isPureLight = mn.Contains("led") || mn.Contains("подсветк") || mn.Contains("опал")
                    || mn.Contains("люстр") || mn.Contains("плафон") || mn.Contains("ламп")
                    || mn.Contains("светильн") || mn.Contains("дневной свет") || mn.Contains("светлое остекл")
                    || mn.Contains("skylight") || mn.Contains("candle")
                    || (!mat.HasProperty("baseColorTexture") || mat.GetTexture("baseColorTexture") == null);

                if (isPureLight && peak < 2.2f)
                {
                    float mul = 2.2f / peak;
                    mat.SetColor("emissiveFactor", new Color(em.r * mul, em.g * mul, em.b * mul, 1f));
                }
            }
        }
    }

    // Создаёт Box-Projected HDR ReflectionProbe по размерам зала:
    // даёт реалистичные перспективные отражения потолка, окон, люстр и стен на глянцевом полу, стекле и латуни.
    static ReflectionProbe CreateRoomReflectionProbe(Transform roomRoot, Bounds roomBounds, float floorY, float intensity)
    {
        GameObject probeGo = new GameObject("RoomReflectionProbe");
        probeGo.transform.SetParent(roomRoot, false);

        float roomH = Mathf.Max(roomBounds.size.y, 4f);
        float roomSpan = Mathf.Max(roomBounds.size.x, roomBounds.size.z, 12f);

        // Точка захвата — на высоте взгляда/груди в центре зала (так отражения на полу совпадают с перспективой игрока)
        Vector3 capturePos = new Vector3(roomBounds.center.x, floorY + roomH * 0.36f, roomBounds.center.z);
        probeGo.transform.position = capturePos;

        ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.resolution = 256;
        probe.hdr = true;
        probe.boxProjection = true;
        probe.importance = 100;
        probe.intensity = intensity;
        probe.blendDistance = 1.5f;
        probe.size = roomBounds.size + Vector3.one * 2.0f;
        probe.center = roomBounds.center - capturePos;
        probe.nearClipPlane = 0.25f;
        probe.farClipPlane = Mathf.Max(roomSpan * 2.5f, 120f);
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = RenderSettings.ambientSkyColor;
        probe.cullingMask = ~(1 << 5);   // без UI-слоя

        return probe;
    }
}
