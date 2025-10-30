using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Health bar UI that follows the player and displays current health
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image healthBarFill;
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private GameObject healthBarContainer;
    
    [Header("Settings")]
    [SerializeField] private Vector3 offset = new Vector3(0, 80f, 0); // Screen space offset
    [SerializeField] private bool hideWhenFull = false;
    [SerializeField] private Color fullHealthColor = Color.green;
    [SerializeField] private Color lowHealthColor = Color.red;
    [SerializeField] private float lowHealthThreshold = 0.3f;
    
    private Transform target;
    private Camera mainCamera;
    private RectTransform rectTransform;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    private void Start()
    {
        mainCamera = Camera.main;
        
        // Find the player this health bar belongs to
        // Health bar should be child of player
        target = transform.parent;
        
        if (target == null)
        {
            Debug.LogError("HealthBarUI must be a child of the player!");
        }
        
        Debug.Log($"HealthBarUI initialized for {target?.name}");
    }

    private void LateUpdate()
    {
        // Follow the player
        if (target != null && mainCamera != null && rectTransform != null)
        {
            // Convert world position to screen position
            Vector3 worldPosition = target.position + new Vector3(0, 1.5f, 0); // World offset above player
            Vector3 screenPosition = mainCamera.WorldToScreenPoint(worldPosition);
            
            // Add screen space offset
            screenPosition += offset;
            
            // Update position
            rectTransform.position = screenPosition;
        }
    }

    /// <summary>
    /// Update the health bar display
    /// </summary>
    public void UpdateHealth(float currentHealth, float maxHealth)
    {
        float healthPercentage = currentHealth / maxHealth;
        
        // Update fill amount
        if (healthBarFill != null)
        {
            healthBarFill.fillAmount = healthPercentage;
            
            // Change color based on health
            if (healthPercentage <= lowHealthThreshold)
            {
                healthBarFill.color = lowHealthColor;
            }
            else
            {
                healthBarFill.color = Color.Lerp(lowHealthColor, fullHealthColor, 
                    (healthPercentage - lowHealthThreshold) / (1f - lowHealthThreshold));
            }
        }
        
        // Update text
        if (healthText != null)
        {
            healthText.text = $"{Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(maxHealth)}";
        }
        
        // Hide when full (optional)
        if (hideWhenFull && healthBarContainer != null)
        {
            healthBarContainer.SetActive(healthPercentage < 1f);
        }
    }

    /// <summary>
    /// Set the target to follow
    /// </summary>
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    /// <summary>
    /// Show or hide the health bar
    /// </summary>
    public void SetVisible(bool visible)
    {
        if (healthBarContainer != null)
        {
            healthBarContainer.SetActive(visible);
        }
        else
        {
            gameObject.SetActive(visible);
        }
    }
}