using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

/// <summary>
/// Integrates role selection with Unity's Multiplayer Service widgets
/// </summary>
public class RoleSelectionUI : MonoBehaviour
{
    [Header("Role Selection UI - Add These")]
    [SerializeField] private GameObject roleSelectionPanel;
    [SerializeField] private Button heroButton;
    [SerializeField] private Button villainButton;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("Existing Unity Widgets - Reference Only")]
    [SerializeField] private GameObject createSessionPanel; // Your existing Create Session UI
    [SerializeField] private GameObject joinSessionPanel;   // Your existing Join Session UI

    private PlayerRole selectedRole = PlayerRole.None;
    private bool isConnected = false;

    private void Start()
    {
        // Setup button listeners for role selection
        if (heroButton != null)
            heroButton.onClick.AddListener(() => OnRoleSelected(PlayerRole.Hero));
        
        if (villainButton != null)
            villainButton.onClick.AddListener(() => OnRoleSelected(PlayerRole.Villain));

        // Hide role selection initially
        if (roleSelectionPanel != null)
            roleSelectionPanel.SetActive(false);

        // Subscribe to network events
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }
        
        // Show session panels initially
        ShowSessionPanels();
    }

    private void OnDestroy()
    {
        // Unsubscribe from events
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    /// <summary>
    /// Called when client successfully connects to session
    /// This is triggered after using Unity's Create/Join widgets
    /// </summary>
    private void OnClientConnected(ulong clientId)
    {
        // Only show role selection to the local client
        if (clientId == NetworkManager.Singleton.LocalClientId)
        {
            isConnected = true;
            ShowRoleSelection();
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (clientId == NetworkManager.Singleton.LocalClientId)
        {
            isConnected = false;
            HideRoleSelection();
            
            // Show session panels again after disconnect
            Invoke(nameof(ShowSessionPanels), 0.5f);
        }
    }

    /// <summary>
    /// Show role selection panel and hide session creation panels
    /// </summary>
    private void ShowRoleSelection()
    {
        if (roleSelectionPanel != null)
            roleSelectionPanel.SetActive(true);

        // Hide the existing Unity widgets
        if (createSessionPanel != null)
            createSessionPanel.SetActive(false);
        
        if (joinSessionPanel != null)
            joinSessionPanel.SetActive(false);

        UpdateRoleButtons();
        UpdateStatusText("Choose your role: Hero or Villain");
    }

    private void HideRoleSelection()
    {
        if (roleSelectionPanel != null)
            roleSelectionPanel.SetActive(false);
    }
    
    private void ShowSessionPanels()
    {
        // Show the session panels
        if (createSessionPanel != null)
            createSessionPanel.SetActive(true);
        
        if (joinSessionPanel != null)
            joinSessionPanel.SetActive(true);
        
        Debug.Log("Session panels shown");
    }

    private void OnRoleSelected(PlayerRole role)
    {
        if (!isConnected)
        {
            UpdateStatusText("Not connected to a session!");
            return;
        }

        selectedRole = role;
        
        // Check if role is available
        if (PlayerSpawnerManager.Instance != null)
        {
            if (PlayerSpawnerManager.Instance.IsRoleAvailable(role))
            {
                // Request this role from the server
                PlayerSpawnerManager.Instance.RequestRoleServerRpc(role);
                
                UpdateStatusText($"Requesting {role} role...");
                
                // Disable buttons while waiting
                if (heroButton != null) heroButton.interactable = false;
                if (villainButton != null) villainButton.interactable = false;
            }
            else
            {
                UpdateStatusText($"{role} is already taken! Please choose another role.");
            }
        }
        else
        {
            Debug.LogError("PlayerSpawnerManager instance not found!");
            UpdateStatusText("Error: Game manager not found!");
        }
    }

    /// <summary>
    /// Called by PlayerSpawnerManager when role is accepted
    /// </summary>
    public void OnRoleAccepted()
    {
        UpdateStatusText($"You are now playing as {selectedRole}!");
        
        // Hide role selection UI after successful selection
        Invoke(nameof(HideAllUI), 1.5f);
    }

    /// <summary>
    /// Called by PlayerSpawnerManager when role is rejected
    /// </summary>
    public void OnRoleRejected()
    {
        UpdateStatusText($"{selectedRole} was taken! Choose another role.");
        
        // Re-enable buttons
        UpdateRoleButtons();
    }

    /// <summary>
    /// Hide all UI when gameplay starts
    /// </summary>
    private void HideAllUI()
    {
        // Hide role selection panel
        roleSelectionPanel.SetActive(false);
        Debug.Log(roleSelectionPanel);
        
        Debug.Log("All UI hidden - gameplay started");
    }

    private void UpdateRoleButtons()
    {
        if (PlayerSpawnerManager.Instance == null) return;

        // Update button interactability based on availability
        if (heroButton != null)
        {
            bool heroAvailable = PlayerSpawnerManager.Instance.IsRoleAvailable(PlayerRole.Hero);
            heroButton.interactable = heroAvailable;
            
            // Optional: Change button text to show availability
            TextMeshProUGUI buttonText = heroButton.GetComponentInChildren<TextMeshProUGUI>();
            if (buttonText != null)
            {
                buttonText.text = heroAvailable ? "Play as Hero" : "Hero (Taken)";
            }
        }

        if (villainButton != null)
        {
            bool villainAvailable = PlayerSpawnerManager.Instance.IsRoleAvailable(PlayerRole.Villain);
            villainButton.interactable = villainAvailable;
            
            // Optional: Change button text to show availability
            TextMeshProUGUI buttonText = villainButton.GetComponentInChildren<TextMeshProUGUI>();
            if (buttonText != null)
            {
                buttonText.text = villainAvailable ? "Play as Villain" : "Villain (Taken)";
            }
        }
    }

    private void UpdateStatusText(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
        Debug.Log($"[RoleSelection] {message}");
    }

    private void Update()
    {
        // Continuously update button availability while panel is visible
        if (roleSelectionPanel != null && roleSelectionPanel.activeSelf && isConnected)
        {
            UpdateRoleButtons();
        }
    }

    // Public method to manually show role selection (if needed)
    public void ManualShowRoleSelection()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient)
        {
            ShowRoleSelection();
        }
        else
        {
            UpdateStatusText("Please connect to a session first!");
        }
    }
}