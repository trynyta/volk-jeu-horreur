using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum MoveState { Idle, Crouch, Walk, Run }

/// <summary>
/// Déplacement à la 1re personne : marche (défaut), course (Maj maintenue, sans limite),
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
    [Tooltip("Coop, à terre : vitesse en rampant (09/12/2026)")]
    [SerializeField] private float crawlSpeed = .7f;
    [SerializeField] private float walkSpeed = 2.5f;
    [SerializeField] private float runSpeed = 5f;
    [SerializeField] private float gravity = -20f;

    [Header("Souris")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float maxLookAngle = 85f;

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
    [Tooltip("Petit bruit au moment de sauter")]
    [SerializeField] private float jumpNoiseRadius = 2f;
    [Tooltip("Bruit maximum à la réception (une chute haute fait plus de bruit)")]
    [SerializeField] private float landNoiseRadius = 7f;

    [Header("Sons de pas (optionnel : sinon, sons synthétisés)")]
    [SerializeField] private AudioSource footstepSource;
    [SerializeField] private AudioClip[] footstepClips;

    [Tooltip("Taille du joueur (0,7 = 30 % plus petit)")]
    [SerializeField] private float bodyScale = .7f;

    private CharacterController controller;
    private float pitch;
    private float verticalVelocity;
    private float stepTimer;
    private bool isCrouching;
    private float boostMultiplier = 1f;
    private float boostTimer;
    private float slowMultiplier = 1f;
    private float slowTimer;
    private float airTime;
    private float fallSpeed;
    private float noRunTimer;

    public MoveState State { get; private set; }
    public bool IsCrouching => isCrouching;
    public bool IsBoosted => boostTimer > 0f;
    /// <summary>Faux pendant "Jambes lourdes" (coffre piégé) ou après avoir marché sur une mine.</summary>
    public bool CanRun => noRunTimer <= 0f;

    /// <summary>Mettre à false pour bloquer le joueur (cinématique, mort, menu...).</summary>
    public bool CanMove { get; set; } = true;
    /// <summary>Pris dans un piège : ne peut pas bouger, mais peut encore regarder autour.</summary>
    public bool Rooted { get; set; }


    /// <summary>Le joueur de ce PC (pas le double de l'autre joueur en coop).</summary>
    public static PlayerController Local { get; private set; }
    /// <summary>Coop : mis à vrai par NetGame pendant la création du double de l'autre joueur.</summary>
    public static bool SpawningProxy;
    /// <summary>Coop : ce joueur est le double de l'autre joueur (piloté par le réseau, sans clavier).</summary>
    public bool IsProxy { get; private set; }
    /// <summary>Coop : triche d'invisibilité de l'autre joueur (reçue par le réseau).</summary>
    public bool NetInvisible { get; set; }
    public bool Invisible => IsProxy ? NetInvisible : Cheats.Invisible;
    /// <summary>Coop : à terre (attrapé, en attente d'être relevé) ou mort.</summary>
    public bool Downed { get; set; }
    public bool Dead { get; set; }
    /// <summary>Le monstre ne peut ni le voir ni l'attraper.</summary>
    public bool Untargetable => Downed || Invisible;
    public Transform CameraTransform => cameraTransform;

    /// <summary>Coop : état reçu de l'autre joueur (pour le bruit et l'ouïe du monstre).</summary>
    public void SetNetState(MoveState state, bool crouching) { State = state; isCrouching = crouching; }

    private void Awake()
    {
        IsProxy = SpawningProxy;
        if (!IsProxy) Local = this;
        controller = GetComponent<CharacterController>();
        mouseSensitivity *= GameSettings.Sensitivity;
        transform.localScale = Vector3.one * bodyScale;   // hauteur, largeur et yeux suivent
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
        if (!IsProxy) LockCursor(true);
    }

    private void OnDestroy()
    {
        if (Local == this) Local = null;
    }

    private void Update()
    {
        if (IsProxy) return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        // Échap sur un pavé à code ferme seulement le pavé (pas le menu pause)
        if (kb.escapeKey.wasPressedThisFrame && !CodePanel.IsOpen && CodePanel.ClosedFrame != Time.frameCount)
            LockCursor(Cursor.lockState != CursorLockMode.Locked);

        if (Dead) return;   // coop : mort, la caméra suit le coéquipier (NetGame.Spectate)
        if (Downed)
        {   // coop : à terre, la vue descend au ras du sol ; on peut encore regarder autour (sinon on croit le jeu bloqué)
            Vector3 c = cameraTransform.localPosition;
            c.y = Mathf.Lerp(c.y, .35f, 4f * Time.deltaTime);
            cameraTransform.localPosition = c;
            if (GameInput.Allowed) { Look(mouse.delta.ReadValue()); Crawl(kb); }
            return;
        }

        if ((CanMove || Rooted) && GameInput.Allowed)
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
        float s = transform.localScale.y;
        float radius = controller.radius * 0.9f * s;
        Vector3 origin = transform.position + Vector3.up * (controller.height * s - radius);
        float distance = (standHeight - controller.height) * s + 0.05f;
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

        // Course (Maj maintenue) : vers l'avant, pas accroupi.
        bool running = CanMove && CanRun && kb.leftShiftKey.isPressed && moving && !isCrouching && input.y > 0f;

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

    /// <summary>À terre : on rampe lentement (ZQSD), sans courir ni sauter. Petit bruit de frottement.</summary>
    private void Crawl(Keyboard kb)
    {
        if (!controller.enabled) return;
        Vector2 input = Vector2.zero;
        if (kb.wKey.isPressed) input.y += 1f;
        if (kb.sKey.isPressed) input.y -= .6f;
        if (kb.dKey.isPressed) input.x += .5f;
        if (kb.aKey.isPressed) input.x -= .5f;
        input = Vector2.ClampMagnitude(input, 1f);
        State = input.sqrMagnitude > .01f ? MoveState.Crouch : MoveState.Idle;
        Vector3 v = (transform.right * input.x + transform.forward * input.y) * crawlSpeed;
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        v.y = verticalVelocity;
        controller.Move(v * Time.deltaTime);
    }

    private void TryJump()
    {
        if (isCrouching) return;

        verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);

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
    }

    private void PlayFootstepSound()
    {
        float volume = State == MoveState.Run ? 1f : State == MoveState.Crouch ? 0.18f : 0.5f;
        if (footstepSource != null && footstepClips != null && footstepClips.Length > 0)
            footstepSource.PlayOneShot(footstepClips[UnityEngine.Random.Range(0, footstepClips.Length)], volume);
        else
            SoundManager.Play(SoundManager.StepFor(transform.position), transform.position, volume, 12f, 0.1f);
    }

    /// <summary>Boost de vitesse : multiplie la vitesse pendant "duration" secondes.</summary>
    public void ApplySpeedBoost(float multiplier, float duration)
    {
        boostMultiplier = Mathf.Max(1f, multiplier);
        boostTimer = duration;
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
