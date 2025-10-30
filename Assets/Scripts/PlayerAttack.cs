using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Sword attack system for melee combat
/// Works with SyncedPlayerController
/// </summary>
public class PlayerAttack : NetworkBehaviour
{
    [Header("Sword Attack Settings")]
    [SerializeField] private float swordDamage = 25f;
    [SerializeField] private float attackRange = 1.8f;
    [SerializeField] private float attackCooldown = 0.6f;
    
    [Header("Attack Detection")]
    [SerializeField] private Transform attackPoint;
    [SerializeField] private LayerMask enemyLayers;
    
    private float attackTimer = 0f;
    private bool canAttack = true;
    private SpriteRenderer spriteRenderer;
    private Animator animator;
    private SyncedPlayerController playerController;

    // Animation parameter
    private readonly string ANIM_ATTACK = "Attack";

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        playerController = GetComponent<SyncedPlayerController>();
        
        // Create attack point if it doesn't exist
        if (attackPoint == null)
        {
            GameObject attackPointObj = new GameObject("AttackPoint");
            attackPointObj.transform.SetParent(transform);
            attackPointObj.transform.localPosition = new Vector3(1f, 0f, 0f);
            attackPoint = attackPointObj.transform;
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        // Update cooldown timer
        if (!canAttack)
        {
            attackTimer -= Time.deltaTime;
            if (attackTimer <= 0f)
            {
                canAttack = true;
            }
        }

        // Handle attack input (Space key)
        if (Input.GetKeyDown(KeyCode.Space) && canAttack)
        {
            PerformAttack();
        }

        // Update attack point position based on facing direction
        UpdateAttackPointPosition();
    }

    private void UpdateAttackPointPosition()
    {
        if (attackPoint != null && spriteRenderer != null)
        {
            // Position attack point in front of player based on facing direction
            float direction = spriteRenderer.flipX ? -1f : 1f;
            attackPoint.localPosition = new Vector3(1f * direction, 0f, 0f);
        }
    }

    /// <summary>
    /// Perform sword attack
    /// </summary>
    private void PerformAttack()
    {
        // Start cooldown
        canAttack = false;
        attackTimer = attackCooldown;

        // Trigger animation locally first for immediate feedback
        if (animator != null)
        {
            animator.SetTrigger(ANIM_ATTACK);
        }

        // Send attack to server
        PerformAttackServerRpc();
    }

    [ServerRpc]
    private void PerformAttackServerRpc(ServerRpcParams serverRpcParams = default)
    {
        ulong attackerId = serverRpcParams.Receive.SenderClientId;

        // Play animation on all clients
        TriggerAttackAnimationClientRpc();

        // Detect hits
        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(
            attackPoint.position,
            attackRange,
            enemyLayers
        );

        // Process each enemy hit
        foreach (Collider2D enemy in hitEnemies)
        {
            // Don't hit yourself
            if (enemy.gameObject == gameObject)
                continue;

            // Get PlayerHealth component
            PlayerHealth enemyHealth = enemy.GetComponent<PlayerHealth>();
            
            if (enemyHealth != null && !enemyHealth.IsDead)
            {
                // Deal damage
                enemyHealth.TakeDamage(swordDamage, attackerId);
                
                Debug.Log($"Sword hit! Dealt {swordDamage} damage to {enemy.gameObject.name}");
                
                // Show hit effect
                ShowHitEffectClientRpc(enemy.transform.position);
            }
        }
    }

    [ClientRpc]
    private void TriggerAttackAnimationClientRpc()
    {
        if (animator != null && !IsOwner) // Owner already triggered it locally
        {
            animator.SetTrigger(ANIM_ATTACK);
        }
    }

    [ClientRpc]
    private void ShowHitEffectClientRpc(Vector3 hitPosition)
    {
        // Visual feedback for successful hit
        Debug.Log($"Hit at position: {hitPosition}");
        
        // You can add particle effects or sound here
        // Example: Instantiate(hitEffectPrefab, hitPosition, Quaternion.identity);
    }

    /// <summary>
    /// Check if player can attack right now
    /// </summary>
    public bool CanAttack()
    {
        return canAttack && IsOwner;
    }

    /// <summary>
    /// Get remaining cooldown time
    /// </summary>
    public float GetCooldownRemaining()
    {
        return Mathf.Max(0f, attackTimer);
    }

    // Visualize attack range in Scene view
    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }

    [ContextMenu("Test Attack")]
    private void TestAttack()
    {
        if (Application.isPlaying && IsOwner)
        {
            PerformAttack();
        }
    }
}