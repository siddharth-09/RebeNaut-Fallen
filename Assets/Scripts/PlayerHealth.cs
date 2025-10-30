using UnityEngine;
using Unity.Netcode;
using System;

/// <summary>
/// Networked health system for multiplayer characters
/// Syncs health across all clients and handles damage/death
/// </summary>
public class PlayerHealth : NetworkBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private float maxHealth = 100f;
    
    [Header("UI References")]
    [SerializeField] private HealthBarUI healthBarUI;
    
    [Header("Damage Settings")]
    [SerializeField] private float invincibilityDuration = 1f; // Time after taking damage before can be hit again
    [SerializeField] private bool enableDamageFlash = true;
    
    // Network variable to sync health across all clients
    private NetworkVariable<float> networkHealth = new NetworkVariable<float>(
        100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<bool> networkIsDead = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    // Events
    public event Action<float, float> OnHealthChanged; // current, max
    public event Action OnDeath;
    public event Action OnRespawn;

    private float invincibilityTimer = 0f;
    private bool isInvincible = false;
    private SpriteRenderer spriteRenderer;
    private Color originalColor;

    public float CurrentHealth => networkHealth.Value;
    public float MaxHealth => maxHealth;
    public bool IsDead => networkIsDead.Value;
    public bool IsInvincible => isInvincible;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // Subscribe to health changes
        networkHealth.OnValueChanged += OnHealthValueChanged;
        networkIsDead.OnValueChanged += OnDeadValueChanged;

        // Initialize health
        if (IsServer)
        {
            networkHealth.Value = maxHealth;
            networkIsDead.Value = false;
        }

        // Update UI
        UpdateHealthUI();

        Debug.Log($"PlayerHealth spawned - Health: {networkHealth.Value}/{maxHealth}");
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        
        networkHealth.OnValueChanged -= OnHealthValueChanged;
        networkIsDead.OnValueChanged -= OnDeadValueChanged;
    }

    private void Update()
    {
        // Handle invincibility timer
        if (isInvincible)
        {
            invincibilityTimer -= Time.deltaTime;
            
            if (invincibilityTimer <= 0f)
            {
                isInvincible = false;
                
                // Reset color
                if (spriteRenderer != null)
                {
                    spriteRenderer.color = originalColor;
                }
            }
            else if (enableDamageFlash)
            {
                // Flash effect during invincibility
                float alpha = Mathf.PingPong(Time.time * 10f, 1f);
                if (spriteRenderer != null)
                {
                    Color flashColor = originalColor;
                    flashColor.a = alpha;
                    spriteRenderer.color = flashColor;
                }
            }
        }
    }

    /// <summary>
    /// Apply damage to this player
    /// </summary>
    public void TakeDamage(float damage, ulong attackerId = 0)
    {
        if (!IsServer) return;
        if (networkIsDead.Value) return;
        if (isInvincible) return;

        // Apply damage
        networkHealth.Value = Mathf.Max(0f, networkHealth.Value - damage);

        Debug.Log($"Player took {damage} damage. Health: {networkHealth.Value}/{maxHealth}");

        // Make invincible temporarily
        MakeInvincibleClientRpc(invincibilityDuration);

        // Check if dead
        if (networkHealth.Value <= 0f)
        {
            Die(attackerId);
        }
    }

    /// <summary>
    /// Heal this player
    /// </summary>
    public void Heal(float amount)
    {
        if (!IsServer) return;
        if (networkIsDead.Value) return;

        networkHealth.Value = Mathf.Min(maxHealth, networkHealth.Value + amount);
        Debug.Log($"Player healed {amount}. Health: {networkHealth.Value}/{maxHealth}");
    }

    /// <summary>
    /// Handle player death
    /// </summary>
    private void Die(ulong killerId)
    {
        if (!IsServer) return;

        networkIsDead.Value = true;
        Debug.Log($"Player died! Killed by: {killerId}");

        // Notify all clients
        OnDeathClientRpc();
        
        // Notify GameManager about death
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnPlayerDeath(OwnerClientId);
        }
        else
        {
            Debug.LogWarning("GameManager not found! Players won't disconnect properly.");
        }
    }

    /// <summary>
    /// Respawn the player
    /// </summary>
    public void Respawn()
    {
        if (!IsServer) return;

        networkHealth.Value = maxHealth;
        networkIsDead.Value = false;
        isInvincible = false;

        Debug.Log("Player respawned!");

        // Notify all clients
        OnRespawnClientRpc();
    }

    [ClientRpc]
    private void MakeInvincibleClientRpc(float duration)
    {
        isInvincible = true;
        invincibilityTimer = duration;
    }

    [ClientRpc]
    private void OnDeathClientRpc()
    {
        OnDeath?.Invoke();

        // Visual feedback for death
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.gray;
        }

        // Disable controls for owner
        if (IsOwner)
        {
            var controller = GetComponent<SyncedPlayerController>();
            if (controller != null)
            {
                controller.enabled = false;
            }
            
            // Automatically leave session after 3 seconds
            Invoke(nameof(LeaveSession), 3f);
        }
        
        // Note: GameManager will handle game over for all players
    }
    
    private void LeaveSession()
    {
        if (!IsOwner) return;
        
        Debug.Log("Leaving session...");
        
        // Make sure Canvas is active and visible
        EnsureCanvasActive();
        
        // Small delay to ensure UI is ready
        Invoke(nameof(DisconnectPlayer), 0.3f);
    }
    
    private void EnsureCanvasActive()
    {
        // Find the main Canvas
        GameObject canvas = GameObject.Find("Canvas");
        if (canvas != null)
        {
            canvas.SetActive(true);
            Debug.Log("Canvas activated");
            
            // Make sure Create and Join buttons are visible
            Transform createSession = canvas.transform.Find("Create Session");
            if (createSession != null)
            {
                createSession.gameObject.SetActive(true);
                Debug.Log("Create Session visible");
            }
            
            Transform joinSession = canvas.transform.Find("Join Session By Code");
            if (joinSession != null)
            {
                joinSession.gameObject.SetActive(true);
                Debug.Log("Join Session visible");
            }
            
        }
        else
        {
            Debug.LogError("Canvas not found!");
        }
    }
    
    private void DisconnectPlayer()
    {
        // Disconnect this client from the session
        if (NetworkManager.Singleton != null)
        {
            Debug.Log("Disconnecting from network...");
            NetworkManager.Singleton.Shutdown();
        }
    }

    [ClientRpc]
    private void OnRespawnClientRpc()
    {
        OnRespawn?.Invoke();

        // Reset visual
        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
        }

        // Re-enable controls for owner
        if (IsOwner)
        {
            var controller = GetComponent<SyncedPlayerController>();
            if (controller != null)
            {
                controller.enabled = true;
            }
        }
    }

    private void OnHealthValueChanged(float oldHealth, float newHealth)
    {
        OnHealthChanged?.Invoke(newHealth, maxHealth);
        UpdateHealthUI();

        // Visual feedback
        if (newHealth < oldHealth && enableDamageFlash)
        {
            FlashDamage();
        }
    }

    private void OnDeadValueChanged(bool oldDead, bool newDead)
    {
        if (newDead)
        {
            Debug.Log("Player is now dead");
        }
    }

    private void UpdateHealthUI()
    {
        if (healthBarUI != null)
        {
            healthBarUI.UpdateHealth(networkHealth.Value, maxHealth);
        }
    }

    private void FlashDamage()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.red;
            Invoke(nameof(ResetColor), 0.1f);
        }
    }

    private void ResetColor()
    {
        if (spriteRenderer != null && !isInvincible)
        {
            spriteRenderer.color = originalColor;
        }
    }

    /// <summary>
    /// Get health percentage (0-1)
    /// </summary>
    public float GetHealthPercentage()
    {
        return networkHealth.Value / maxHealth;
    }

    [ContextMenu("Debug Health")]
    private void DebugHealth()
    {
        Debug.Log($"=== Player Health ===");
        Debug.Log($"Current: {networkHealth.Value}/{maxHealth}");
        Debug.Log($"Is Dead: {networkIsDead.Value}");
        Debug.Log($"Is Invincible: {isInvincible}");
    }

    [ContextMenu("Test Take Damage (10)")]
    private void TestTakeDamage()
    {
        if (IsServer)
        {
            TakeDamage(10f);
        }
        else
        {
            Debug.LogWarning("Can only test damage on server");
        }
    }

    [ContextMenu("Test Heal (20)")]
    private void TestHeal()
    {
        if (IsServer)
        {
            Heal(20f);
        }
        else
        {
            Debug.LogWarning("Can only heal on server");
        }
    }
}