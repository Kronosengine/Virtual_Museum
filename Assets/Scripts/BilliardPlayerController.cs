using UnityEngine;
using UnityEngine.Rendering;

// Управление кием от первого лица (виден только сам 3D-кий, без руки!):
// - Взять / поставить кий по E на стойке с киями (или убрать по Q).
// - Присед на Ctrl плавно опускает камеру ровно к уровню сукна.
// - Наводимся на биток -> появляется прицельная линия и «призрачный шар» на сукне,
//   кий плавно выстраивается по линии удара; удержание ЛКМ -> плавный замах (отведение кия назад),
//   отпускание ЛКМ -> резкий удар кием по шару! ПКМ отменяет замах, R собирает пирамиду.
public class BilliardPlayerController : MonoBehaviour
{
    public static BilliardPlayerController Instance { get; private set; }

    public bool HasCue { get; private set; }

    private Transform cam;
    private FirstPersonController movement;
    private RoomLoader loader;
    private BilliardCueRack sourceRack;

    // 3D-кий в мировом пространстве (не дочерний Player, чтобы scale.y=2.5 игрока его не сплющивал!)
    private GameObject cueRoot;
    private Vector3 cueSmoothPos;
    private Quaternion cueSmoothRot = Quaternion.identity;
    private bool cuePoseInitialized;

    // Визуальные направляющие прицела на сукне
    private LineRenderer aimLineMain;
    private LineRenderer aimLineTarget;
    private LineRenderer ghostRing;
    private LineRenderer selectedBallRing;
    private Material aimMatMain;
    private Material aimMatTarget;
    private Material aimMatSelect;

    // Состояние прицеливания и удара
    private BilliardTableController activeTable;
    private int aimedBallIndex = -1;
    private Vector3 lockedAimDir = Vector3.forward;
    private Vector3 lockedBallPos;

    private bool charging;
    private float chargeTime;
    private float chargePower;

    private bool striking;
    private float strikeTimer;
    private float strikeStartPull;
    private float strikePower;
    private bool strikeImpactApplied;
    private int strikeBallIndex;
    private BilliardTableController strikeTable;
    private Vector3 strikeAimDir;
    private Vector3 strikeBallPos;

    private float freeJabTimer;
    private float bobPhase;
    private float equipBlend;
    private float cueToastUntil;
    private string cueToast;

