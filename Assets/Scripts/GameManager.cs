using UnityEngine;
using Unity.Netcode;
using System.Collections;

/// <summary>
/// Manages game state, win/loss conditions, and handles player deaths
/// </summary>
public class GameManager : NetworkBehaviour
{
    [Header("Game Settings")]
    [SerializeField] private float gameOverDelay = 3f;
    
    private static GameManager _instance;
    public static GameManager Instance => _instance;
    
    private NetworkVariable<bool> gameEnded = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    /// <summary>
    /// Called when a player dies
    /// </summary>
    public void OnPlayerDeath(ulong deadPlayerId)
    {
        if (!IsServer) return;
        if (gameEnded.Value) return;

        Debug.Log($"Player {deadPlayerId} died!");

        // Find the other player (winner)
        ulong winnerId = FindOtherPlayer(deadPlayerId);
        
        if (winnerId != ulong.MaxValue)
        {
            // Game over - declare winner
            EndGameServerRpc(winnerId, deadPlayerId);
        }
    }

    private ulong FindOtherPlayer(ulong deadPlayerId)
    {
        if (NetworkManager.Singleton == null) return ulong.MaxValue;

        foreach (var client in NetworkManager.Singleton.ConnectedClients)
        {
            if (client.Key != deadPlayerId && client.Value.PlayerObject != null)
            {
                return client.Key;
            }
        }

        return ulong.MaxValue;
    }

    [ServerRpc(RequireOwnership = false)]
    private void EndGameServerRpc(ulong winnerId, ulong loserId)
    {
        if (gameEnded.Value) return;

        gameEnded.Value = true;

        Debug.Log($"Game Over! Winner: {winnerId}, Loser: {loserId}");

        // Notify all clients about game end
        ShowGameOverClientRpc(winnerId, loserId);

        // Disconnect all players after delay
        StartCoroutine(DisconnectAllPlayersAfterDelay());
    }

    [ClientRpc]
    private void ShowGameOverClientRpc(ulong winnerId, ulong loserId)
    {
        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (localClientId == winnerId)
        {
            // You won!
            Debug.Log("YOU WIN! 🎉");
            ShowGameOverMessage("YOU WIN!", true);
        }
        else if (localClientId == loserId)
        {
            // You lost!
            Debug.Log("YOU LOSE! 💀");
            ShowGameOverMessage("YOU LOSE!", false);
        }
    }

    private void ShowGameOverMessage(string message, bool isWinner)
    {
        // Find or create game over UI
        GameObject statusText = GameObject.Find("StatusText");
        if (statusText != null)
        {
            var textComponent = statusText.GetComponent<TMPro.TextMeshProUGUI>();
            if (textComponent != null)
            {
                textComponent.text = message;
                textComponent.color = isWinner ? Color.green : Color.red;
                textComponent.fontSize = 48;
            }
        }
        else
        {
            Debug.LogWarning("StatusText not found - add one to see win/loss message");
        }
    }

    private IEnumerator DisconnectAllPlayersAfterDelay()
    {
        yield return new WaitForSeconds(gameOverDelay);

        Debug.Log("Disconnecting all players...");

        // Show session panels for all
        ShowSessionPanelsClientRpc();

        yield return new WaitForSeconds(0.5f);

        // Shutdown the network
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.Shutdown();
        }
    }

    [ClientRpc]
    private void ShowSessionPanelsClientRpc()
    {
        // Find the main Canvas
        GameObject canvas = GameObject.Find("Canvas");
        if (canvas != null)
        {
            // Make sure Canvas is active
            canvas.SetActive(true);
            
            // Find and activate Create Session
            Transform createSession = canvas.transform.Find("Create Session");
            if (createSession != null)
            {
                createSession.gameObject.SetActive(true);
                Debug.Log("Create Session panel activated");
            }
            else
            {
                Debug.LogWarning("Create Session not found in Canvas");
            }

            // Find and activate Join Session
            Transform joinSession = canvas.transform.Find("Join Session By Code");
            if (joinSession != null)
            {
                joinSession.gameObject.SetActive(true);
                Debug.Log("Join Session panel activated");
            }
            else
            {
                Debug.LogWarning("Join Session By Code not found in Canvas");
            }

        }
        else
        {
            Debug.LogError("Canvas not found! Make sure your Canvas is named exactly 'Canvas'");
        }
    }

    public void ResetGame()
    {
        if (IsServer)
        {
            gameEnded.Value = false;
        }
    }
}