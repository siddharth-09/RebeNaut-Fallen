using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Player controller with synchronized animations across the network
/// Works without NetworkAnimator component - uses NetworkVariables instead
/// </summary>
public class SyncedPlayerController : NetworkBehaviour
{
    [Header("Movement Settings")]
    public float speed = 20;
    
    [Header("Player Role")]
    [SerializeField] private PlayerRole playerRole;
    
    [Header("Animation")]
    [SerializeField] private Animator animator;
    
    private Rigidbody2D rb;
    private ClientNetworkTransform _transform;
    private SpriteRenderer spriteRenderer;

    // Network variable to sync the player's role across all clients
    private NetworkVariable<PlayerRole> networkRole = new NetworkVariable<PlayerRole>(
        PlayerRole.None, 
        NetworkVariableReadPermission.Everyone, 
        NetworkVariableWritePermission.Server);

    // Network variables to sync animation state
    private NetworkVariable<bool> networkIsMoving = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private NetworkVariable<float> networkHorizontal = new NetworkVariable<float>(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private NetworkVariable<float> networkVertical = new NetworkVariable<float>(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    private NetworkVariable<bool> networkFlipX = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    public PlayerRole Role => networkRole.Value;

    // Animation parameter names (must match your Animator parameters)
    private readonly string ANIM_SPEED = "Speed";
    private readonly string ANIM_HORIZONTAL = "Horizontal";
    private readonly string ANIM_VERTICAL = "Vertical";
    private readonly string ANIM_IS_MOVING = "IsMoving";
    private readonly string ANIM_ATTACK = "Attack";

    private Vector2 movement;
    private Vector2 lastMovement;

    private void Awake()
    {
        // Get or add animator component
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
    }

    private void Start()
    {
        _transform = GetComponent<ClientNetworkTransform>();
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        
        // Subscribe to role changes
        networkRole.OnValueChanged += OnRoleChanged;
        
        // Subscribe to animation state changes
        networkIsMoving.OnValueChanged += OnIsMovingChanged;
        networkHorizontal.OnValueChanged += OnHorizontalChanged;
        networkVertical.OnValueChanged += OnVerticalChanged;
        networkFlipX.OnValueChanged += OnFlipXChanged;
        
        // Apply initial role appearance
        if (networkRole.Value != PlayerRole.None)
        {
            ApplyRoleAppearance(networkRole.Value);
        }

        Debug.Log($"Player spawned - IsOwner: {IsOwner}, Role: {networkRole.Value}");
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        
        networkRole.OnValueChanged -= OnRoleChanged;
        networkIsMoving.OnValueChanged -= OnIsMovingChanged;
        networkHorizontal.OnValueChanged -= OnHorizontalChanged;
        networkVertical.OnValueChanged -= OnVerticalChanged;
        networkFlipX.OnValueChanged -= OnFlipXChanged;
    }

    /// <summary>
    /// Set the player's role (should be called by server)
    /// </summary>
    public void SetRole(PlayerRole role)
    {
        if (IsServer)
        {
            networkRole.Value = role;
            playerRole = role;
        }
    }

    private void OnRoleChanged(PlayerRole oldRole, PlayerRole newRole)
    {
        ApplyRoleAppearance(newRole);
    }

    private void OnIsMovingChanged(bool oldValue, bool newValue)
    {
        if (animator != null)
        {
            animator.SetBool(ANIM_IS_MOVING, newValue);
            animator.SetFloat(ANIM_SPEED, newValue ? 1f : 0f);
        }
    }

    private void OnHorizontalChanged(float oldValue, float newValue)
    {
        if (animator != null)
        {
            animator.SetFloat(ANIM_HORIZONTAL, newValue);
        }
    }

    private void OnVerticalChanged(float oldValue, float newValue)
    {
        if (animator != null)
        {
            animator.SetFloat(ANIM_VERTICAL, newValue);
        }
    }

    private void OnFlipXChanged(bool oldValue, bool newValue)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = newValue;
        }
    }

    private void ApplyRoleAppearance(PlayerRole role)
    {
        // Change player appearance based on role
        if (spriteRenderer != null)
        {
            switch (role)
            {
                case PlayerRole.Hero:
                    spriteRenderer.color = Color.blue;
                    gameObject.name = "Hero Player";
                    break;
                case PlayerRole.Villain:
                    spriteRenderer.color = Color.red;
                    gameObject.name = "Villain Player";
                    break;
                default:
                    spriteRenderer.color = Color.white;
                    break;
            }
        }

        // Set animator controller based on role
        SetAnimatorController(role);
    }

