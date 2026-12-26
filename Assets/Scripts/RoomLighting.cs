using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

// Восстанавливает точное освещение из исходных .blend-сцен (AREA/SPOT/POINT-лампы + HDR-эмиссия),
// добавляет мягкие реальные тени от мебели/колонн/экспонатов, чинит потолок и свет Главного холла,
// и запекает Box-Projected 512 HDR ReflectionProbe в режиме Deferred Shading.
public static class RoomLighting
{
    [Serializable]
    private class PresetLight
    {
        public string name;
        public string type;
        public float energy;
        public float[] color;
        public float[] pos;
        public float[] dir;
        public float spotDeg;
        public float size;
        public float sizeY;
    }

    [Serializable]
    private class PresetEmissive
    {
        public string name;
        public float strength;
        public float[] color;
    }

    [Serializable]
    private class RoomPreset
    {
        public float[] sky;
        public float[] equator;
        public float[] ground;
        public float exposure = 0.90f;
        public float reflectionIntensity = 1.35f;
        public List<PresetLight> lights;
        public List<PresetEmissive> emissives;
    }

    private static Dictionary<string, RoomPreset> presets;
    private static bool presetsLoaded;

    public static void EnsureRenderQuality()
    {
        if (QualitySettings.pixelLightCount < 16)
            QualitySettings.pixelLightCount = 16;
        QualitySettings.realtimeReflectionProbes = true;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = 120f;

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.allowHDR = true;
            mainCam.renderingPath = RenderingPath.DeferredShading;
            mainCam.depthTextureMode |= DepthTextureMode.Depth;
            if (mainCam.GetComponent<MuseumHBAO>() == null)
                mainCam.gameObject.AddComponent<MuseumHBAO>();
            if (mainCam.GetComponent<MuseumCameraTone>() == null)
                mainCam.gameObject.AddComponent<MuseumCameraTone>();
        }

