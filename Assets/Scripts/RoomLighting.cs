using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

// Восстанавливает точное освещение из исходных .blend-сцен (все AREA-, SPOT- и POINT-лампы,
// которые теряются при экспорте в .glb, а также HDR-силу эмиссии светильников) и реальные
// перспективные отражения (Box-Projected 512 HDR ReflectionProbe) в режиме Deferred Shading.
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
        public float exposure = 1.05f;
        public float reflectionIntensity = 1.4f;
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

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.allowHDR = true;
            // Deferred Shading снимает ограничение на число попиксельных ламп (все 20-32 лампы из .blend
            // работают попиксельно на полу, стенах и потолке) и включает Deferred Box-Projected Reflections.
            mainCam.renderingPath = RenderingPath.DeferredShading;
            if (mainCam.GetComponent<MuseumCameraTone>() == null)
                mainCam.gameObject.AddComponent<MuseumCameraTone>();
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

        string presetKey;
        RoomPreset preset = hasCustomJsonLights ? null : FindPreset(d, out presetKey);
        if (hasCustomJsonLights) presetKey = null;

        float reflectionIntensity = 0.9f;
        float exposure = 1.12f;

        if (!hasCustomJsonLights)
        {
            if (preset != null)
            {
                ApplyTrilight(ToColor(preset.sky, new Color(0.75f, 0.72f, 0.66f)),
                              ToColor(preset.equator, new Color(0.56f, 0.52f, 0.46f)),
                              ToColor(preset.ground, new Color(0.38f, 0.35f, 0.30f)));
                int spawned = SpawnBlenderLightRig(roomModelRoot, preset, roomScale);
                ApplyPresetEmissives(roomModelRoot, preset);
                reflectionIntensity = preset.reflectionIntensity > 0.1f ? preset.reflectionIntensity : 1.45f;
                exposure = preset.exposure > 0.1f ? preset.exposure : 1.05f;
                Debug.Log($"[RoomLighting] Пресет '{presetKey}': восстановлено {spawned} ламп из .blend (scale={roomScale:0.##}, Deferred, HDR Probe 512).");
            }
            else
            {
                ApplyTrilight(new Color(0.78f, 0.77f, 0.74f), new Color(0.58f, 0.57f, 0.55f), new Color(0.38f, 0.37f, 0.35f));
                NormalizeFallbackLights(roomModelRoot, roomBounds, floorY, roomScale, d);
                AddFallbackCeilingFill(roomRoot, roomBounds, floorY, roomScale);
                BoostGenericEmissives(roomModelRoot);
                reflectionIntensity = 1.35f;
                exposure = 1.06f;
                Debug.Log($"[RoomLighting] Автосвет для пользовательской модели '{d.roomModel}' (scale={roomScale:0.##}, Deferred, HDR Probe 512).");
            }
        }
        else
        {
            // Главный холл (hall.json): оставляем его ручные лампы, обновляем SH-окружение и добавляем ReflectionProbe
            DynamicGI.UpdateEnvironment();
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            MuseumCameraTone tone = mainCam.GetComponent<MuseumCameraTone>();
            if (tone != null) tone.exposure = exposure;
        }

        EnableProbesOnRenderers(roomModelRoot);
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

    public static void EnableProbesOnRenderers(Transform root)
    {
        if (root == null) return;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }
    }

    // ---------- загрузка пресетов из Assets/Resources/RoomLightingPresets.json ----------

    static void EnsurePresetsLoaded()
    {
        if (presetsLoaded) return;
        presetsLoaded = true;
        try
        {
            TextAsset asset = Resources.Load<TextAsset>("RoomLightingPresets");
            if (asset != null && !string.IsNullOrEmpty(asset.text))
                presets = JsonConvert.DeserializeObject<Dictionary<string, RoomPreset>>(asset.text);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RoomLighting] Не удалось прочитать RoomLightingPresets.json: " + e.Message);
        }
        if (presets == null) presets = new Dictionary<string, RoomPreset>();
    }

    static RoomPreset FindPreset(RoomData d, out string matchedKey)
    {
        matchedKey = null;
        if (presets == null || presets.Count == 0 || d == null) return null;

        string modelFile = string.IsNullOrEmpty(d.roomModel)
            ? ""
            : Path.GetFileNameWithoutExtension(d.roomModel.Replace('\\', '/')).ToLowerInvariant();
        string combined = (modelFile + " " + (d.id ?? "") + " " + (d.title ?? "")).ToLowerInvariant();

        // Сначала точное совпадение по имени файла модели (.glb)
        if (!string.IsNullOrEmpty(modelFile))
        {
            if (presets.TryGetValue(modelFile, out RoomPreset exact))
            {
                matchedKey = modelFile;
                return exact;
            }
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
        // Обязательно обновляем сферические гармоники (SH), иначе PBR-шейдеры остаются на старом тёмном ambient!
        DynamicGI.UpdateEnvironment();
    }

    // ---------- точное воссоздание светового рига из .blend ----------

    static int SpawnBlenderLightRig(Transform roomModelRoot, RoomPreset preset, float roomScale)
    {
        // Удаляем сломанные сырые лампы из glTF (в них нет AREA-ламп и завышены канделы)
        foreach (Light old in roomModelRoot.GetComponentsInChildren<Light>(true))
        {
            if (old != null) UnityEngine.Object.Destroy(old);
        }

        if (preset.lights == null || preset.lights.Count == 0) return 0;

        GameObject rig = new GameObject("BlenderLightRig");
        rig.transform.SetParent(roomModelRoot, false);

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
            float energy = Mathf.Max(1f, pl.energy);
            Color col = ToColor(pl.color, Color.white);

            GameObject go = new GameObject("BL_" + (pl.name ?? ("Light_" + count)));
            go.transform.SetParent(rig.transform, false);

            Light l = go.AddComponent<Light>();
            l.color = col;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;

            if (ltype == "AREA")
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
                    // Подсветка кессонов и потолка вверх от люстр / LED-рам
                    l.type = LightType.Spot;
                    l.spotAngle = 158f;
                    l.range = 6.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 90f) * 1.15f, 0.70f, 1.55f);
                }
                else if (isWideRoomBounce)
                {
                    // Большой потолочный рассеянный светильник / зенитный фонарь
                    l.type = LightType.Point;
                    l.range = 16.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 220f) * 1.35f, 0.85f, 1.85f);
                }
                else if (isWindow)
                {
                    // Направленный дневной/закатный/янтарный свет из окон по всему залу
                    localPos += localDir * 0.35f;   // чуть внутрь от переплёта рамы
                    l.type = LightType.Spot;
                    l.spotAngle = 142f;
                    l.range = 15.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 280f) * 1.35f, 0.75f, 1.85f);
                }
                else if (isChandelierOrMainDown)
                {
                    // Основной мягкий свет вниз от люстр / LED-рам / LED-шин
                    l.type = LightType.Spot;
                    l.spotAngle = 150f;
                    l.range = 14.0f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 260f) * 1.40f, 0.80f, 1.90f);
                }
                else
                {
                    // Акцентная подсветка панно, стендов, книжных шкафов, реек, видеостены, портала, витрин
                    localPos += localDir * 0.15f;
                    l.type = LightType.Spot;
                    l.spotAngle = 122f;
                    l.range = 8.0f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 100f) * 1.05f, 0.45f, 1.45f);
                }
            }
            else if (ltype == "SPOT")
            {
                l.type = LightType.Spot;
                float deg = pl.spotDeg > 5f ? pl.spotDeg : 56f;
                l.spotAngle = Mathf.Clamp(deg * 1.35f, 62f, 92f);
                l.range = 11.5f * roomScale;
                l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 150f) * 1.00f, 0.55f, 1.45f);
            }
            else
            {
                // POINT: настенные бра vs потолочные шары / лампы Эдисона / Example-комнаты
                l.type = LightType.Point;
                bool isSconce = ln.Contains("бра") || ln.Contains("sconce") || energy <= 42f;
                if (isSconce)
                {
                    l.range = 4.2f * roomScale;
                    l.intensity = 0.42f;
                }
                else
                {
                    l.range = 14.5f * roomScale;
                    l.intensity = Mathf.Clamp(Mathf.Sqrt(energy / 160f) * 1.12f, 0.65f, 1.50f);
                }
            }

            go.transform.localPosition = localPos;
            Vector3 upHint = Mathf.Abs(localDir.y) > 0.95f ? Vector3.forward : Vector3.up;
            go.transform.localRotation = Quaternion.LookRotation(localDir, upHint);
            count++;
        }

        return count;
    }

    // Восстанавливает HDR-эмиссию светильников точно как в .blend (glTF зажимает > 1.0 до 1.0),
    // чтобы люстры, LED-ленты и окна ярко и правдоподобно отражались в глянцевом полу!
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

                float maxStrength = hasGraphicTex ? 1.25f : 6.0f;
                float strength = Mathf.Clamp(pe.strength, 0.1f, maxStrength);

                // В glTF цвет светлого остекления в ИУЭФ был 0.65 — даём мягкий дневной HDR 1.35 для отражений в полу
                string mn = mat.name.ToLowerInvariant();
                if (!hasGraphicTex && (mn.Contains("светлое остекление") || mn.Contains("окно /")))
                    strength = Mathf.Max(strength, 1.35f);

                Color c = ToColor(pe.color, Color.white);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("emissiveFactor", new Color(c.r * strength, c.g * strength, c.b * strength, 1f));
            }
        }
    }

    // ---------- запасной режим для новых/чужих .glb-моделей без .blend-пресета ----------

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
                l.intensity = 1.0f;
                l.range = Mathf.Max(roomH * 1.7f, 28f);
                l.spotAngle = Mathf.Clamp(l.spotAngle * 1.4f, 60f, 88f);
            }
            else if (l.type == LightType.Point)
            {
                l.intensity = 0.85f;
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
                l.intensity = 1.15f;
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
                if (!hasTex && peak > 0.1f && peak < 2.8f)
                {
                    float mul = 2.8f / peak;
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

        // Захват на уровне взгляда/груди, чтобы перспективные отражения на полу совпадали с положением игрока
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
        // Точный бокс комнаты для перспективной BoxProjection-проекции стен, потолка и окон на пол
        probe.size = roomBounds.size + new Vector3(0.4f, 0.4f, 0.4f);
        probe.center = roomBounds.center - capturePos;
        probe.nearClipPlane = 0.25f;
        probe.farClipPlane = Mathf.Max(roomSpan * 2.5f, 120f);
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = RenderSettings.ambientSkyColor;
        probe.cullingMask = ~(1 << 5);

        return probe;
    }

    static Color ToColor(float[] rgb, Color fallback)
    {
        if (rgb == null || rgb.Length < 3) return fallback;
        return new Color(rgb[0], rgb[1], rgb[2], 1f);
    }
}
