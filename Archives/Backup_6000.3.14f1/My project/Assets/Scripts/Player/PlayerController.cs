using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum MoveState { Idle, Crouch, Walk, Run }

/// <summary>
/// Déplacement à la 1re personne : marche (défaut), course (Maj maintenue, consomme l'endurance),
/// accroupi (Ctrl ou C), saut, boost de vitesse et bruit des pas (accroupi < marche < course).
/// Pas de sprint pour le joueur (réservé au monstre).
/// Les touches sont lues par position physique : WASD sur un clavier QWERTY
/// = ZQSD sur un clavier AZERTY, sans rien changer.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("La caméra du joueur (enfant de ce GameObject)")]
    [SerializeField] private Transform cameraTransform;

    [Header("Vitesses (mètres / seconde)")]
    [SerializeField] private float crouchSpeed = 1.5f;
    [SerializeField] private float walkSpeed = 2.5f;
    [SerializeField] private float runSpeed = 5f;
    [SerializeField] private float gravity = -20f;

    [Header("Souris")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float maxLookAngle = 85f;

    [Header("Endurance (course)")]
    [Tooltip("Secondes de course possibles avec l'endurance pleine")]
    [SerializeField] private float maxStamina = 5f;
    [SerializeField] private float staminaRegenPerSecond = 1f;
    [Tooltip("Délai avant que l'endurance remonte après avoir couru")]
    [SerializeField] private float staminaRegenDelay = 1f;

    [Header("Accroupi (Ctrl ou C)")]
    [SerializeField] private float standHeight = 1.8f;
    [SerializeField] private float crouchHeight = 1.0f;
    [SerializeField] private float cameraStandY = 1.6f;
    [SerializeField] private float cameraCrouchY = 0.85f;
    [SerializeField] private float crouchTransitionSpeed = 8f;

    [Header("Bruit des pas (rayon en mètres, 0 = silencieux)")]
    [SerializeField] private float crouchNoiseRadius = 0f;
    [SerializeField] private float walkNoiseRadius = 3f;
    [SerializeField] private float runNoiseRadius = 14f;
    [SerializeField] private float walkStepInterval = 0.55f;
    [SerializeField] private float runStepInterval = 0.32f;

    [Header("Saut (Espace)")]
    [Tooltip("Hauteur du saut en mètres")]
    [SerializeField] private float jumpHeight = 1f;
    [Tooltip("Endurance consommée par saut (en secondes de course)")]
    [SerializeField] private float jumpStaminaCost = 0.6f;
    [Tooltip("Petit bruit au moment de sauter")]
    [SerializeField] private float jumpNoiseRadius = 2f;
    [Tooltip("Bruit maximum à la réception (une chute haute fait plus de bruit)")]
    [SerializeField] private float landNoiseRadius = 7f;

    [Header("Sons de pas (optionnel : sinon, sons synthétisés)")]
    [SerializeField] private AudioSource footstepSource;
    [SerializeField] private AudioClip[] footstepClips;

    private CharacterController controller;
    private float pitch;
    private float verticalVelocity;
    private float stamina;
    private float staminaRegenTimer;
    private float stepTimer;
    private bool isCrouching;
    private bool exhausted;
    private float boostMultiplier = 1f;
    private float boostTimer;
    private float slowMultiplier = 1f;
    private float slowTimer;
    private float airTime;
    private float fallSpeed;
    private float noRunTimer;

    public MoveState State { get; private set; }
    public bool IsCrouching => isCrouching;
    public float Stamina01 => maxStamina > 0f ? stamina / maxStamina : 0f;
    public bool IsBoosted => boostTimer > 0f;
    /// <summary>Faux pendant "Jambes lourdes" (coffre piégé) ou après avoir marché sur une mine.</summary>
    public bool CanRun => noRunTimer <= 0f;

    /// <summary>Mettre à false pour bloquer le joueur (cinématique, mort, menu...).</summary>
    public bool CanMove { get; set; } = true;

    /// <summary>Appelé à chaque pas (pour des sons, des effets de caméra...).</summary>
    public event Action<MoveState> OnFootstep;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        stamina = maxStamina;
        mouseSensitivity *= GameSettings.Sensitivity;
        SetControllerHeight(standHeight);

        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (cameraTransform == null)
        {
            Debug.LogError("PlayerController : aucune caméra assignée.", this);
            enabled = false;
        }
    }

    private void Start()
    {
        LockCursor(true);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
            LockCursor(Cursor.lockState != CursorLockMode.Locked);

        if (CanMove && GameInput.Allowed)
            Look(mouse.delta.ReadValue());

        // Caché (armoire, lit) : le CharacterController est désactivé, on ne bouge pas
        if (!controller.enabled) return;

        HandleCrouch(CanMove && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed));
        Move(kb);
        UpdateBoost();
    }

    private void Look(Vector2 delta)
    {
        transform.Rotate(Vector3.up * (delta.x * mouseSensitivity));
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -maxLookAngle, maxLookAngle);
        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void HandleCrouch(bool wantsCrouch)
    {
        if (wantsCrouch) isCrouching = true;
        else if (isCrouching && CanStandUp()) isCrouching = false;

        float targetHeight = isCrouching ? crouchHeight : standHeight;
        SetControllerHeight(Mathf.MoveTowards(controller.height, targetHeight, crouchTransitionSpeed * Time.deltaTime));

        Vector3 camPos = cameraTransform.localPosition;
        camPos.y = Mathf.Lerp(camPos.y, isCrouching ? cameraCrouchY : cameraStandY, crouchTransitionSpeed * Time.deltaTime);
        cameraTransform.localPosition = camPos;
    }

    private bool CanStandUp()
    {
        float radius = controller.radius * 0.9f;
        Vector3 origin = transform.position + Vector3.up * (controller.height - radius);
        float distance = standHeight - controller.height + 0.05f;
        return !Physics.SphereCast(origin, radius, Vector3.up, out _, distance, ~0, QueryTriggerInteraction.Ignore);
    }

    private void Move(Keyboard kb)
    {
        Vector2 input = Vector2.zero;
        if (CanMove)
        {
            if (kb.wKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;
        }
        input = Vector2.ClampMagnitude(input, 1f);
        bool moving = input.sqrMagnitude > 0.01f;

        // Course (Maj maintenue) : vers l'avant, pas accroupi, et avec de l'endurance.
        bool wantsRun = CanMove && CanRun && kb.leftShiftKey.isPressed && moving && !isCrouching && input.y > 0f;
        if (exhausted && stamina >= maxStamina * 0.3f) exhausted = false;
        bool running = wantsRun && !exhausted && stamina > 0f;

        UpdateStamina(running);

        if (!moving) State = MoveState.Idle;
        else if (isCrouching) State = MoveState.Crouch;
        else if (running) State = MoveState.Run;
        else State = MoveState.Walk;

        float speed;
        switch (State)
        {
            case MoveState.Crouch: speed = crouchSpeed; break;
            case MoveState.Run: speed = runSpeed; break;
            default: speed = walkSpeed; break;
        }
        speed *= boostMultiplier * slowMultiplier;

        Vector3 velocity = (transform.right * input.x + transform.forward * input.y) * speed;

        bool wasGrounded = controller.isGrounded;
        if (wasGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        if (wasGrounded && CanMove && kb.spaceKey.wasPressedThisFrame) TryJump();

        verticalVelocity += gravity * Time.deltaTime;
        velocity.y = verticalVelocity;

        controller.Move(velocity * Time.deltaTime);

        HandleLanding();
        HandleFootsteps();
    }

    private void TryJump()
    {
        if (isCrouching || exhausted) return;

        verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
        stamina = Mathf.Max(0f, stamina - jumpStaminaCost);
        staminaRegenTimer = staminaRegenDelay;
        if (stamina <= 0f) exhausted = true;

        NoiseSystem.MakeNoise(transform.position, jumpNoiseRadius, gameObject);
        SoundManager.Play(Sfx.Jump, transform.position + Vector3.up * 1.5f, 0.5f, 6f);
    }

    /// <summary>Bruit et son de réception, plus forts si on tombe de haut.</summary>
    private void HandleLanding()
    {
        if (!controller.isGrounded)
        {
            airTime += Time.deltaTime;
            fallSpeed = Mathf.Max(fallSpeed, -verticalVelocity);
            return;
        }

        if (airTime > 0.2f)
        {
            float impact = Mathf.Clamp01(fallSpeed / 8f);
            float radius = landNoiseRadius * impact * (isCrouching ? 0.5f : 1f);
            NoiseSystem.MakeNoise(transform.position, radius, gameObject);
            SoundManager.Play(Sfx.Land, transform.position, Mathf.Lerp(0.3f, 1f, impact), 15f);
            stepTimer = 0f;
        }
        airTime = 0f;
        fallSpeed = 0f;
    }

    private void UpdateStamina(bool running)
    {
        if (running)
        {
            stamina -= Time.deltaTime;
            staminaRegenTimer = staminaRegenDelay;
            if (stamina <= 0f)
            {
                stamina = 0f;
                exhausted = true; // il faut récupérer 30 % avant de pouvoir recourir
            }
        }
        else if (staminaRegenTimer > 0f)
        {
            staminaRegenTimer -= Time.deltaTime;
        }
        else
        {
            stamina = Mathf.Min(maxStamina, stamina + staminaRegenPerSecond * Time.deltaTime);
        }
    }

    private void HandleFootsteps()
    {
        if (State == MoveState.Idle || !controller.isGrounded)
        {
            stepTimer = 0f;
            return;
        }

        float interval, radius;
        switch (State)
        {
            case MoveState.Run: interval = runStepInterval; radius = runNoiseRadius; break;
            case MoveState.Crouch: interval = walkStepInterval * 1.4f; radius = crouchNoiseRadius; break;
            default: interval = walkStepInterval; radius = walkNoiseRadius; break;
        }

        stepTimer += Time.deltaTime;
        if (stepTimer < interval) return;
        stepTimer = 0f;

        NoiseSystem.MakeNoise(transform.position, radius, gameObject);
        PlayFootstepSound();
        OnFootstep?.Invoke(State);
    }

    private void PlayFootstepSound()
    {
        float volume = State == MoveState.Run ? 1f : State == MoveState.Crouch ? 0.18f : 0.5f;
        if (footstepSource != null && footstepClips != null && footstepClips.Length > 0)
            footstepSource.PlayOneShot(footstepClips[UnityEngine.Random.Range(0, footstepClips.Length)], volume);
        else
            SoundManager.Play(Sfx.Footstep, transform.position, volume, 12f, 0.1f);
    }

    /// <summary>Boost de vitesse : multiplie la vitesse pendant "duration" secondes et remplit l'endurance.</summary>
    public void ApplySpeedBoost(float multiplier, float duration)
    {
        boostMultiplier = Mathf.Max(1f, multiplier);
        boostTimer = duration;
        stamina = maxStamina;
        exhausted = false;
    }

    /// <summary>Ralentit le joueur (piège, blessure...). multiplier 0.25 = 25 % de sa vitesse.</summary>
    public void ApplySlow(float multiplier, float duration)
    {
        slowMultiplier = Mathf.Clamp(multiplier, 0.05f, 1f);
        slowTimer = duration;
    }

    /// <summary>Empêche de courir pendant 'seconds' secondes.</summary>
    public void BlockRun(float seconds)
    {
        noRunTimer = Mathf.Max(noRunTimer, seconds);
    }

    private void UpdateBoost()
    {
        if (noRunTimer > 0f) noRunTimer -= Time.deltaTime;

        if (boostTimer > 0f)
        {
            boostTimer -= Time.deltaTime;
            if (boostTimer <= 0f) boostMultiplier = 1f;
        }

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f) slowMultiplier = 1f;
        }
    }

    private void SetControllerHeight(float height)
    {
        controller.height = height;
        controller.center = Vector3.up * (height / 2f);
    }

    public static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
