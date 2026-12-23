using System.Collections.Generic;
using UnityEngine;

// Аналитическая физика бильярдного стола в локальной системе стола (8 подшагов на кадр):
// - нулевое пробитие бортов даже при максимальном разбое;
// - точные упругие столкновения шаров (16 шаров: биток + 1..15) с честным 3D-вращением текстур;
// - 6 луз с плавным падением шара внутрь, подсчётом забитых, возвратом битка при фоле;
// - аналитический расчёт траектории прицела + синтезированный звук удара, стука шаров, бортов и луз.
public class BilliardTableController : MonoBehaviour
{
    public class BallState
    {
        public int number;
        public Transform visual;
        public Vector2 pos;
        public Vector2 vel;
        public bool pocketed;
        public bool sinking;
        public float sinkTime;
        public Vector2 sinkTarget;
    }

    public const int SubSteps = 8;
    public const float MaxShotSpeed = 16.5f;        // скорость разбоя в локальных ед./с (в масштабе стола)
    public const float MinShotSpeed = 1.6f;
    private const float BallRestitution = 0.94f;
    private const float CushionRestitution = 0.80f;
    private const float RollingDrag = 0.68f;        // линейное затухание качения по сукну
    private const float LinearFriction = 0.82f;     // сухое трение качения (плавная полная остановка)
    private const float StopSpeed = 0.055f;

    public readonly List<BallState> Balls = new List<BallState>(16);
    public readonly List<int> PocketedNumbers = new List<int>();

    public bool AreBallsMoving { get; private set; }
    public string LastEventMessage { get; private set; }
    public float LastEventUntil { get; private set; }

    private Vector2[] pocketCenters;
    private float cueBallRespawnAt = -1f;
    private AudioSource audioSource;

    private static AudioClip clipCueHit;
    private static AudioClip clipBallClack;
    private static AudioClip clipCushion;
    private static AudioClip clipPocket;

    void Awake()
    {
        pocketCenters = BilliardModels.GetPocketCentersLocal();
        EnsureAudio();
        if (Balls.Count == 0)
            BuildBallsAndRack();
    }

    void EnsureAudio()
    {
        if (audioSource == null)
        {
            audioSource = gameObject.GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0.7f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = 4f;
            audioSource.maxDistance = 35f;
            audioSource.playOnAwake = false;
        }

        if (clipCueHit == null)
        {
            clipCueHit = SynthesizeTap(260f, 1180f, 0.09f, 28f, 0.35f);
            clipBallClack = SynthesizeTap(2350f, 3850f, 0.065f, 55f, 0.22f);
            clipCushion = SynthesizeTap(120f, 240f, 0.11f, 22f, 0.15f);
            clipPocket = SynthesizeTap(190f, 520f, 0.18f, 14f, 0.45f);
        }
    }

