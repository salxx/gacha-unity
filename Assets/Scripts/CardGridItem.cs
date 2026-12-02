using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class CardGridItem : MonoBehaviour
{
    private const string CopyLevelIndicatorName = "CopyLevelIndicator";

    [SerializeField] private TextMeshProUGUI itemText;
    [SerializeField] private Button itemButton; // Best practice: add a Button component to the Image

    private SupportCardData card;
    private Action<SupportCardData> onSelectedCallback;

    public void Setup(SupportCardData itemData, Action<SupportCardData> onSelect)
    {
        card = itemData;
        onSelectedCallback = onSelect;

        SetCardDisplay(card, itemButton, itemText, this);
        itemButton.interactable = true;

        itemButton.onClick.RemoveAllListeners();
        itemButton.onClick.AddListener(HandleClick);
    }

    public void SetInteractable(bool interactable)
    {
        if (itemButton != null)
        {
            itemButton.interactable = interactable;
        }
    }

    public void PositionFacilityIcon()
    {
        if (itemButton == null || itemButton.image == null)
        {
            return;
        }

        foreach (Image image in itemButton.GetComponentsInChildren<Image>(true))
        {
            if (image == itemButton.image)
            {
                continue;
            }

            RectTransform facilityRect = image.rectTransform;
            PositionOverlayAtImageTopRight(
                itemButton.image, facilityRect, facilityRect.rect.size);
            return;
        }
    }

    public static void SetCardDisplay(
        SupportCardData card, Button button, TMP_Text itemText, Component context)
    {
        if (card == null)
        {
            Debug.LogError("Cannot display a missing support card.", context);
            return;
        }

        if (button == null)
        {
            Debug.LogError("Cannot display a support card without a button.", context);
            return;
        }

        if (itemText == null)
        {
            Debug.LogError("Card item does not have a text component.", context);
            return;
        }

        string spriteName = card.tier switch
        {
            1 => "common",
            2 => "rare",
            3 => "super-rare",
            _ => null
        };
        if (spriteName == null)
        {
            Debug.LogError($"Cannot display support card with invalid tier {card.tier}.", context);
        }
        else if (button.image == null)
        {
            Debug.LogError("Card button does not have an Image component.", context);
        }
        else
        {
            Sprite cardSprite = null;
            if (string.IsNullOrWhiteSpace(card.id))
            {
                Debug.LogError("Cannot load a support card image without a card ID.", context);
            }
            else
            {
                cardSprite = Resources.Load<Sprite>($"Images/Cards/{card.id}");
            }

            if (cardSprite == null)
            {
                cardSprite = Resources.Load<Sprite>($"Images/Cards/{spriteName}");
            }
            if (cardSprite == null)
            {
                Debug.LogError($"Support card sprite not found: Images/Cards/{spriteName}.", context);
            }
            else
            {
                button.image.sprite = cardSprite;
            }
        }
        RightClickValuePopup.BindSupportCard(
            button.gameObject, card, button.image != null ? button.image.sprite : null);

        Image facilityImage = null;
        foreach (Image image in button.GetComponentsInChildren<Image>(true))
        {
            if (image != button.image)
            {
                facilityImage = image;
                break;
            }
        }

        if (facilityImage == null)
        {
            Debug.LogError("Card item does not have a child Image for its facility symbol.", context);
        }
        else if (string.IsNullOrWhiteSpace(card.facility))
        {
            Debug.LogError($"Support card {card.id} does not have a facility.", context);
        }
        else
        {
            string facilityName = card.facility.Trim().ToLowerInvariant();
            Sprite facilitySprite = Resources.Load<Sprite>($"Images/Symbols/{facilityName}");
            if (facilitySprite == null)
            {
                Debug.LogError($"Facility symbol not found: Images/Symbols/{facilityName}.", context);
            }
            else
            {
                facilityImage.sprite = facilitySprite;
            }
        }

        if (facilityImage != null && button.image.sprite != null)
        {
            RectTransform facilityRect = facilityImage.rectTransform;
            PositionOverlayAtImageTopRight(
                button.image, facilityRect, facilityRect.rect.size);
        }

        itemText.rectTransform.anchorMin = new Vector2(0.04f, 0.16f);
        itemText.rectTransform.anchorMax = new Vector2(0.96f, 0.32f);
        itemText.rectTransform.offsetMin = Vector2.zero;
        itemText.rectTransform.offsetMax = Vector2.zero;
        itemText.alignment = TextAlignmentOptions.Center;
        itemText.enableAutoSizing = true;
        itemText.fontSizeMin = 10f;
        itemText.fontSizeMax = 16f;
        itemText.text = $"{card.CharacterName}\n{card.title}";
        SetCopyLevelDisplay(card, button, context);
    }

    public static void PositionOverlayAtImageTopRight(
        Image source, RectTransform overlay, Vector2 overlaySize)
    {
        if (source == null || source.sprite == null || overlay == null
            || !(overlay.parent is RectTransform overlayParent))
        {
            return;
        }

        Rect imageRect = source.GetPixelAdjustedRect();
        Rect spriteRect = source.sprite.rect;
        Rect overlayParentRect = overlayParent.rect;
        if (imageRect.width <= 0f || imageRect.height <= 0f
            || spriteRect.width <= 0f || spriteRect.height <= 0f
            || overlayParentRect.width <= 0f || overlayParentRect.height <= 0f)
        {
            return;
        }

        float drawnWidth = imageRect.width;
        float drawnHeight = imageRect.height;
        if (source.preserveAspect)
        {
            float scale = Mathf.Min(
                imageRect.width / spriteRect.width,
                imageRect.height / spriteRect.height);
            drawnWidth = spriteRect.width * scale;
            drawnHeight = spriteRect.height * scale;
        }

        Vector2 drawnTopRight = imageRect.center
            + new Vector2(drawnWidth * 0.5f, drawnHeight * 0.5f);
        Vector3 worldTopRight = source.rectTransform.TransformPoint(drawnTopRight);
        Vector3 overlayParentPoint = overlayParent.InverseTransformPoint(worldTopRight);
        Vector2 topRightAnchor = new Vector2(
            (overlayParentPoint.x - overlayParentRect.xMin) / overlayParentRect.width,
            (overlayParentPoint.y - overlayParentRect.yMin) / overlayParentRect.height);

        overlay.anchorMin = topRightAnchor;
        overlay.anchorMax = topRightAnchor;
        overlay.pivot = new Vector2(1f, 1f);
        overlay.sizeDelta = overlaySize;
        overlay.anchoredPosition = Vector2.zero;
    }

    public static void ClearCopyLevelDisplay(Button button)
    {
        if (button == null)
        {
            return;
        }

        Transform indicator = button.transform.Find(CopyLevelIndicatorName);
        if (indicator != null)
        {
            indicator.gameObject.SetActive(false);
        }

        TMP_Text itemText = button.GetComponentInChildren<TMP_Text>(true);
        if (itemText != null)
        {
            itemText.rectTransform.anchorMin = Vector2.zero;
            itemText.rectTransform.anchorMax = Vector2.one;
            itemText.rectTransform.offsetMin = Vector2.zero;
            itemText.rectTransform.offsetMax = Vector2.zero;
        }
    }

    private static void SetCopyLevelDisplay(SupportCardData card, Button button, Component context)
    {
        if (card.copy_level < 1 || card.copy_level > 5)
        {
            Debug.LogError($"Cannot display support card with invalid copy level {card.copy_level}.", context);
            return;
        }

        Transform indicator = button.transform.Find(CopyLevelIndicatorName);
        if (indicator == null)
        {
            GameObject indicatorObject = new GameObject(
                CopyLevelIndicatorName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            indicatorObject.layer = button.gameObject.layer;
            indicatorObject.transform.SetParent(button.transform, false);
            indicator = indicatorObject.transform;
            RectTransform rect = (RectTransform)indicatorObject.transform;
            rect.anchorMin = new Vector2(0.16f, 0.02f);
            rect.anchorMax = new Vector2(0.84f, 0.15f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI circles = indicatorObject.GetComponent<TextMeshProUGUI>();
            circles.fontSize = 18f;
            circles.enableAutoSizing = true;
            circles.fontSizeMin = 12f;
            circles.fontSizeMax = 18f;
            circles.alignment = TextAlignmentOptions.Center;
            circles.color = Color.white;
            circles.raycastTarget = false;
            Outline outline = indicatorObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1f, -1f);
        }

        indicator.gameObject.SetActive(true);
        indicator.GetComponent<TMP_Text>().text = card.CopyLevelDisplay;
    }

    private void HandleClick()
    {
        // Trigger the callback passing the selected object back to the manager
        onSelectedCallback?.Invoke(card);
    }
}