    private const float StrikeDuration = 0.24f;
    private const float StrikeHitMoment = 0.38f;   // 0..1 — момент касания наклейкой шара
    private const float MaxPullback = 1.45f;       // максимальный отвод кия назад в метрах

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        movement = GetComponent<FirstPersonController>();
        loader = FindObjectOfType<RoomLoader>();
        if (loader != null)
            loader.RoomChanged += OnRoomChanged;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (loader != null) loader.RoomChanged -= OnRoomChanged;
        if (cueRoot != null) Destroy(cueRoot);
        if (aimLineMain != null) Destroy(aimLineMain.gameObject);
        if (aimLineTarget != null) Destroy(aimLineTarget.gameObject);
        if (ghostRing != null) Destroy(ghostRing.gameObject);
        if (selectedBallRing != null) Destroy(selectedBallRing.gameObject);
    }

    void OnRoomChanged()
    {
        if (HasCue) DropCue(false);
        activeTable = null;
    }

    // ---------- взять / вернуть кий ----------

    public void ToggleCue(BilliardCueRack rack)
    {
        if (!HasCue)
            TakeCue(rack);
        else
            DropCue(true, rack);
    }

    public void TakeCue(BilliardCueRack rack)
    {
        if (HasCue) return;
        HasCue = true;
        sourceRack = rack;
        if (sourceRack != null) sourceRack.SetCueTaken(true);

        EnsureCueVisual();
        cueRoot.SetActive(true);
        cuePoseInitialized = false;
        equipBlend = 0f;
        charging = false;
        striking = false;

        ShowCueToast("Кий в руках · ЛКМ — замах и удар · Ctrl — присесть");
    }

    public void DropCue(bool showToast = true, BilliardCueRack preferredRack = null)
    {
        if (!HasCue) return;
        HasCue = false;
        charging = false;
        striking = false;
        aimedBallIndex = -1;

        if (sourceRack != null) sourceRack.SetCueTaken(false);
        if (preferredRack != null && preferredRack != sourceRack) preferredRack.SetCueTaken(false);
        sourceRack = null;

        if (cueRoot != null) cueRoot.SetActive(false);
        HideAimGuides();
        if (showToast) ShowCueToast("Кий возвращён на стойку");
    }

    void EnsureCueVisual()
    {
        if (cueRoot != null) return;
        cueRoot = BilliardModels.BuildCueVisual("FirstPersonBilliardCue", 3.95f);
        // Кий от 1-го лица — не бросает теней на камеру, но отражает свет зала
        foreach (Renderer r in cueRoot.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }
        cueRoot.SetActive(false);
        EnsureAimGuides();
    }

    void EnsureAimGuides()
    {
        if (aimLineMain != null) return;

        Shader unlit = Shader.Find("Sprites/Default");
        if (unlit == null) unlit = Shader.Find("Unlit/Color");

        aimMatMain = new Material(unlit) { color = new Color(0.98f, 0.94f, 0.72f, 0.85f) };
        aimMatTarget = new Material(unlit) { color = new Color(0.45f, 0.95f, 0.65f, 0.85f) };
        aimMatSelect = new Material(unlit) { color = new Color(1.0f, 0.84f, 0.32f, 0.92f) };

        aimLineMain = CreateGuideLine("BilliardAimMain", aimMatMain, 0.022f, 2);
        aimLineTarget = CreateGuideLine("BilliardAimTarget", aimMatTarget, 0.020f, 2);
        ghostRing = CreateGuideLine("BilliardGhostRing", aimMatMain, 0.018f, 25);
        ghostRing.loop = true;
        selectedBallRing = CreateGuideLine("BilliardSelectedRing", aimMatSelect, 0.020f, 25);
        selectedBallRing.loop = true;

        HideAimGuides();
    }

    static LineRenderer CreateGuideLine(string name, Material mat, float width, int count)
    {
        GameObject go = new GameObject(name);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.positionCount = count;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.useWorldSpace = true;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.numCapVertices = 4;
        lr.enabled = false;
        return lr;
    }

    void HideAimGuides()
    {
        if (aimLineMain != null) aimLineMain.enabled = false;
        if (aimLineTarget != null) aimLineTarget.enabled = false;
        if (ghostRing != null) ghostRing.enabled = false;
        if (selectedBallRing != null) selectedBallRing.enabled = false;
    }

    void ShowCueToast(string msg)
    {
        cueToast = msg;
        cueToastUntil = Time.unscaledTime + 2.8f;
    }

    // ---------- основной цикл прицела и удара ----------

    void Update()
    {
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        if (!HasCue) return;

        // В редакторе или при свободном курсоре кий временно скрываем / не бьём
        if (RoomEditor.Active)
        {
            DropCue(false);
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            charging = false;
            HideAimGuides();
            return;
        }

        equipBlend = Mathf.MoveTowards(equipBlend, 1f, Time.deltaTime * 5.5f);

        // Q — быстро вернуть кий на стойку
        if (Input.GetKeyDown(KeyCode.Q) && !charging && !striking)
        {
            DropCue(true);
            return;
        }

        // Ищем ближайший бильярдный стол в пределах досягаемости
        activeTable = FindNearestTable(out float tableDist);

        // R — собрать пирамиду заново (когда рядом со столом)
        if (Input.GetKeyDown(KeyCode.R) && activeTable != null && !charging && !striking)
        {
            activeTable.ResetRack();
        }

        // Идёт анимация удара
        if (striking)
        {
            strikeTimer += Time.deltaTime;
            float norm = Mathf.Clamp01(strikeTimer / StrikeDuration);
            if (!strikeImpactApplied && norm >= StrikeHitMoment)
            {
                strikeImpactApplied = true;
                if (strikeTable != null)
                    strikeTable.StrikeBall(strikeBallIndex, strikeAimDir, strikePower);
            }
            if (norm >= 1f)
            {
                striking = false;
                strikeTable = null;
            }
            HideAimGuides();
            return;
        }

        if (freeJabTimer > 0f)
            freeJabTimer = Mathf.Max(0f, freeJabTimer - Time.deltaTime);

        // Ищем шар под прицелом, если шары на столе не катятся
        bool canAim = false;
        if (activeTable != null && !activeTable.AreBallsMoving)
        {
            if (charging)
            {
                canAim = true;
                // Пока зажата ЛКМ — позволяем аккуратно доводить направление по горизонтали мышкой
                Vector3 liveDir = Vector3.ProjectOnPlane(cam.forward, activeTable.transform.up);
                if (liveDir.sqrMagnitude > 0.01f)
                    lockedAimDir = liveDir.normalized;
            }
            else
            {
                aimedBallIndex = FindAimedBall(activeTable);
                if (aimedBallIndex >= 0)
                {
                    BilliardTableController.BallState b = activeTable.Balls[aimedBallIndex];
                    lockedBallPos = activeTable.GetBallWorldPosition(b);
                    Vector3 flatFwd = Vector3.ProjectOnPlane(cam.forward, activeTable.transform.up);
                    if (flatFwd.sqrMagnitude > 0.01f)
                    {
                        lockedAimDir = flatFwd.normalized;
                        canAim = true;
                    }
                }
            }
        }
        else
        {
            aimedBallIndex = -1;
            charging = false;
        }

        // Обновляем прицельную линию на сукне
        if (canAim && activeTable != null && aimedBallIndex >= 0)
            UpdateAimGuides(activeTable, aimedBallIndex, lockedAimDir);
        else
            HideAimGuides();

        // Управление ударом: ЛКМ (удержать и отпустить), ПКМ (отмена)
        if (Input.GetMouseButtonDown(0))
        {
            if (canAim && activeTable != null && aimedBallIndex >= 0)
            {
                charging = true;
                chargeTime = 0f;
                chargePower = 0.14f;
            }
            else
            {
                // Вне стола — лёгкий пробный тычок кием вперёд
                freeJabTimer = 0.22f;
            }
        }

        if (charging)
        {
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
            {
                charging = false;
                chargePower = 0f;
            }
            else if (Input.GetMouseButton(0))
            {
                chargeTime += Time.deltaTime;
                // Плавное нарастание 0.12 -> 1.0 за 1.15 сек, затем мягко туда-обратно (PingPong)
                float wave = Mathf.PingPong(chargeTime * 0.85f, 1f);
                chargePower = Mathf.Lerp(0.12f, 1.0f, wave);
            }
            else
            {
                // Отпустили ЛКМ -> УДАР!
                charging = false;
                striking = true;
                strikeTimer = 0f;
                strikeImpactApplied = false;
                strikePower = Mathf.Clamp(chargePower, 0.12f, 1.0f);
                strikeStartPull = strikePower * MaxPullback;
                strikeBallIndex = aimedBallIndex;
                strikeTable = activeTable;
                strikeAimDir = lockedAimDir;
                strikeBallPos = lockedBallPos;
                HideAimGuides();
            }
        }
    }

    // Обновляем позицию и поворот 3D-кия строго в LateUpdate после камеры — без малейшего дрожания и искажений!
    void LateUpdate()
    {
        if (!HasCue || cueRoot == null || cam == null) return;

        bool visible = !RoomEditor.Active && Cursor.lockState == CursorLockMode.Locked && !Cursor.visible;
        if (cueRoot.activeSelf != visible) cueRoot.SetActive(visible);
        if (!visible) return;

        float moveSpeed = movement != null ? movement.CurrentMoveSpeed : 0f;
        bobPhase += Time.deltaTime * (moveSpeed > 0.25f ? 7.2f : 1.8f);
        float bobAmp = moveSpeed > 0.25f ? 0.018f : 0.004f;

        Vector3 targetTipPos;
        Quaternion targetRot;

        bool aimingOrCharging = (aimedBallIndex >= 0 && activeTable != null && !activeTable.AreBallsMoving) || charging;

        if (striking)
        {
            float norm = Mathf.Clamp01(strikeTimer / StrikeDuration);
            float ballR = strikeTable != null ? strikeTable.GetWorldBallRadius() : 0.115f;
            float offsetAlong;
            if (norm < StrikeHitMoment)
            {
                // Быстрый мощный разгон кия вперёд до касания шара
                float t = norm / StrikeHitMoment;
                float ease = t * t;
                offsetAlong = Mathf.Lerp(strikeStartPull + 0.08f, -0.02f, ease);
            }
            else
            {
                // Короткий пронос (follow-through) и плавный возврат назад
                float t = (norm - StrikeHitMoment) / (1f - StrikeHitMoment);
                float follow = Mathf.Sin(t * Mathf.PI) * (0.28f * strikePower);
                offsetAlong = -0.02f - follow + t * 0.25f;
            }

            Vector3 dir = strikeAimDir.normalized;
            Vector3 tiltedDir = ComputeCueStrikeDirection(strikeBallPos, dir);
            targetTipPos = strikeBallPos - tiltedDir * (ballR + offsetAlong);
            targetRot = Quaternion.LookRotation(tiltedDir, Vector3.up);

            // Во время удара — мгновенный отклик без задержки сглаживания
            cueSmoothPos = targetTipPos;
            cueSmoothRot = targetRot;
            cuePoseInitialized = true;
        }
        else if (aimingOrCharging)
        {
            float ballR = activeTable.GetWorldBallRadius();
            float pull = charging ? (chargePower * MaxPullback) : (0.14f + Mathf.Sin(bobPhase) * 0.015f);
            Vector3 dir = lockedAimDir.normalized;
            Vector3 tiltedDir = ComputeCueStrikeDirection(lockedBallPos, dir);
            targetTipPos = lockedBallPos - tiltedDir * (ballR + pull);
            targetRot = Quaternion.LookRotation(tiltedDir, Vector3.up);

            float lerpSpeed = charging ? 22f : 13f;
            if (!cuePoseInitialized) { cueSmoothPos = targetTipPos; cueSmoothRot = targetRot; cuePoseInitialized = true; }
            cueSmoothPos = Vector3.Lerp(cueSmoothPos, targetTipPos, 1f - Mathf.Exp(-lerpSpeed * Time.deltaTime));
            cueSmoothRot = Quaternion.Slerp(cueSmoothRot, targetRot, 1f - Mathf.Exp(-lerpSpeed * Time.deltaTime));
        }
        else
        {
            // Обычная ходьба с кием в руке (виден только сам кий — аккуратно справа-снизу экрана!)
            float jab = freeJabTimer > 0f ? Mathf.Sin((freeJabTimer / 0.22f) * Mathf.PI) * 0.48f : 0f;
            float equipDrop = (1f - equipBlend) * 0.65f;

            Vector3 bob = cam.right * (Mathf.Cos(bobPhase * 0.5f) * bobAmp)
                        + cam.up * (Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmp);

            // Кончик (наклейка) кия находится впереди и чуть правее центра взгляда
            targetTipPos = cam.position
                + cam.forward * (1.85f + jab)
                + cam.right * 0.34f
                - cam.up * (0.34f + equipDrop)
                + bob;

            // Кий направлен вперёд и чуть внутрь к центру прицела
            Vector3 aimPoint = cam.position + cam.forward * 7.5f - cam.up * 0.18f;
            Vector3 lookDir = (aimPoint - (targetTipPos - cam.forward * 1.5f)).normalized;
            targetRot = Quaternion.LookRotation(lookDir, Vector3.up);

            if (!cuePoseInitialized) { cueSmoothPos = targetTipPos; cueSmoothRot = targetRot; cuePoseInitialized = true; }
            float smooth = 1f - Mathf.Exp(-16f * Time.deltaTime);
            cueSmoothPos = Vector3.Lerp(cueSmoothPos, targetTipPos, smooth);
            cueSmoothRot = Quaternion.Slerp(cueSmoothRot, targetRot, smooth);
        }

        cueRoot.transform.position = cueSmoothPos;
        cueRoot.transform.rotation = cueSmoothRot;
    }

    BilliardTableController FindNearestTable(out float bestDist)
    {
        bestDist = float.MaxValue;
        BilliardTableController best = null;
        BilliardTableController[] tables = FindObjectsOfType<BilliardTableController>();
        for (int i = 0; i < tables.Length; i++)
        {
            BilliardTableController t = tables[i];
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            Vector3 delta = t.transform.position - transform.position;
            delta.y = 0f;
            float maxReach = 9.5f * Mathf.Max(0.75f, Mathf.Abs(t.transform.lossyScale.x));
            float d = delta.magnitude;
            if (d <= maxReach && d < bestDist)
            {
                bestDist = d;
                best = t;
            }
        }
        return best;
    }

    // Вычисляет естественный угол наклона кия от положения камеры к шару, чтобы кий
    // всегда уходил турняком к игроку (вниз-вправо от глаз), а не парил отдельно над столом.
    Vector3 ComputeCueStrikeDirection(Vector3 ballWorldPos, Vector3 flatAimDir)
    {
        if (cam == null) return (flatAimDir + Vector3.down * 0.12f).normalized;
        float eyeAboveBall = Mathf.Max(0.15f, (cam.position.y - 0.32f) - ballWorldPos.y);
        Vector3 flatToBall = ballWorldPos - cam.position;
        flatToBall.y = 0f;
        float horizDist = Mathf.Max(0.9f, flatToBall.magnitude);
        float slope = Mathf.Clamp(eyeAboveBall / horizDist, 0.06f, 0.36f);
        return (flatAimDir + Vector3.down * slope).normalized;
    }

    // Выбирает ровно тот шар в пределах досягаемости кия, на который реально наведён прицел в центре экрана.
    // Если луч проходит через несколько шаров — берётся ближайший к прицелу (а при равенстве — ближайший к игроку).
    int FindAimedBall(BilliardTableController table)
    {
        if (table == null || cam == null || table.Balls.Count == 0) return -1;

        float tableScale = Mathf.Max(0.75f, Mathf.Abs(table.transform.lossyScale.x));
        float ballR = table.GetWorldBallRadius();
        // Реальная досягаемость кия (~4.0 м от глаз до шара — турняк всегда остаётся у игрока, не улетает на другой край стола!)
        float maxBallReach = 4.1f * tableScale;
        float maxRayOffset = ballR * 3.4f;

        int bestIdx = -1;
        float bestScore = float.MaxValue;

        for (int i = 0; i < table.Balls.Count; i++)
        {
            BilliardTableController.BallState b = table.Balls[i];
            if (b.pocketed || b.sinking) continue;

            Vector3 wp = table.GetBallWorldPosition(b);
            Vector3 toBall = wp - cam.position;
            float dist = toBall.magnitude;
            if (dist < 0.35f || dist > maxBallReach) continue;

            // Проекция на луч взгляда из центра экрана
            float along = Vector3.Dot(toBall, cam.forward);
            if (along <= 0.25f) continue;

            // Перпендикулярный промах луча взгляда мимо центра шара (в метрах)
            Vector3 closestOnRay = cam.position + cam.forward * along;
            float perpDist = Vector3.Distance(wp, closestOnRay);

            // Угловой допуск (~11°), чтобы выбирать именно тот шар, на который смотрит игрок
            float cosAngle = along / dist;
            if (cosAngle < 0.980f && perpDist > maxRayOffset) continue;
            if (perpDist > maxRayOffset * 1.45f) continue;

            // Небольшой приоритет строго по точности наведения + чуть ближе к игроку
            float score = perpDist + along * 0.025f;
            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    void UpdateAimGuides(BilliardTableController table, int ballIdx, Vector3 aimDir)
    {
        EnsureAimGuides();
        if (!table.ComputeAimPreview(ballIdx, aimDir,
            out Vector3 startW, out Vector3 hitW, out bool hitBall, out Vector3 targetW, out Vector3 targetDirW))
        {
            HideAimGuides();
            return;
        }

        float r = table.GetWorldBallRadius();
        Vector3 lift = table.transform.up * 0.015f;

        aimLineMain.enabled = true;
        aimLineMain.startWidth = r * 0.16f;
        aimLineMain.endWidth = r * 0.12f;
        aimLineMain.SetPosition(0, startW + lift);
        aimLineMain.SetPosition(1, hitW + lift);

        // Кольцо «призрачного шара» в точке контакта и золотое кольцо вокруг выбранного шара
        ghostRing.enabled = true;
        ghostRing.startWidth = r * 0.12f;
        ghostRing.endWidth = r * 0.12f;

        selectedBallRing.enabled = true;
        selectedBallRing.startWidth = r * 0.16f;
        selectedBallRing.endWidth = r * 0.16f;

        Vector3 right = table.transform.right;
        Vector3 fwd = table.transform.forward;
        Vector3 clothBase = startW - table.transform.up * (r * 0.88f);
        int segs = ghostRing.positionCount;
        for (int i = 0; i < segs; i++)
        {
            float a = ((float)i / segs) * Mathf.PI * 2f;
            Vector3 ringDir = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
            ghostRing.SetPosition(i, hitW + lift + ringDir * r);
            selectedBallRing.SetPosition(i, clothBase + ringDir * (r * 1.18f));
        }

        // Короткая зелёная стрелка направления прицельного шара после удара
        if (hitBall)
        {
            aimLineTarget.enabled = true;
            aimLineTarget.startWidth = r * 0.18f;
            aimLineTarget.endWidth = r * 0.08f;
            aimLineTarget.SetPosition(0, targetW + lift);
            aimLineTarget.SetPosition(1, targetW + lift + targetDirW * (r * 7.5f));
        }
        else
        {
            aimLineTarget.enabled = false;
        }
    }

    // ---------- интерфейс бильярда (в стиле дерева и латуни MuseumUITheme) ----------

    void OnGUI()
    {
        if (RoomEditor.Active || ServerLoadingUI.IsFullCoverActive) return;
        MuseumUITheme.EnsureInitialized();

        float w = Screen.width;
        float h = Screen.height;

        // Всплывающее уведомление (забитый шар / фол / взял кий)
        string toastMsg = null;
        if (activeTable != null && Time.unscaledTime < activeTable.LastEventUntil && !string.IsNullOrEmpty(activeTable.LastEventMessage))
            toastMsg = activeTable.LastEventMessage;
        else if (Time.unscaledTime < cueToastUntil && !string.IsNullOrEmpty(cueToast))
            toastMsg = cueToast;

        if (!string.IsNullOrEmpty(toastMsg))
            MuseumUITheme.DrawToastPill(w, 102f, toastMsg);

        if (!HasCue || Cursor.lockState != CursorLockMode.Locked || Cursor.visible) return;

        // Верхняя правая компактная карточка бильярда (под шапкой для админа, или в углу для гостя)
        float cardW = 445f;
        float cardH = activeTable != null ? 106f : 78f;
        float topY = MuseumAppUI.IsTopBarVisible ? 64f : 16f;
        Rect card = new Rect(w - cardW - 18f, topY, cardW, cardH);
        MuseumUITheme.DrawWoodPanel(card, 0.96f, true);

        GUIStyle hdr = MuseumUITheme.HeaderBrass;
        GUIStyle sub = MuseumUITheme.SmallCream;

        string targetLabel = "";
        if (activeTable != null && aimedBallIndex >= 0)
            targetLabel = aimedBallIndex == 0 ? "  ·  Цель: Биток" : $"  ·  Цель: Шар №{aimedBallIndex}";

        string status = activeTable != null
            ? $"БИЛЬЯРД  ·  Забито: {activeTable.PocketedNumbers.Count} / 15{targetLabel}"
            : "КИЙ В РУКАХ  ·  Подойдите к бильярдному столу";
        GUI.Label(new Rect(card.x + 14f, card.y + 8f, card.width - 28f, 22f), status, hdr);

        string hint1 = "ЛКМ (удерж.) — удар · ПКМ — отмена · Ctrl — присед";
        string hint2 = activeTable != null
            ? "R — собрать пирамиду · Q / E на стойке — убрать"
            : "E на стойке или Q — поставить кий обратно";
        GUI.Label(new Rect(card.x + 14f, card.y + 30f, card.width - 28f, 20f), hint1, sub);
        GUI.Label(new Rect(card.x + 14f, card.y + 50f, card.width - 28f, 20f), hint2, sub);

        // Цветные значки уже забитых шаров
        if (activeTable != null)
        {
            float bx = card.x + 14f;
            float by = card.y + 76f;
            for (int i = 0; i < activeTable.PocketedNumbers.Count && i < 15; i++)
            {
                int num = activeTable.PocketedNumbers[i];
                Rect dot = new Rect(bx + i * 23f, by, 18f, 18f);
                Color prev = GUI.color;
                GUI.color = MuseumUITheme.InkBlack;
                GUI.DrawTexture(new Rect(dot.x - 1f, dot.y - 1f, dot.width + 2f, dot.height + 2f), Texture2D.whiteTexture);
                GUI.color = BilliardModels.GetBallColor(num);
                GUI.DrawTexture(dot, Texture2D.whiteTexture);
                GUI.color = prev;
            }
        }

        // Шкала силы удара при замахе (удержание ЛКМ)
        if (charging)
        {
            float barW = 360f;
            float barH = 48f;
            Rect box = new Rect((w - barW) * 0.5f, h * 0.82f, barW, barH);
            MuseumUITheme.DrawWoodPanel(box, 0.96f, true);

            Rect track = new Rect(box.x + 14f, box.y + 26f, box.width - 28f, 12f);
            Color prev = GUI.color;
            GUI.color = new Color(0.08f, 0.05f, 0.03f, 0.9f);
            GUI.DrawTexture(track, Texture2D.whiteTexture);

            Color fillCol = chargePower < 0.5f
                ? Color.Lerp(new Color(0.26f, 0.78f, 0.42f), new Color(0.95f, 0.76f, 0.22f), chargePower * 2f)
                : Color.Lerp(new Color(0.95f, 0.76f, 0.22f), new Color(0.92f, 0.26f, 0.18f), (chargePower - 0.5f) * 2f);
            GUI.color = fillCol;
            GUI.DrawTexture(new Rect(track.x, track.y, track.width * Mathf.Clamp01(chargePower), track.height), Texture2D.whiteTexture);
            GUI.color = prev;

            int pct = Mathf.RoundToInt(chargePower * 100f);
            GUI.Label(new Rect(box.x + 14f, box.y + 4f, box.width - 28f, 20f),
                $"Сила удара: {pct}%   (отпустите ЛКМ · ПКМ — отмена)", sub);
        }
    }
}