    static AudioClip SynthesizeTap(float f1, float f2, float duration, float decay, float noiseMix)
    {
        int sr = 22050;
        int samples = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
        float[] data = new float[samples];
        System.Random rng = new System.Random((int)(f1 * 100f + f2));
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * decay);
            float attack = Mathf.Clamp01(t / 0.0018f);
            float tone = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.45f;
            float noise = ((float)rng.NextDouble() * 2f - 1f) * noiseMix * Mathf.Exp(-t * decay * 1.8f);
            data[i] = Mathf.Clamp((tone * (1f - noiseMix * 0.5f) + noise) * env * attack, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("BilliardSfx_" + (int)f1, samples, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    void PlaySfx(AudioClip clip, float volume, float pitchJitter = 0.07f)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    public void BuildBallsAndRack()
    {
        if (pocketCenters == null) pocketCenters = BilliardModels.GetPocketCentersLocal();
        Transform ballsParent = transform.Find("Balls");
        if (ballsParent != null)
        {
            if (Application.isPlaying) Destroy(ballsParent.gameObject);
            else DestroyImmediate(ballsParent.gameObject);
        }

        GameObject holder = new GameObject("Balls");
        holder.transform.SetParent(transform, false);

        Balls.Clear();
        PocketedNumbers.Clear();

        Vector2[] initPos = BilliardModels.GetInitialRackPositions();
        float diam = BilliardModels.BallRadius * 2f;

        for (int i = 0; i < 16; i++)
        {
            GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sp.name = i == 0 ? "CueBall" : ("Ball_" + i);
            Collider c = sp.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);
            sp.transform.SetParent(holder.transform, false);
            sp.transform.localScale = Vector3.one * diam;

            Renderer r = sp.GetComponent<Renderer>();
            r.sharedMaterial = BilliardModels.GetBallMaterial(i);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;

            BallState bs = new BallState
            {
                number = i,
                visual = sp.transform,
                pos = initPos[i],
                vel = Vector2.zero,
                pocketed = false,
                sinking = false
            };
            Balls.Add(bs);
            SyncBallVisual(bs, Vector2.zero);
        }
        AreBallsMoving = false;
        cueBallRespawnAt = -1f;
    }

    public void ResetRack()
    {
        Vector2[] initPos = BilliardModels.GetInitialRackPositions();
        PocketedNumbers.Clear();
        cueBallRespawnAt = -1f;
        for (int i = 0; i < Balls.Count && i < initPos.Length; i++)
        {
            BallState b = Balls[i];
            b.pos = initPos[i];
            b.vel = Vector2.zero;
            b.pocketed = false;
            b.sinking = false;
            b.sinkTime = 0f;
            if (b.visual != null)
            {
                b.visual.gameObject.SetActive(true);
                b.visual.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
            }
            SyncBallVisual(b, Vector2.zero);
        }
        AreBallsMoving = false;
        PlaySfx(clipBallClack, 0.55f);
        SetEvent("Пирамида собрана заново");
    }

    public BallState GetCueBall()
    {
        return Balls.Count > 0 ? Balls[0] : null;
    }

    public Vector3 GetBallWorldPosition(BallState b)
    {
        return transform.TransformPoint(new Vector3(b.pos.x, BilliardModels.ClothY + BilliardModels.BallRadius, b.pos.y));
    }

    public float GetWorldBallRadius()
    {
        return BilliardModels.BallRadius * Mathf.Abs(transform.lossyScale.x);
    }

    public bool StrikeBall(int ballIndex, Vector3 worldAimDir, float power01)
    {
        if (ballIndex < 0 || ballIndex >= Balls.Count) return false;
        BallState b = Balls[ballIndex];
        if (b.pocketed || b.sinking) return false;

        Vector3 localDir3 = transform.InverseTransformDirection(worldAimDir);
        Vector2 dir = new Vector2(localDir3.x, localDir3.z);
        if (dir.sqrMagnitude < 1e-5f) return false;
        dir.Normalize();

        float p = Mathf.Clamp01(power01);
        float speed = Mathf.Lerp(MinShotSpeed, MaxShotSpeed, p * p * 0.45f + p * 0.55f);
        b.vel = dir * speed;
        AreBallsMoving = true;

        EnsureAudio();
        PlaySfx(clipCueHit, Mathf.Lerp(0.32f, 1.0f, p), 0.05f);
        return true;
    }

    // Аналитический расчёт луча прицеливания по сукну (точное попадание в первый шар или борт)
    public bool ComputeAimPreview(int shooterIndex, Vector3 worldAimDir,
        out Vector3 startWorld, out Vector3 hitWorld, out bool hitObjectBall,
        out Vector3 targetBallWorld, out Vector3 targetDirWorld)
    {
        startWorld = hitWorld = targetBallWorld = targetDirWorld = Vector3.zero;
        hitObjectBall = false;
        if (shooterIndex < 0 || shooterIndex >= Balls.Count) return false;

        BallState shooter = Balls[shooterIndex];
        if (shooter.pocketed || shooter.sinking) return false;

        Vector3 localDir3 = transform.InverseTransformDirection(worldAimDir);
        Vector2 dir = new Vector2(localDir3.x, localDir3.z);
        if (dir.sqrMagnitude < 1e-5f) return false;
        dir.Normalize();

        Vector2 o = shooter.pos;
        float r = BilliardModels.BallRadius;
        float bestT = 100f;
        BallState hitBall = null;

        // 1. Пересечение с ближайшим бортом
        float maxX = BilliardModels.HalfW - r;
        float maxZ = BilliardModels.HalfL - r;
        if (Mathf.Abs(dir.x) > 1e-5f)
        {
            float tx = ((dir.x > 0f ? maxX : -maxX) - o.x) / dir.x;
            if (tx > 0f && tx < bestT) bestT = tx;
        }
        if (Mathf.Abs(dir.y) > 1e-5f)
        {
            float tz = ((dir.y > 0f ? maxZ : -maxZ) - o.y) / dir.y;
            if (tz > 0f && tz < bestT) bestT = tz;
        }

        // 2. Пересечение окружности радиуса 2*R с каждым другим шаром
        float hitDist = r * 2f;
        float hitDist2 = hitDist * hitDist;
        for (int i = 0; i < Balls.Count; i++)
        {
            if (i == shooterIndex) continue;
            BallState other = Balls[i];
            if (other.pocketed || other.sinking) continue;

            Vector2 toOther = other.pos - o;
            float proj = Vector2.Dot(toOther, dir);
            if (proj <= 0f) continue;

            float perp2 = toOther.sqrMagnitude - proj * proj;
            if (perp2 >= hitDist2) continue;

            float tHit = proj - Mathf.Sqrt(Mathf.Max(0f, hitDist2 - perp2));
            if (tHit > 0.001f && tHit < bestT)
            {
                bestT = tHit;
                hitBall = other;
            }
        }

        float y = BilliardModels.ClothY + r;
        Vector2 hitPos = o + dir * bestT;
        startWorld = transform.TransformPoint(new Vector3(o.x, y, o.y));
        hitWorld = transform.TransformPoint(new Vector3(hitPos.x, y, hitPos.y));

        if (hitBall != null)
        {
            hitObjectBall = true;
            targetBallWorld = transform.TransformPoint(new Vector3(hitBall.pos.x, y, hitBall.pos.y));
            Vector2 pushLocal = (hitBall.pos - hitPos).normalized;
            targetDirWorld = transform.TransformDirection(new Vector3(pushLocal.x, 0f, pushLocal.y)).normalized;
        }

        return true;
    }

    void Update()
    {
        if (Balls.Count == 0) return;

        // Автовозврат битка после фола, когда остальные шары остановились
        if (cueBallRespawnAt > 0f && Time.time >= cueBallRespawnAt && !AreBallsMoving)
        {
            RespawnCueBall();
            cueBallRespawnAt = -1f;
        }

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        float subDt = dt / SubSteps;
        bool anyActive = false;

        for (int step = 0; step < SubSteps; step++)
        {
            if (SimulateSubStep(subDt))
                anyActive = true;
        }

        // Плавная анимация падения шаров в лузы
        for (int i = 0; i < Balls.Count; i++)
        {
            BallState b = Balls[i];
            if (!b.sinking) continue;
            anyActive = true;
            b.sinkTime += dt;
            float t = Mathf.Clamp01(b.sinkTime / 0.28f);
            b.pos = Vector2.Lerp(b.pos, b.sinkTarget, dt * 14f);
            float dropY = BilliardModels.ClothY + BilliardModels.BallRadius - t * t * 0.42f;
            if (b.visual != null)
                b.visual.localPosition = new Vector3(b.pos.x, dropY, b.pos.y);

            if (t >= 1f)
            {
                b.sinking = false;
                b.pocketed = true;
                b.vel = Vector2.zero;
                if (b.visual != null) b.visual.gameObject.SetActive(false);

                if (b.number == 0)
                {
                    cueBallRespawnAt = Time.time + 0.7f;
                    SetEvent("Фол: биток в лузе — вернётся на стол");
                }
                else
                {
                    if (!PocketedNumbers.Contains(b.number)) PocketedNumbers.Add(b.number);
                    if (PocketedNumbers.Count >= 15)
                        SetEvent("Все 15 шаров забиты! Нажмите R для новой партии.");
                    else
                        SetEvent("Шар №" + b.number + " в лузе! (" + PocketedNumbers.Count + " / 15)");
                }
            }
        }

        AreBallsMoving = anyActive;
    }

    bool SimulateSubStep(float dt)
    {
        float r = BilliardModels.BallRadius;
        float minDist = r * 2f;
        float minDist2 = minDist * minDist;
        float maxX = BilliardModels.HalfW - r;
        float maxZ = BilliardModels.HalfL - r;
        float pocketCaptureR = BilliardModels.PocketRadius * 0.92f;
        float pocketCaptureR2 = pocketCaptureR * pocketCaptureR;
        bool moving = false;

        // 1. Интегрируем положение, трение и 3D-вращение
        for (int i = 0; i < Balls.Count; i++)
        {
            BallState b = Balls[i];
            if (b.pocketed || b.sinking) continue;

            float speed = b.vel.magnitude;
            if (speed > 1e-4f)
            {
                Vector2 disp = b.vel * dt;
                b.pos += disp;

                float newSpeed = speed * Mathf.Exp(-RollingDrag * dt) - LinearFriction * dt;
                if (newSpeed <= StopSpeed)
                    b.vel = Vector2.zero;
                else
                    b.vel = b.vel * (newSpeed / speed);

                if (b.vel.sqrMagnitude > 0f) moving = true;
                SyncBallVisual(b, disp);
            }
        }

        // 2. Проверка попадания в 6 луз
        for (int i = 0; i < Balls.Count; i++)
        {
            BallState b = Balls[i];
            if (b.pocketed || b.sinking) continue;

            for (int p = 0; p < pocketCenters.Length; p++)
            {
                Vector2 diff = b.pos - pocketCenters[p];
                if (diff.sqrMagnitude < pocketCaptureR2)
                {
                    b.sinking = true;
                    b.sinkTime = 0f;
                    b.sinkTarget = pocketCenters[p];
                    b.vel *= 0.25f;
                    PlaySfx(clipPocket, 0.72f, 0.08f);
                    moving = true;
                    break;
                }
            }
        }

        // 3. Отскок от бортов (кроме створов 6 луз)
        float cornerOpening = BilliardModels.PocketRadius * 1.04f;
        float sideOpening = BilliardModels.PocketRadius * 0.96f;

        for (int i = 0; i < Balls.Count; i++)
        {
            BallState b = Balls[i];
            if (b.pocketed || b.sinking) continue;

            bool nearSidePocket = Mathf.Abs(b.pos.y) < sideOpening;
            bool nearCornerZ = Mathf.Abs(b.pos.y) > (BilliardModels.HalfL - cornerOpening);
            bool nearCornerX = Mathf.Abs(b.pos.x) > (BilliardModels.HalfW - cornerOpening);

            if (!nearSidePocket && !nearCornerZ)
            {
                if (b.pos.x > maxX)
                {
                    b.pos.x = maxX;
                    if (b.vel.x > 0f)
                    {
                        float imp = Mathf.Abs(b.vel.x);
                        b.vel.x = -b.vel.x * CushionRestitution;
                        if (imp > 0.6f) PlaySfx(clipCushion, Mathf.Clamp01(imp / 10f) * 0.65f);
                    }
                }
                else if (b.pos.x < -maxX)
                {
                    b.pos.x = -maxX;
                    if (b.vel.x < 0f)
                    {
                        float imp = Mathf.Abs(b.vel.x);
                        b.vel.x = -b.vel.x * CushionRestitution;
                        if (imp > 0.6f) PlaySfx(clipCushion, Mathf.Clamp01(imp / 10f) * 0.65f);
                    }
                }
            }

            if (!nearCornerX)
            {
                if (b.pos.y > maxZ)
                {
                    b.pos.y = maxZ;
                    if (b.vel.y > 0f)
                    {
                        float imp = Mathf.Abs(b.vel.y);
                        b.vel.y = -b.vel.y * CushionRestitution;
                        if (imp > 0.6f) PlaySfx(clipCushion, Mathf.Clamp01(imp / 10f) * 0.65f);
                    }
                }
                else if (b.pos.y < -maxZ)
                {
                    b.pos.y = -maxZ;
                    if (b.vel.y < 0f)
                    {
                        float imp = Mathf.Abs(b.vel.y);
                        b.vel.y = -b.vel.y * CushionRestitution;
                        if (imp > 0.6f) PlaySfx(clipCushion, Mathf.Clamp01(imp / 10f) * 0.65f);
                    }
                }
            }

            // Страховочный внешний ограничитель, чтобы шар никогда не вылетел за борт
            b.pos.x = Mathf.Clamp(b.pos.x, -BilliardModels.HalfW - 0.08f, BilliardModels.HalfW + 0.08f);
            b.pos.y = Mathf.Clamp(b.pos.y, -BilliardModels.HalfL - 0.08f, BilliardModels.HalfL + 0.08f);
        }

        // 4. Попарные упругие столкновения всех 16 шаров
        for (int i = 0; i < Balls.Count; i++)
        {
            BallState a = Balls[i];
            if (a.pocketed || a.sinking) continue;

            for (int j = i + 1; j < Balls.Count; j++)
            {
                BallState b = Balls[j];
                if (b.pocketed || b.sinking) continue;

                Vector2 delta = b.pos - a.pos;
                float d2 = delta.sqrMagnitude;
                if (d2 >= minDist2 || d2 < 1e-8f) continue;

                float dist = Mathf.Sqrt(d2);
                Vector2 normal = delta / dist;

                // Выталкиваем шары из перекрытия
                float overlap = (minDist - dist) * 0.502f;
                a.pos -= normal * overlap;
                b.pos += normal * overlap;

                // Упругий обмен импульсом вдоль нормали
                Vector2 relVel = b.vel - a.vel;
                float velAlongNormal = Vector2.Dot(relVel, normal);
                if (velAlongNormal < 0f)
                {
                    float impulse = -(1f + BallRestitution) * velAlongNormal * 0.5f;
                    a.vel -= normal * impulse;
                    b.vel += normal * impulse;
                    moving = true;

                    float impact = -velAlongNormal;
                    if (impact > 0.35f)
                        PlaySfx(clipBallClack, Mathf.Clamp01(impact / 11f) * 0.85f, 0.09f);
                }
            }
        }

        return moving;
    }

    void SyncBallVisual(BallState b, Vector2 disp)
    {
        if (b.visual == null) return;
        b.visual.localPosition = new Vector3(b.pos.x, BilliardModels.ClothY + BilliardModels.BallRadius, b.pos.y);

        float dist = disp.magnitude;
        if (dist > 1e-5f)
        {
            // Ось истинного качения: cross(up, direction)
            Vector3 moveDir = new Vector3(disp.x, 0f, disp.y) / dist;
            Vector3 rollAxis = Vector3.Cross(Vector3.up, moveDir);
            float angleDeg = (dist / BilliardModels.BallRadius) * Mathf.Rad2Deg;
            b.visual.localRotation = Quaternion.AngleAxis(angleDeg, rollAxis) * b.visual.localRotation;
        }
    }

    void RespawnCueBall()
    {
        BallState cue = GetCueBall();
        if (cue == null) return;

        Vector2 spot = new Vector2(0f, -BilliardModels.HalfL * 0.52f);
        float safeDist2 = (BilliardModels.BallRadius * 2.3f) * (BilliardModels.BallRadius * 2.3f);

        // Если точка дома занята другим шаром — аккуратно смещаем биток вбок
        for (int attempt = 0; attempt < 16; attempt++)
        {
            bool blocked = false;
            for (int i = 1; i < Balls.Count; i++)
            {
                if (Balls[i].pocketed || Balls[i].sinking) continue;
                if ((Balls[i].pos - spot).sqrMagnitude < safeDist2) { blocked = true; break; }
            }
            if (!blocked) break;
            float sign = (attempt % 2 == 0) ? 1f : -1f;
            spot.x = sign * ((attempt / 2 + 1) * BilliardModels.BallRadius * 2.4f);
            spot.x = Mathf.Clamp(spot.x, -BilliardModels.HalfW + 0.3f, BilliardModels.HalfW - 0.3f);
        }

        cue.pos = spot;
        cue.vel = Vector2.zero;
        cue.pocketed = false;
        cue.sinking = false;
        if (cue.visual != null) cue.visual.gameObject.SetActive(true);
        SyncBallVisual(cue, Vector2.zero);
    }

    void SetEvent(string msg)
    {
        LastEventMessage = msg;
        LastEventUntil = Time.unscaledTime + 3.2f;
    }
}
