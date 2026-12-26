
using UnityEngine;
using UnityEngine.UI;

public class EnergyCrosshair : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Player player;
    [SerializeField] private Image crosshairImage;

    [Header("Crosshair States")]
    [SerializeField] private Sprite emptySprite;
    [SerializeField] private Sprite quarterSprite;
    [SerializeField] private Sprite halfSprite;
    [SerializeField] private Sprite threeQuarterSprite;
    [SerializeField] private Sprite fullSprite;

    private Sprite currentSprite;

    private void Start()
    {
        if (player == null)
            player = FindFirstObjectByType<Player>();

        if (crosshairImage == null)
            crosshairImage = GetComponent<Image>();

        UpdateCrosshair();
    }

    private void Update()
    {
        if (player == null || crosshairImage == null)
            return;

        UpdateCrosshair();
    }

    private void UpdateCrosshair()
    {
        if (player.maxEnergy <= 0)
            return;

        float energyPercentage = Mathf.Clamp01(
            player.energy / player.maxEnergy
        );

        int energyLevel = Mathf.FloorToInt(
            energyPercentage * 4f
        );

        Sprite newSprite = energyLevel switch
        {
            0 => emptySprite,
            1 => quarterSprite,
            2 => halfSprite,
            3 => threeQuarterSprite,
            4 => fullSprite,
            _ => emptySprite
        };

        if (newSprite == null || newSprite == currentSprite)
            return;

        crosshairImage.sprite = newSprite;
        currentSprite = newSprite;
    }
}