    private void SetAnimatorController(PlayerRole role)
    {
        if (animator == null) return;

        // Load the appropriate animator controller based on role
        RuntimeAnimatorController controller = null;

        switch (role)
        {
            case PlayerRole.Hero:
                controller = Resources.Load<RuntimeAnimatorController>("Animations/HeroAnimator");
                break;
            case PlayerRole.Villain:
                controller = Resources.Load<RuntimeAnimatorController>("Animations/VillainAnimator");
                break;
        }

        if (controller != null)
        {
            animator.runtimeAnimatorController = controller;
            Debug.Log($"Loaded animator controller for {role}");
        }
        else
        {
            Debug.LogWarning($"Animator controller not found for {role}. Make sure it's in Resources/Animations/ folder");
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        // Get movement input
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        
        movement = new Vector2(horizontal, vertical).normalized;

        // Calculate desired position
        Vector3 desiredPosition = _transform.transform.position + new Vector3(movement.x, movement.y, 0f) * speed * Time.deltaTime;
        
        // Check if we can move there (collision detection)
        if (CanMoveTo(desiredPosition))
        {
            _transform.transform.position = desiredPosition;
        }
        else
        {
            // If blocked horizontally, try moving only vertically (go around)
            Vector3 verticalOnlyPosition = _transform.transform.position + new Vector3(0f, movement.y, 0f) * speed * Time.deltaTime;
            if (CanMoveTo(verticalOnlyPosition))
            {
                _transform.transform.position = verticalOnlyPosition;
                // Force movement to be vertical only for animation
                movement = new Vector2(0f, movement.y);
            }
        }

        // Update animation state on network
        UpdateNetworkAnimationState();

        // Handle role-specific abilities
        HandleRoleSpecificInput();

        // Update sprite flip (only when moving forward/sideways, not backward)
        UpdateSpriteFlip();
    }
    
    /// <summary>
    /// Check if the player can move to a position without colliding with other players
    /// </summary>
    private bool CanMoveTo(Vector3 position)
    {
        // Cast a small circle at the desired position to check for other players
        Collider2D[] hits = Physics2D.OverlapCircleAll(position, 0.4f);
        
        foreach (Collider2D hit in hits)
        {
            // Ignore our own collider
            if (hit.gameObject == gameObject)
                continue;
            
            // Check if we hit another player
            if (hit.GetComponent<SyncedPlayerController>() != null)
            {
                return false; // Can't move there, another player is in the way
            }
        }
        
        return true; // Safe to move
    }

    private void UpdateNetworkAnimationState()
    {
        // Check if player is moving
        bool isMoving = movement.magnitude > 0.01f;

        // Update network variables (these will sync to all clients automatically)
        if (networkIsMoving.Value != isMoving)
        {
            networkIsMoving.Value = isMoving;
        }

        if (isMoving)
        {
            if (networkHorizontal.Value != movement.x)
            {
                networkHorizontal.Value = movement.x;
            }
            if (networkVertical.Value != movement.y)
            {
                networkVertical.Value = movement.y;
            }
            lastMovement = movement;
        }
        else
        {
            // When idle, use last movement direction
            if (lastMovement != Vector2.zero)
            {
                if (networkHorizontal.Value != lastMovement.x)
                {
                    networkHorizontal.Value = lastMovement.x;
                }
                if (networkVertical.Value != lastMovement.y)
                {
                    networkVertical.Value = lastMovement.y;
                }
            }
        }

        // Also update local animator immediately for responsive feel
        if (animator != null)
        {
            animator.SetBool(ANIM_IS_MOVING, isMoving);
            animator.SetFloat(ANIM_SPEED, movement.magnitude);
            animator.SetFloat(ANIM_HORIZONTAL, networkHorizontal.Value);
            animator.SetFloat(ANIM_VERTICAL, networkVertical.Value);
        }
    }

    private void UpdateSpriteFlip()
    {
        // Don't flip sprite based on movement
        // Player maintains their initial facing direction
        // They can move left/right without turning around
        
        // If you want to manually set facing direction, use:
        // spriteRenderer.flipX = true;  // Face left
        // spriteRenderer.flipX = false; // Face right
    }

    private void HandleRoleSpecificInput()
    {
        if (!IsOwner) return;

        // Handle attack/ability input
        if (Input.GetKeyDown(KeyCode.Space))
        {
            TriggerAttackAnimationServerRpc();
        }

        // Role-specific abilities
        switch (networkRole.Value)
        {
            case PlayerRole.Hero:
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    Debug.Log("Hero ability activated!");
                    // Add hero ability code here
                }
                break;
            case PlayerRole.Villain:
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    Debug.Log("Villain ability activated!");
                    // Add villain ability code here
                }
                break;
        }
    }

    /// <summary>
    /// Trigger attack animation across network using ServerRpc -> ClientRpc
    /// </summary>
    [ServerRpc]
    private void TriggerAttackAnimationServerRpc()
    {
        // Server broadcasts to all clients
        TriggerAttackAnimationClientRpc();
    }

    [ClientRpc]
    private void TriggerAttackAnimationClientRpc()
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetTrigger(ANIM_ATTACK);
            Debug.Log($"Attack animation triggered for {networkRole.Value}");
        }
    }

    /// <summary>
    /// Public method to trigger any animation from other scripts
    /// </summary>
    public void PlayAnimation(string triggerName)
    {
        if (IsOwner)
        {
            PlayAnimationServerRpc(triggerName);
        }
    }

    [ServerRpc]
    private void PlayAnimationServerRpc(string triggerName)
    {
        PlayAnimationClientRpc(triggerName);
    }

    [ClientRpc]
    private void PlayAnimationClientRpc(string triggerName)
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetTrigger(triggerName);
        }
    }

    /// <summary>
    /// Set animation speed (useful for special effects like slow motion)
    /// </summary>
    public void SetAnimationSpeed(float animSpeed)
    {
        if (animator != null)
        {
            animator.speed = animSpeed;
        }
    }

    /// <summary>
    /// Debug method to check current animation state
    /// </summary>
    [ContextMenu("Debug Animation State")]
    private void DebugAnimationState()
    {
        Debug.Log($"=== Animation State for {gameObject.name} ===");
        Debug.Log($"IsOwner: {IsOwner}");
        Debug.Log($"Role: {networkRole.Value}");
        Debug.Log($"IsMoving: {networkIsMoving.Value}");
        Debug.Log($"Horizontal: {networkHorizontal.Value}");
        Debug.Log($"Vertical: {networkVertical.Value}");
        Debug.Log($"FlipX: {networkFlipX.Value}");
        if (animator != null)
        {
            Debug.Log($"Animator Enabled: {animator.isActiveAndEnabled}");
            Debug.Log($"Current State: {animator.GetCurrentAnimatorStateInfo(0).IsName("Idle")}");
        }
    }
}