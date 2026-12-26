using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// Простой контроллер от первого лица: ходьба WASD, обзор мышью, Shift - бег, Ctrl - присед, Пробел - прыжок.
// Повесить на объект Player (с компонентом Character Controller).
// Камера (Main Camera) должна быть дочерним объектом Player.
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("Ссылки")]
    public Transform cameraTransform;

    [Header("Настройки")]
    public float walkSpeed = 4f;
    public float runSpeed = 7f;
    public float crouchSpeedMultiplier = 0.45f;
    public float crouchHeight = 1.22f;          // высота CharacterController в приседе (стоя 2.0)
    public float crouchCameraLocalY = 0.12f;    // высота глаз в приседе (~2.8 м в мире — ровно над сукном бильярда)
    public float crouchTransitionSpeed = 10f;
    public float mouseSensitivity = 2f;
    public float gravity = -20f;
    public float jumpHeight = 1.2f;      // высота прыжка в метрах
    public bool autoStepStairs = true;   // плавный подъём и автопрыжок на ступеньках

    public bool IsCrouching { get; private set; }
    public bool IsFreeFly { get; private set; }
    public float CurrentMoveSpeed { get; private set; }
    public static System.Func<bool> ExternalModalCheck;
    public static System.Func<bool> ExternalPointerOverUI;

    public void SetFreeFly(bool enabled)
    {
        IsFreeFly = enabled;
        verticalVelocity = 0f;
        if (controller != null)
            controller.enabled = !enabled;
    }

    private CharacterController controller;
    private float verticalVelocity;
    private float cameraPitch;
    private float standHeight;
    private Vector3 standCenter;
    private float standCameraLocalY;
    private float crouchBlend;
    private float lastGroundedTime;
    private float autoJumpCooldown;
    private static readonly RaycastHit[] stepHitBuf = new RaycastHit[16];
    private readonly List<GameObject> modalWindows = new List<GameObject>();

    private static readonly string[] ModalWindowNames =
    {
        "WindowLogin", "WindowRegister", "WindowForgot",
        "WindowCode", "WindowModer", "WindowAdmin"
    };

    void Start()
    {
        controller = GetComponent<CharacterController>();
        standHeight = controller.height;
        standCenter = controller.center;
        standCameraLocalY = cameraTransform != null ? cameraTransform.localPosition.y : 0.7f;
        // Увеличиваем допуск наклона и шага ступеньки, чтобы персонаж не застревал на лестницах (в т.ч. AI/замковых)
        controller.slopeLimit = Mathf.Max(controller.slopeLimit, 62f);
        UpdateStepOffsetForCurrentHeight();
        if (GetComponent<BilliardPlayerController>() == null)
            gameObject.AddComponent<BilliardPlayerController>();
        CacheModalWindows();
        LockCursor(true);
    }

    void UpdateStepOffsetForCurrentHeight()
    {
        if (controller == null) return;
        float sy = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
        float worldH = controller.height * sy;
        // Unity требует stepOffset <= height + skinWidth*2; держим комфортный шаг ~32% от роста
        controller.stepOffset = Mathf.Clamp(worldH * 0.32f, 0.35f, Mathf.Min(0.75f, worldH * 0.46f));
    }

    void CacheModalWindows()
    {
        modalWindows.Clear();
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        Transform root = canvas.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            for (int k = 0; k < ModalWindowNames.Length; k++)
            {
                if (child.name == ModalWindowNames[k])
                {
                    modalWindows.Add(child.gameObject);
                    break;
                }
            }
        }
    }

    bool IsAnyModalOpen()
    {
        if (ExternalModalCheck != null && ExternalModalCheck())
            return true;
        for (int i = 0; i < modalWindows.Count; i++)
        {
            if (modalWindows[i] != null && modalWindows[i].activeInHierarchy)
                return true;
        }
        return false;
    }

    void Update()
    {
        if (ServerLoadingUI.IsFullCoverActive)
        {
            CurrentMoveSpeed = 0f;
            return;
        }

        // Пока открыто любое окно входа/регистрации/кода/ЛК, курсор свободен и камера не вращается
        if (IsAnyModalOpen())
        {
            if (Cursor.lockState == CursorLockMode.Locked || !Cursor.visible) LockCursor(false);
            return;
        }

        // Esc - освободить курсор, клик - снова захватить
        if (Input.GetKeyDown(KeyCode.Escape)
            && MuseumAppUI.LastModalClosedAtFrame != Time.frameCount
            && Interactor.AnyLastClosedAtFrame != Time.frameCount)
            LockCursor(false);
        if (Input.GetMouseButtonDown(0) && (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
            && !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            && !(ExternalPointerOverUI != null && ExternalPointerOverUI())) LockCursor(true);

        if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            CurrentMoveSpeed = 0f;
            return;
        }

        Look();
        if (IsFreeFly)
        {
            MoveFreeFly();
        }
        else
        {
            UpdateCrouch();
            Move();
        }
    }

    void MoveFreeFly()
    {
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");
        float y = (Input.GetKey(KeyCode.Space) ? 1f : 0f)
                - ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) ? 1f : 0f);

        float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed * 3.0f : walkSpeed * 2.2f;
        Vector3 dir = (cameraTransform != null ? cameraTransform.forward : transform.forward) * z
                    + transform.right * x
                    + Vector3.up * y;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        Vector3 delta = dir * speed * Time.deltaTime;
        transform.position += delta;
        CurrentMoveSpeed = dir.magnitude * speed;
    }

    void UpdateCrouch()
    {
        bool wantCrouch = (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            && !(RoomEditor.Active && Input.GetKey(KeyCode.S));
        IsCrouching = wantCrouch;

        float target = wantCrouch ? 1f : 0f;
        crouchBlend = Mathf.MoveTowards(crouchBlend, target, Time.deltaTime * crouchTransitionSpeed);

        float curH = Mathf.Lerp(standHeight, crouchHeight, crouchBlend);
        controller.height = curH;
        UpdateStepOffsetForCurrentHeight();
        // Опорная точка ног (низ капсулы) остаётся строго на полу — нет рывков и проваливания
        controller.center = new Vector3(
            standCenter.x,
            standCenter.y - (standHeight - curH) * 0.5f,
            standCenter.z);

        if (cameraTransform != null)
        {
            Vector3 lp = cameraTransform.localPosition;
            lp.y = Mathf.Lerp(standCameraLocalY, crouchCameraLocalY, crouchBlend);
            cameraTransform.localPosition = lp;
        }
    }

    void Look()
    {
        float mx = Input.GetAxis("Mouse X") * mouseSensitivity;
        float my = Input.GetAxis("Mouse Y") * mouseSensitivity;

        transform.Rotate(0f, mx, 0f);

        cameraPitch = Mathf.Clamp(cameraPitch - my, -85f, 85f);
        cameraTransform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    void Move()
    {
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");
        float speed;
        if (IsCrouching)
            speed = walkSpeed * crouchSpeedMultiplier;
        else
            speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;

        Vector3 horizontal = (transform.right * x + transform.forward * z);
        if (horizontal.sqrMagnitude > 1f) horizontal.Normalize();
        Vector3 move = horizontal * speed;
        CurrentMoveSpeed = new Vector2(move.x, move.z).magnitude;

        if (controller.isGrounded)
        {
            lastGroundedTime = Time.time;
            if (verticalVelocity < 0f) verticalVelocity = -2f;
        }

        if (autoJumpCooldown > 0f)
            autoJumpCooldown -= Time.deltaTime;

        // Прыжок: только когда стоим на земле и не в приседе
        if (controller.isGrounded && !IsCrouching && Input.GetButtonDown("Jump"))
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        Vector3 posBefore = transform.position;
        CollisionFlags flags = controller.Move(move * Time.deltaTime);

        if (autoStepStairs && !IsCrouching && horizontal.sqrMagnitude > 0.04f)
            TryAutoStepOrJumpStairs(posBefore, horizontal, speed, flags);
    }

    // Помогает плавно забираться на неровные ступеньки и пороги (особенно в 3D-замках и AI-моделях):
    // невысокие ступеньки перешагивает плавно, высокие — автоматически подпрыгивает (не срабатывает на глухих стенах).
    void TryAutoStepOrJumpStairs(Vector3 posBefore, Vector3 horizontalInput, float speed, CollisionFlags flags)
    {
        bool nearGround = controller.isGrounded || (Time.time - lastGroundedTime) < 0.14f;
        if (!nearGround) return;

        Vector3 actualHoriz = transform.position - posBefore;
        actualHoriz.y = 0f;
        float desiredDist = horizontalInput.magnitude * speed * Time.deltaTime;
        bool stalled = ((flags & CollisionFlags.Sides) != 0)
            || (desiredDist > 0.004f && actualHoriz.magnitude < desiredDist * 0.45f);
        if (!stalled) return;

        Vector3 moveDir = new Vector3(horizontalInput.x, 0f, horizontalInput.z).normalized;
        float sy = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
        float sxz = Mathf.Max(0.1f, Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)));
        float worldH = controller.height * sy;
        float worldR = controller.radius * sxz;
        Vector3 worldCenter = transform.TransformPoint(controller.center);
        float feetY = worldCenter.y - worldH * 0.5f;

        float maxClimbH = Mathf.Clamp(worldH * 0.48f, 0.85f, 1.35f);
        float smoothStepH = Mathf.Clamp(worldH * 0.28f, 0.48f, 0.72f);

        // Ищем поверхность ступеньки прямо впереди на дистанции чуть дальше радиуса игрока
        for (int p = 0; p < 2; p++)
        {
            float dist = p == 0 ? (worldR + 0.18f) : (worldR + 0.46f);
            Vector3 probeTop = new Vector3(worldCenter.x, feetY + maxClimbH + 0.25f, worldCenter.z) + moveDir * dist;
            if (!RaycastIgnoreSelf(probeTop, Vector3.down, maxClimbH + 0.35f, out RaycastHit topHit))
                continue;

            // Поверхность должна быть проходимой (не отвесная стена)
            if (topHit.normal.y < 0.38f) continue;

            float dy = topHit.point.y - feetY;
            if (dy < 0.05f || dy > maxClimbH) continue;

            // Проверяем, что выше ступеньки свободно (нет стены перед грудью и головой)
            float checkDist = dist + worldR * 0.45f;
            Vector3 chestOrigin = new Vector3(worldCenter.x, topHit.point.y + worldH * 0.38f, worldCenter.z);
            Vector3 headOrigin = new Vector3(worldCenter.x, topHit.point.y + worldH * 0.86f, worldCenter.z);
            if (RaycastIgnoreSelf(chestOrigin, moveDir, checkDist, out _) ||
                RaycastIgnoreSelf(headOrigin, moveDir, checkDist, out _))
                continue;

            if (dy <= smoothStepH)
            {
                // Плавный подъём на ступеньку без резкого рывка камеры
                float lift = Mathf.Min(dy + 0.07f, Mathf.Max(0.14f, speed * Time.deltaTime * 2.2f));
                controller.Move(Vector3.up * lift + moveDir * (speed * Time.deltaTime * 0.75f));
                if (verticalVelocity < 0f) verticalVelocity = 0f;
            }
            else if (autoJumpCooldown <= 0f)
            {
                // Высокая ступенька — аккуратный автопрыжок
                float neededJump = Mathf.Clamp(dy + 0.35f, 0.75f, jumpHeight * 1.15f);
                verticalVelocity = Mathf.Sqrt(neededJump * -2f * gravity);
                controller.Move(Vector3.up * 0.10f + moveDir * 0.06f);
                autoJumpCooldown = 0.22f;
            }
            return;
        }
    }

    bool RaycastIgnoreSelf(Vector3 origin, Vector3 direction, float maxDist, out RaycastHit bestHit)
    {
        bestHit = default;
        int count = Physics.RaycastNonAlloc(origin, direction, stepHitBuf, maxDist, ~0, QueryTriggerInteraction.Ignore);
        float bestD = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            Collider c = stepHitBuf[i].collider;
            if (c == null || c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (stepHitBuf[i].distance < bestD)
            {
                bestD = stepHitBuf[i].distance;
                bestHit = stepHitBuf[i];
                found = true;
            }
        }
        return found;
    }

    void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
