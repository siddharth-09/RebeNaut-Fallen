using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

/// <summary>
/// Manages player spawning based on selected roles (Hero or Villain)
/// </summary>
public class PlayerSpawnerManager : NetworkBehaviour
{
    [Header("Player Prefabs")]
    [SerializeField] private GameObject heroPrefab;
    [SerializeField] private GameObject villainPrefab;

    [Header("Spawn Positions")]
    [SerializeField] private Transform heroSpawnPoint;
    [SerializeField] private Transform villainSpawnPoint;

    // Track which roles are taken
    private NetworkVariable<bool> isHeroTaken = new NetworkVariable<bool>(false, 
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private NetworkVariable<bool> isVillainTaken = new NetworkVariable<bool>(false, 
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // Dictionary to store player roles by client ID
    private Dictionary<ulong, PlayerRole> playerRoles = new Dictionary<ulong, PlayerRole>();

    private static PlayerSpawnerManager _instance;
    public static PlayerSpawnerManager Instance => _instance;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        
        if (IsServer)
        {
            // Reset roles when server starts
            ResetAllRoles();
            
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        
        if (IsServer)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            
            // Reset when network despawns
            ResetAllRoles();
        }
    }

    /// <summary>
    /// Reset all roles - called when server starts or stops
    /// </summary>
    private void ResetAllRoles()
    {
        if (IsServer)
        {
            isHeroTaken.Value = false;
            isVillainTaken.Value = false;
            playerRoles.Clear();
            Debug.Log("All roles reset - ready for new game");
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        Debug.Log($"Client {clientId} connected");
        // Wait for player to select their role
    }

    private void OnClientDisconnected(ulong clientId)
    {
        Debug.Log($"Client {clientId} disconnected");
        
        if (playerRoles.ContainsKey(clientId))
        {
            PlayerRole role = playerRoles[clientId];
            
            // Free up the role
            if (role == PlayerRole.Hero)
            {
                isHeroTaken.Value = false;
            }
            else if (role == PlayerRole.Villain)
            {
                isVillainTaken.Value = false;
            }
            
            playerRoles.Remove(clientId);
        }
    }

    /// <summary>
    /// Called by client to request a role
    /// </summary>
    [ServerRpc(RequireOwnership = false)]
    public void RequestRoleServerRpc(PlayerRole requestedRole, ServerRpcParams serverRpcParams = default)
    {
        ulong clientId = serverRpcParams.Receive.SenderClientId;
        
        // Check if role is available
        bool roleAvailable = false;
        
        if (requestedRole == PlayerRole.Hero && !isHeroTaken.Value)
        {
            roleAvailable = true;
            isHeroTaken.Value = true;
        }
        else if (requestedRole == PlayerRole.Villain && !isVillainTaken.Value)
        {
            roleAvailable = true;
            isVillainTaken.Value = true;
        }

        if (roleAvailable)
        {
            playerRoles[clientId] = requestedRole;
            SpawnPlayerWithRole(clientId, requestedRole);
            
            // Notify the client that their role was accepted
            NotifyRoleAcceptedClientRpc(requestedRole, new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { clientId }
                }
            });
        }
        else
        {
            // Notify the client that the role is taken
            NotifyRoleTakenClientRpc(requestedRole, new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { clientId }
                }
            });
        }
    }

    private void SpawnPlayerWithRole(ulong clientId, PlayerRole role)
    {
        GameObject prefabToSpawn = null;
        Vector3 spawnPosition = Vector3.zero;

        switch (role)
        {
            case PlayerRole.Hero:
                prefabToSpawn = heroPrefab;
                spawnPosition = heroSpawnPoint != null ? heroSpawnPoint.position : new Vector3(-3f, 0f, 0f);
                break;
            case PlayerRole.Villain:
                prefabToSpawn = villainPrefab;
                spawnPosition = villainSpawnPoint != null ? villainSpawnPoint.position : new Vector3(3f, 0f, 0f);
                break;
        }

        if (prefabToSpawn != null)
        {
            GameObject playerObject = Instantiate(prefabToSpawn, spawnPosition, Quaternion.identity);
            NetworkObject networkObject = playerObject.GetComponent<NetworkObject>();
            
            if (networkObject != null)
            {
                networkObject.SpawnAsPlayerObject(clientId, true);
                Debug.Log($"Spawned {role} for client {clientId}");
            }
        }
    }

    [ClientRpc]
    private void NotifyRoleAcceptedClientRpc(PlayerRole role, ClientRpcParams clientRpcParams = default)
    {
        Debug.Log($"You are now playing as: {role}");
        
        // Find and notify the RoleSelectionUI
        RoleSelectionUI roleUI = FindObjectOfType<RoleSelectionUI>();
        if (roleUI != null)
        {
            roleUI.OnRoleAccepted();
        }
        else
        {
            Debug.LogWarning("RoleSelectionUI not found!");
        }
    }

    [ClientRpc]
    private void NotifyRoleTakenClientRpc(PlayerRole role, ClientRpcParams clientRpcParams = default)
    {
        Debug.LogWarning($"Role {role} is already taken! Please select another role.");
        
        // Find and notify the RoleSelectionUI
        RoleSelectionUI roleUI = FindObjectOfType<RoleSelectionUI>();
        if (roleUI != null)
        {
            roleUI.OnRoleRejected();
        }
        else
        {
            Debug.LogWarning("RoleSelectionUI not found!");
        }
    }

    /// <summary>
    /// Check if a role is available (call this from UI)
    /// </summary>
    public bool IsRoleAvailable(PlayerRole role)
    {
        if (role == PlayerRole.Hero)
            return !isHeroTaken.Value;
        else if (role == PlayerRole.Villain)
            return !isVillainTaken.Value;
        
        return false;
    }

    /// <summary>
    /// Manually reset all roles - useful for debugging or fresh sessions
    /// </summary>
    public void ForceResetRoles()
    {
        if (IsServer)
        {
            ResetAllRoles();
        }
    }

    /// <summary>
    /// Get current role status for debugging
    /// </summary>
    [ContextMenu("Debug Role Status")]
    private void DebugRoleStatus()
    {
        Debug.Log($"=== Role Status ===");
        Debug.Log($"Hero Taken: {isHeroTaken.Value}");
        Debug.Log($"Villain Taken: {isVillainTaken.Value}");
        Debug.Log($"Tracked Players: {playerRoles.Count}");
        foreach (var kvp in playerRoles)
        {
            Debug.Log($"  Client {kvp.Key}: {kvp.Value}");
        }
    }
}