        DisableSceneDirectionalLights();
    }

    // В HallScene.unity по умолчанию включён уличный Directional Light (Солнце с тенями strength=1),
    // который резал все закрытые музейные залы жёсткими диагональными тенями от крыши/стен/листвы
    // и давал паразитный пересвет. В помещении музея он должен быть выключен.
    public static void DisableSceneDirectionalLights()
    {
        foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>())
        {
            if (l == null || l.type != LightType.Directional || !l.enabled) continue;
            // Не отключаем свет скрытых камер PreviewRenderer (слой 31), ExhibitViewer3D (слой 30) и серверных BL_ SUN ламп
            if (l.cullingMask == (1 << 31) || l.cullingMask == (1 << 30)) continue;
            if (l.name != null && l.name.StartsWith("BL_", StringComparison.Ordinal)) continue;
            l.enabled = false;
        }
    }

    public static void ResetEnvironment()
    {
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.customReflectionTexture = null;
    }

    public static ReflectionProbe EnhanceRoom(Transform roomRoot, Transform roomModelRoot, RoomData d, Bounds roomBounds, float floorY)
    {
        if (roomRoot == null || roomModelRoot == null || d == null) return null;

        EnsureRenderQuality();
        EnsurePresetsLoaded();

        bool hasCustomJsonLights = d.lights != null && d.lights.Length > 0;
        float roomScale = Mathf.Max(0.1f, Mathf.Abs(roomModelRoot.lossyScale.x));

        string presetKey = null;
        RoomPreset preset = hasCustomJsonLights ? null : FindPreset(d, out presetKey);

        float reflectionIntensity = 1.0f;
        float exposure = 0.94f;

        if (!hasCustomJsonLights)
        {
            if (preset != null)
            {
                ApplyTrilight(ToColor(preset.sky, new Color(0.45f, 0.42f, 0.36f)),
                              ToColor(preset.equator, new Color(0.30f, 0.27f, 0.23f)),
                              ToColor(preset.ground, new Color(0.16f, 0.14f, 0.12f)));
                int spawned = SpawnBlenderLightRig(roomModelRoot, preset, roomScale, out bool hasSun);
                ApplyPresetEmissives(roomModelRoot, preset);
                if (!hasSun)
                {
                    AddSoftShadowKeyLights(roomRoot, roomModelRoot, roomBounds, floorY,
                        ToColor(preset.sky, Color.white), 1.05f, 0.64f);
                }
                reflectionIntensity = preset.reflectionIntensity > 0.1f ? preset.reflectionIntensity : 1.35f;
                exposure = Mathf.Clamp((preset.exposure > 0.1f ? preset.exposure : 0.90f) + 0.08f, 0.85f, 1.08f);
                Debug.Log($"[RoomLighting] Пресет '{presetKey}' (с сервера): {spawned} ламп из .blend{(hasSun ? " (с SUN)" : " + 2 теневых источника")} + HBAO (scale={roomScale:0.##}, Deferred).");
            }
            else
            {
                ApplyTrilight(new Color(0.50f, 0.49f, 0.47f), new Color(0.35f, 0.34f, 0.33f), new Color(0.20f, 0.19f, 0.18f));
                NormalizeFallbackLights(roomModelRoot, roomBounds, floorY, roomScale, d);
                AddFallbackCeilingFill(roomRoot, roomBounds, floorY, roomScale);
                BoostGenericEmissives(roomModelRoot);
                AddSoftShadowKeyLights(roomRoot, roomModelRoot, roomBounds, floorY, Color.white, 1.00f, 0.62f);
                reflectionIntensity = 1.25f;
                exposure = 0.98f;
                Debug.Log($"[RoomLighting] Автосвет для модели '{d.roomModel}' + 2 теневых источника + HBAO.");
            }
        }
        else
        {
            // Главный холл (hall.json): убираем резкую серую тень на верхнем фризе и потолке
            // (она была из-за того, что 4 спота на y=11.76 светили строго вниз, а выше y=11.76 был холодный тёмный ambient)
            // и добавляем мягкие тени от кафедр, колонн и расставляемой мебели.
            EnhanceMainHallLighting(roomRoot, roomModelRoot, roomBounds, floorY);
            reflectionIntensity = 1.05f;
            exposure = 1.02f;
        }

        if (d.outdoorSun && !HasBlenderSun(roomRoot))
            SpawnOutdoorSun(roomRoot);

        ApplyPerRoomLightOverrides(roomRoot, d);

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            MuseumCameraTone tone = mainCam.GetComponent<MuseumCameraTone>();
            if (tone != null) tone.exposure = exposure;

            MuseumHBAO hbao = mainCam.GetComponent<MuseumHBAO>();
            if (hbao != null)
            {
                // Масштабируем радиус HBAO под высоту зала (около 1.5-2.0 м для 14-18 м музейных залов)
                hbao.radius = Mathf.Clamp(roomBounds.size.y * 0.115f, 0.85f, 2.2f);
                hbao.intensity = hasCustomJsonLights ? 1.35f : 1.48f;
            }
        }

        ConfigureRoomRenderers(roomModelRoot);
        ReflectionProbe probe = CreateRoomReflectionProbe(roomRoot, roomBounds, floorY, reflectionIntensity);
        return probe;
    }

    public static void BakeProbeAndBind(ReflectionProbe probe)
    {
        if (probe == null) return;
        probe.RenderProbe();
        if (probe.texture != null)
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = probe.texture;
        }
    }

    public static void EnableProbesOnRenderers(Transform root, bool enableShadows = true)
    {
        if (root == null) return;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            if (enableShadows)
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }
    }

    // Включает отражения и тени на мебели/колоннах/стенах комнаты, отключая отбрасывание теней
    // только у самих плафонов люстр и потолочных светильников (чтобы они не рисовали «паутину» на полу и потолке).
    static void ConfigureRoomRenderers(Transform roomModelRoot)
    {
        if (roomModelRoot == null) return;
        foreach (Renderer r in roomModelRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            r.receiveShadows = true;

            string n = r.name.ToLowerInvariant();
            bool skipShadowCast = n.Contains("люстр") || n.Contains("chandelier") || n.Contains("плафон")
                || n.Contains("лампа") || n.Contains("lamp") || n.Contains("светильн") || n.Contains("подвес")
                || n.Contains("led") || n.Contains("шина") || n.Contains("спот") || n.Contains("бра")
                || n.Contains("фонарь") || n.Contains("candle") || n.Contains("skylight") || n.Contains("окно")
                || n.Contains("window") || n.Contains("win_") || n.Contains("_surface")
                || n.Contains("остекл") || n.Contains("витраж") || n.Contains("панорам")
                || n.Contains("плющ") || n.Contains("ivy") || n.Contains("гирлянд") || n.Contains("лоза");

            r.shadowCastingMode = skipShadowCast ? ShadowCastingMode.Off : ShadowCastingMode.On;
        }
    }

    // ---------- улучшение света Главного холла (убирает серую «тень» наверху + добавляет тени на пол) ----------

    static void EnhanceMainHallLighting(Transform roomRoot, Transform roomModelRoot, Bounds roomBounds, float floorY)
    {
        // Тёплый дворцовый Trilight ambient вместо холодного сине-серого дефолта сцены —
        // убирает голубовато-серый оттенок с белого фриза, карниза и кессонного потолка.
        ApplyTrilight(
            new Color(0.58f, 0.54f, 0.47f),
            new Color(0.42f, 0.37f, 0.31f),
            new Color(0.24f, 0.20f, 0.16f));

        // 4 спота из hall.json на y=11.76 с углом 179° строго вниз создавали резкую тёмную полосу-отсечку
        // прямо под карнизом и оставляли весь верхний фриз и потолок в тени.
        // Переводим их в мягкий круговой Point-свет благородного тёплого оттенка, а лампы в люстрах (y=13.98)
        // раскрываем шире, чтобы они мягко подсвечивали люстры, верхний фриз и кессонный потолок.
        foreach (Light l in roomRoot.GetComponentsInChildren<Light>(true))
        {
            if (l == null) continue;
            if (l.type == LightType.Spot)
            {
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.95f, 0.85f);
                l.intensity = 0.56f;
                l.range = 42f;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
            }
            else if (l.type == LightType.Point)
            {
                l.color = new Color(1.0f, 0.93f, 0.78f);
                l.intensity = 0.88f;
                l.range = 24f;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
            }
        }

        GameObject hallRig = new GameObject("MainHallCeilingAndShadowRig");
        hallRig.transform.SetParent(roomRoot, false);

        float roomH = Mathf.Max(roomBounds.size.y, 14f);

        // Мягкий верхний свет от центрального стеклянного светового фонаря на потолке
        GameObject sky = new GameObject("HallSkylightFill");
        sky.transform.SetParent(hallRig.transform, false);
        sky.transform.position = new Vector3(roomBounds.center.x, floorY + roomH * 0.84f, roomBounds.center.z);
        Light skyL = sky.AddComponent<Light>();
        skyL.type = LightType.Point;
        skyL.color = new Color(1.0f, 0.98f, 0.93f);
        skyL.intensity = 0.85f;
        skyL.range = 44f;
        skyL.shadows = LightShadows.None;
        skyL.renderMode = LightRenderMode.ForcePixel;

        // 2 ключевых верхних источника с мягкими реальными тенями (ниже люстр, выше кафедр и мебели) —
        // кафедры, колонны и расставленные предметы отбрасывают мягкие тени на паркет без полосы на стенах!
        float shadowY = floorY + roomH * 0.58f;
        float[] zSh = { -14f, 14f };
        for (int i = 0; i < zSh.Length; i++)
        {
            GameObject sh = new GameObject("HallShadowKey_" + i);
            sh.transform.SetParent(hallRig.transform, false);
            sh.transform.position = new Vector3(roomBounds.center.x, shadowY, roomBounds.center.z + zSh[i]);
            sh.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = sh.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 132f;
            l.color = new Color(1.0f, 0.96f, 0.86f);
            l.intensity = 1.05f;
            l.range = 50f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.68f;
            l.shadowBias = 0.02f;
            l.shadowNormalBias = 0.15f;
            l.shadowNearPlane = 0.4f;
            l.shadowResolution = LightShadowResolution.VeryHigh;
            l.renderMode = LightRenderMode.ForcePixel;
        }
    }

    // ---------- 2 мягких ключевых источника с реальными тенями для всех выставочных залов ----------

    static void AddSoftShadowKeyLights(Transform roomRoot, Transform roomModelRoot, Bounds roomBounds, float floorY, Color tint, float intensity, float shadowStrength)
    {
        float roomW = Mathf.Max(roomBounds.size.x, 8f);
        float roomH = Mathf.Max(roomBounds.size.y, 6f);
        float roomL = Mathf.Max(roomBounds.size.z, 8f);
        float roomSpan = Mathf.Max(roomW, roomL);

        // Определяем сторону окон, чтобы тени мягко ложились ОТ окон вглубь зала (как в Blender Cycles)
        Vector3 windowOffset = Vector3.zero;
        Bounds winBounds = new Bounds();
        bool hasWin = false;
        foreach (Renderer r in roomModelRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            string n = r.name.ToLowerInvariant();
            if (n.Contains("окно") || n.Contains("остекл") || n.Contains("витраж") || n.Contains("панорам") || n.Contains("window"))
            {
                if (!hasWin) { winBounds = r.bounds; hasWin = true; }
                else winBounds.Encapsulate(r.bounds);
            }
        }
        if (hasWin)
        {
            Vector3 toWin = winBounds.center - roomBounds.center;
            toWin.y = 0f;
            if (toWin.sqrMagnitude > 0.1f)
                windowOffset = toWin.normalized * (Mathf.Min(roomW, roomL) * 0.14f);
        }

        // Высота чуть ниже люстр/подвесов, но значительно выше столов, кубков, растений и игрока ->
        // идеальные мягкие тени под всей мебелью и экспонатами без теневых артефактов от люстр!
        float keyY = floorY + roomH * 0.62f;
        float[] zOffsets = { -roomL * 0.22f, roomL * 0.22f };

        Color keyCol = Color.Lerp(Color.white, tint, 0.28f);

        GameObject rig = new GameObject("SoftShadowKeyRig");
        rig.transform.SetParent(roomRoot, false);

        for (int i = 0; i < zOffsets.Length; i++)
        {
            Vector3 pos = new Vector3(roomBounds.center.x, keyY, roomBounds.center.z + zOffsets[i]) + windowOffset;
            Vector3 target = new Vector3(roomBounds.center.x, floorY, roomBounds.center.z + zOffsets[i]) - windowOffset * 0.45f;
            Vector3 dir = (target - pos).normalized;

            GameObject go = new GameObject("RoomShadowKey_" + i);
            go.transform.SetParent(rig.transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.forward);

            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 140f;
            l.color = keyCol;
            l.intensity = intensity;
            l.range = Mathf.Max(roomSpan * 1.05f, 36f);
            l.shadows = LightShadows.Soft;
            l.shadowStrength = shadowStrength;
            l.shadowBias = 0.02f;
            l.shadowNormalBias = 0.15f;
            l.shadowNearPlane = 0.4f;
            l.shadowResolution = LightShadowResolution.VeryHigh;
            l.renderMode = LightRenderMode.ForcePixel;
        }
    }

    // ---------- загрузка пресетов с сервера (GET /getLightingPresets), кэш + офлайн-резерв ----------

    public static async Task<bool> SyncPresetsFromServerAsync()
    {
        try
        {
            Dictionary<string, RoomPreset> fetched =
                await GetResponse.GetServerResponse<Dictionary<string, RoomPreset>>("getLightingPresets");
            if (fetched != null && fetched.Count > 0)
            {
                presets = new Dictionary<string, RoomPreset>(fetched, StringComparer.OrdinalIgnoreCase);
                presetsLoaded = true;
                try
                {
                    ContentStore.WriteText("lighting_presets.json", JsonConvert.SerializeObject(presets));
                }
                catch (Exception) { }
                Debug.Log($"[RoomLighting] Загружено пресетов освещения с сервера: {presets.Count}");
                return true;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RoomLighting] Не удалось скачать пресеты освещения с сервера: " + e.Message);
        }

        EnsurePresetsLoaded();
        return presets != null && presets.Count > 0;
    }

    static void EnsurePresetsLoaded()
    {
        if (presetsLoaded && presets != null && presets.Count > 0) return;
        presetsLoaded = true;

        // 1. Локальный кэш серверных пресетов (Content/lighting_presets.json)
        try
        {
            string cached = ContentStore.ReadText("lighting_presets.json");
            if (!string.IsNullOrEmpty(cached))
            {
                var parsed = JsonConvert.DeserializeObject<Dictionary<string, RoomPreset>>(cached.TrimStart('\uFEFF'));
                if (parsed != null && parsed.Count > 0)
                {
                    presets = new Dictionary<string, RoomPreset>(parsed, StringComparer.OrdinalIgnoreCase);
                    return;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RoomLighting] Ошибка чтения кэша lighting_presets.json: " + e.Message);
        }

        // 2. Офлайн-резерв из Resources (если первый запуск без сервера)
        try
        {
            TextAsset asset = Resources.Load<TextAsset>("RoomLightingPresets");
            if (asset != null && !string.IsNullOrEmpty(asset.text))
            {
                var parsed = JsonConvert.DeserializeObject<Dictionary<string, RoomPreset>>(asset.text.TrimStart('\uFEFF'));
                if (parsed != null)
                    presets = new Dictionary<string, RoomPreset>(parsed, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RoomLighting] Не удалось прочитать RoomLightingPresets.json: " + e.Message);
        }

        if (presets == null) presets = new Dictionary<string, RoomPreset>(StringComparer.OrdinalIgnoreCase);
    }

    static RoomPreset FindPreset(RoomData d, out string matchedKey)
    {
        matchedKey = null;
        if (presets == null || presets.Count == 0 || d == null) return null;

        string modelFile = string.IsNullOrEmpty(d.roomModel)
            ? ""
            : Path.GetFileNameWithoutExtension(d.roomModel.Replace('\\', '/')).ToLowerInvariant();
        string combined = (modelFile + " " + (d.id ?? "") + " " + (d.title ?? "")).ToLowerInvariant();

        if (!string.IsNullOrEmpty(modelFile) && presets.TryGetValue(modelFile, out RoomPreset exact))
        {
            matchedKey = modelFile;
            return exact;
        }

        if (!string.IsNullOrEmpty(d.id) && presets.TryGetValue(d.id, out RoomPreset byId))
        {
            matchedKey = d.id;
            return byId;
        }

        string[] order =
        {
            "example_01_alabaster", "example_02_lavender", "example_03_terracotta", "example_04_sage", "example_05_navy",
            "iuef", "ifmen", "yin", "iki", "ivitsh", "ipp", "iptd", "ignist"
        };

        foreach (string k in order)
        {
            if (!presets.ContainsKey(k)) continue;
            if (MatchesRoomKey(combined, k))
            {
                matchedKey = k;
                return presets[k];
            }
        }
        return null;
    }

    static bool MatchesRoomKey(string text, string key)
    {
        if (text.Contains(key)) return true;
        switch (key)
        {
            case "iuef": return text.Contains("иуэф");
            case "ifmen": return text.Contains("ифмен");
            case "yin": return text.Contains("uin") || text.Contains("юин");
            case "iki": return text.Contains("ики");
            case "ivitsh": return text.Contains("ивитш") || text.Contains("витш");
            case "ipp": return text.Contains("ипп");
            case "iptd": return text.Contains("иптд");
            case "ignist": return text.Contains("игнист");
            case "example_01_alabaster": return text.Contains("alabaster");
            case "example_02_lavender": return text.Contains("lavender");
            case "example_03_terracotta": return text.Contains("terracotta");
            case "example_04_sage": return text.Contains("sage");
            case "example_05_navy": return text.Contains("navy");
            default: return false;
        }
    }

    // ---------- Trilight Ambient + SH-обновление ----------

    static void ApplyTrilight(Color sky, Color equator, Color ground)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = equator;
        RenderSettings.ambientGroundColor = ground;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = 1f;
        DynamicGI.UpdateEnvironment();
    }

    // ---------- сбалансированное воссоздание светового рига из .blend (без пересвета) ----------

    static int SpawnBlenderLightRig(Transform roomModelRoot, RoomPreset preset, float roomScale, out bool hasSun)
    {
        hasSun = false;
        foreach (Light old in roomModelRoot.GetComponentsInChildren<Light>(true))
        {
            if (old != null) UnityEngine.Object.Destroy(old);
        }

        if (preset.lights == null || preset.lights.Count == 0) return 0;

        GameObject rig = new GameObject("BlenderLightRig");
        rig.transform.SetParent(roomModelRoot, false);

        // Нормируем общий множитель при большом количестве ламп (без паразитного Directional Light сцены),
        // чтобы залы выглядели ярко и чисто, оставляя запас контраста для мягких теней и HBAO.
        float countScale = preset.lights.Count > 18 ? 0.85f : (preset.lights.Count < 12 ? 1.05f : 0.94f);

        int count = 0;
        foreach (PresetLight pl in preset.lights)
        {
            if (pl == null || pl.pos == null || pl.pos.Length < 3) continue;

            Vector3 localPos = new Vector3(pl.pos[0], pl.pos[1], pl.pos[2]);
            Vector3 localDir = (pl.dir != null && pl.dir.Length >= 3)
                ? new Vector3(pl.dir[0], pl.dir[1], pl.dir[2])
                : Vector3.down;
            if (localDir.sqrMagnitude < 1e-4f) localDir = Vector3.down;
            localDir.Normalize();

            string ln = (pl.name ?? "").ToLowerInvariant();
            string ltype = (pl.type ?? "POINT").ToUpperInvariant();
            float energy = Mathf.Max(0.1f, pl.energy);
            Color col = ToColor(pl.color, Color.white);

            GameObject go = new GameObject("BL_" + (pl.name ?? ("Light_" + count)));
            go.transform.SetParent(rig.transform, false);

            Light l = go.AddComponent<Light>();
            l.color = col;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;

            if (ltype == "SUN")
            {
                l.type = LightType.Directional;
                l.intensity = Mathf.Clamp(energy * 0.30f, 0.55f, 1.80f);
                if (!hasSun)
                {
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.72f;
                    l.shadowBias = 0.03f;
                    l.shadowNormalBias = 0.25f;
                    l.shadowResolution = LightShadowResolution.VeryHigh;
                    hasSun = true;
                }
            }
            else if (ltype == "AREA")
            {
                bool isCeilingUplight = localDir.y > 0.5f || ln.Contains("на потолок") || ln.Contains("вверх");
                bool isWideRoomBounce = pl.size >= 4.0f || pl.sizeY >= 4.0f
                    || ln.Contains("общий") || ln.Contains("зенитный") || ln.Contains("вуаль") || ln.Contains("студийный");
                bool isWindow = ln.Contains("окно") || ln.Contains("витраж") || ln.Contains("атриум")
                    || ln.Contains("арка") || ln.Contains("дневной свет");
                bool isChandelierOrMainDown = localDir.y < -0.55f && !isWideRoomBounce
                    && (ln.Contains("люстра") || ln.Contains("led рама") || ln.Contains("led шина"));

                if (isCeilingUplight)
                {
                    l.type = LightType.Spot;
                    l.spotAngle = 158f;
                    l.range = 6.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 90f) * 0.62f, 0.35f, 0.90f) * countScale;
                }
                else if (isWideRoomBounce)
                {
                    l.type = LightType.Point;
                    l.range = 15.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 220f) * 0.65f, 0.40f, 0.95f) * countScale;
                }
                else if (isWindow)
                {
                    localPos += localDir * 0.35f;
                    l.type = LightType.Spot;
                    l.spotAngle = 140f;
                    l.range = 15.0f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 280f) * 0.68f, 0.40f, 1.00f) * countScale;
                }
                else if (isChandelierOrMainDown)
                {
                    l.type = LightType.Spot;
                    l.spotAngle = 148f;
                    l.range = 13.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 260f) * 0.68f, 0.42f, 1.00f) * countScale;
                }
                else
                {
                    // Подсветка стендов, панно, книжных шкафов, реек, видеостены (мягко, без бликов на тексте)
                    localPos += localDir * 0.18f;
                    l.type = LightType.Spot;
                    l.spotAngle = 122f;
                    l.range = 7.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 100f) * 0.50f, 0.25f, 0.78f) * countScale;
                }
            }
            else if (ltype == "SPOT")
            {
                bool isWallPosterSpot = ln.Contains("картин") || ln.Contains("надпис") || ln.Contains("чертёж") || ln.Contains("стеллаж");
                l.type = LightType.Spot;
                float deg = pl.spotDeg > 5f ? pl.spotDeg : 56f;
                l.spotAngle = Mathf.Clamp(deg * 1.45f, 68f, 96f);
                l.range = (isWallPosterSpot ? 8.5f : 11.5f) * roomScale;
                float baseMul = isWallPosterSpot ? 0.36f : 0.52f;
                l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 150f) * baseMul, 0.24f, 0.78f) * countScale;
            }
            else
            {
                l.type = LightType.Point;
                bool isSconce = ln.Contains("бра") || ln.Contains("sconce") || energy <= 42f;
                if (isSconce)
                {
                    l.range = 4.0f * roomScale;
                    l.intensity = 0.26f;
                }
                else
                {
                    l.range = 14.0f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 160f) * 0.56f, 0.34f, 0.80f) * countScale;
                }
            }

            go.transform.localPosition = localPos;
            Vector3 upHint = Mathf.Abs(localDir.y) > 0.95f ? Vector3.forward : Vector3.up;
            go.transform.localRotation = Quaternion.LookRotation(localDir, upHint);
            count++;
        }

        return count;
    }

    static void ApplyPresetEmissives(Transform roomModelRoot, RoomPreset preset)
    {
        if (preset.emissives == null || preset.emissives.Count == 0) return;

        Dictionary<string, PresetEmissive> map = new Dictionary<string, PresetEmissive>(StringComparer.OrdinalIgnoreCase);
        foreach (PresetEmissive pe in preset.emissives)
        {
            if (pe != null && !string.IsNullOrEmpty(pe.name))
                map[pe.name] = pe;
        }

        foreach (Renderer r in roomModelRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            if (mats == null) continue;

            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null || !mat.HasProperty("emissiveFactor")) continue;

                PresetEmissive pe;
                if (!map.TryGetValue(mat.name, out pe)) continue;

                bool hasGraphicTex = (mat.HasProperty("baseColorTexture") && mat.GetTexture("baseColorTexture") != null)
                                  || (mat.HasProperty("emissiveTexture") && mat.GetTexture("emissiveTexture") != null);

                float maxStrength = hasGraphicTex ? 1.05f : 4.2f;
                float strength = Mathf.Clamp(pe.strength * (hasGraphicTex ? 0.92f : 0.78f), 0.1f, maxStrength);

                string mn = mat.name.ToLowerInvariant();
                if (!hasGraphicTex && (mn.Contains("светлое остекление") || mn.Contains("окно /")))
                    strength = Mathf.Max(strength, 1.25f);

                Color c = ToColor(pe.color, Color.white);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("emissiveFactor", new Color(c.r * strength, c.g * strength, c.b * strength, 1f));
            }
        }
    }

    // ---------- запасной режим для пользовательских .glb ----------

    static void NormalizeFallbackLights(Transform roomModelRoot, Bounds roomBounds, float floorY, float roomScale, RoomData d)
    {
        Light[] lights = roomModelRoot.GetComponentsInChildren<Light>(true);
        if (lights.Length == 0) return;
        if (d.modelLightScale <= 0f)
        {
            foreach (Light l in lights) UnityEngine.Object.Destroy(l);
            return;
        }

        float roomH = Mathf.Max(roomBounds.size.y, 6f);
        float roomSpan = Mathf.Max(roomBounds.size.x, roomBounds.size.z, 12f);
        foreach (Light l in lights)
        {
            if (l == null) continue;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            if (l.type == LightType.Spot)
            {
                l.intensity = 0.55f;
                l.range = Mathf.Max(roomH * 1.7f, 28f);
                l.spotAngle = Mathf.Clamp(l.spotAngle * 1.4f, 62f, 90f);
            }
            else if (l.type == LightType.Point)
            {
                l.intensity = 0.48f;
                l.range = Mathf.Max(roomSpan * 1.0f, 36f);
            }
        }
    }

    static void AddFallbackCeilingFill(Transform roomRoot, Bounds roomBounds, float floorY, float roomScale)
    {
        float roomW = Mathf.Max(roomBounds.size.x, 8f);
        float roomH = Mathf.Max(roomBounds.size.y, 6f);
        float roomL = Mathf.Max(roomBounds.size.z, 8f);
        float range = Mathf.Max(Mathf.Max(roomW, roomL) * 1.15f, 40f);

        GameObject rig = new GameObject("AutoLightingRig");
        rig.transform.SetParent(roomRoot, false);

        float y = floorY + roomH * 0.76f;
        float[] xs = { roomBounds.center.x - roomW * 0.23f, roomBounds.center.x + roomW * 0.23f };
        float[] zs = { roomBounds.center.z - roomL * 0.28f, roomBounds.center.z, roomBounds.center.z + roomL * 0.28f };
        int idx = 0;
        foreach (float x in xs)
        {
            foreach (float z in zs)
            {
                GameObject go = new GameObject("CeilingFill_" + (++idx));
                go.transform.SetParent(rig.transform, false);
                go.transform.position = new Vector3(x, y, z);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.97f, 0.92f);
                l.intensity = 0.62f;
                l.range = range;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
            }
        }
    }

    static void BoostGenericEmissives(Transform roomModelRoot)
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
                bool hasTex = mat.HasProperty("baseColorTexture") && mat.GetTexture("baseColorTexture") != null;
                if (!hasTex && peak > 0.1f && peak < 2.2f)
                {
                    float mul = 2.2f / peak;
                    mat.SetColor("emissiveFactor", new Color(em.r * mul, em.g * mul, em.b * mul, 1f));
                }
            }
        }
    }

    // ---------- Box-Projected 512 HDR ReflectionProbe ----------

    static ReflectionProbe CreateRoomReflectionProbe(Transform roomRoot, Bounds roomBounds, float floorY, float intensity)
    {
        GameObject probeGo = new GameObject("RoomReflectionProbe");
        probeGo.transform.SetParent(roomRoot, false);

        float roomH = Mathf.Max(roomBounds.size.y, 4f);
        float roomSpan = Mathf.Max(roomBounds.size.x, roomBounds.size.z, 12f);

        Vector3 capturePos = new Vector3(roomBounds.center.x, floorY + Mathf.Clamp(roomH * 0.28f, 2.2f, 4.8f), roomBounds.center.z);
        probeGo.transform.position = capturePos;

        ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.resolution = 512;
        probe.hdr = true;
        probe.boxProjection = true;
        probe.importance = 100;
        probe.intensity = intensity;
        probe.blendDistance = 1.0f;
        probe.size = roomBounds.size + new Vector3(0.4f, 0.4f, 0.4f);
        probe.center = roomBounds.center - capturePos;
        probe.nearClipPlane = 0.25f;
        probe.farClipPlane = Mathf.Max(roomSpan * 2.5f, 120f);
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = RenderSettings.ambientSkyColor;
        probe.cullingMask = ~((1 << 5) | (1 << 30) | (1 << 31));

        return probe;
    }

    static Color ToColor(float[] rgb, Color fallback)
    {
        if (rgb == null || rgb.Length < 3) return fallback;
        return new Color(rgb[0], rgb[1], rgb[2], 1f);
    }

    static bool HasBlenderSun(Transform roomRoot)
    {
        if (roomRoot == null) return false;
        foreach (Light l in roomRoot.GetComponentsInChildren<Light>(true))
            if (l != null && l.type == LightType.Directional && l.enabled)
                return true;
        return false;
    }

    static void SpawnOutdoorSun(Transform roomRoot)
    {
        GameObject go = new GameObject("BL_OutdoorSun");
        go.transform.SetParent(roomRoot, false);
        go.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = new Color(1.0f, 0.96f, 0.88f);
        l.intensity = 1.15f;
        l.shadows = LightShadows.Soft;
        l.shadowStrength = 0.72f;
        l.shadowBias = 0.03f;
        l.shadowNormalBias = 0.22f;
        l.shadowResolution = LightShadowResolution.VeryHigh;
        l.renderMode = LightRenderMode.ForcePixel;
    }

    // Применяет индивидуальные настройки света комнаты из JSON и изолирует студийные слои 30/31 от ламп зала
    static void ApplyPerRoomLightOverrides(Transform roomRoot, RoomData d)
    {
        if (roomRoot == null || d == null) return;

        int excludeStudio = ~((1 << 30) | (1 << 31));
        foreach (Light l in roomRoot.GetComponentsInChildren<Light>(true))
            if (l != null) l.cullingMask &= excludeStudio;

        float bright = d.lightBrightness > 0.05f ? Mathf.Clamp(d.lightBrightness, 0.3f, 2.2f) : 1f;
        float warmth = Mathf.Clamp(d.lightWarmth, -1f, 1f);
        if (Mathf.Abs(bright - 1f) < 0.01f && Mathf.Abs(warmth) < 0.01f) return;

        Color tint = warmth >= 0f
            ? Color.Lerp(Color.white, new Color(1.0f, 0.87f, 0.72f), warmth * 0.55f)
            : Color.Lerp(Color.white, new Color(0.78f, 0.89f, 1.0f), -warmth * 0.55f);

        foreach (Light l in roomRoot.GetComponentsInChildren<Light>(true))
        {
            if (l == null) continue;
            l.intensity *= bright;
            l.color *= tint;
        }
        RenderSettings.ambientIntensity = Mathf.Clamp(bright, 0.5f, 1.5f);
    }
}
