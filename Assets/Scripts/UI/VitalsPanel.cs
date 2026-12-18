using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// VitalsPanel
// ----------------------------------------------------------------------------
// The selected hero's card: name, role, a big HP number, HP pips (dog tags),
// AP pips (bullets), gold Bonus AP pips, cover status and the special.
// Updates itself whenever you select a different hero.
//
// Every slot is OPTIONAL: fill in the ones your layout has.
// The pip rows are empty GameObjects with a Horizontal Layout Group -
// the script fills them with the right number of pips.
// ============================================================================
public class VitalsPanel : MonoBehaviour
{
    [Header("Text")]
    public TMP_Text nameText;
    public TMP_Text roleText;
    [Tooltip("The big HP number.")]
    public TMP_Text healthNumberText;
    [Tooltip("OPTIONAL. AP as a number, e.g. 3 / 5.")]
    public TMP_Text actionNumberText;
    [Tooltip("OPTIONAL. Bonus AP as a number, e.g. 2 / 2.")]
    public TMP_Text bonusNumberText;
    [Tooltip("e.g. IN COVER · HALF")]
    public TMP_Text coverText;
    public TMP_Text specialNameText;
    [Tooltip("READY / USED (the specials system comes next, so this shows READY for now).")]
    public TMP_Text specialStatusText;

    [Header("Images")]
    public Image portraitImage;
    public Image specialIconImage;
    [Tooltip("The card's background. Flashes red when the hero is hit.")]
    public Image background;

    [Header("Pip Rows (empty objects with a Horizontal Layout Group)")]
    public RectTransform healthPips;
    public RectTransform actionPips;
    public RectTransform bonusPips;

    [Header("Pip Look")]
    [Tooltip("OPTIONAL. Sprite for the pips (a dog tag, a bullet...). Empty = plain bars.")]
    public Sprite healthPipSprite;
    public Sprite actionPipSprite;
    public Sprite bonusPipSprite;
    [Tooltip("Width and height of each HP pip, in pixels. Change it any time, even during Play.")]
    public Vector2 healthPipSize = new Vector2(18f, 12f);
    [Tooltip("Width and height of each AP pip.")]
    public Vector2 actionPipSize = new Vector2(10f, 22f);
    [Tooltip("Width and height of each Bonus AP pip.")]
    public Vector2 bonusPipSize = new Vector2(10f, 22f);

    [Header("Colours")]
    public Color fullColour = new Color(0.55f, 0.96f, 0.65f, 1f);
    public Color emptyColour = new Color(0.55f, 0.96f, 0.65f, 0.15f);
    public Color lowHealthColour = new Color(1f, 0.42f, 0.34f, 1f);
    public Color bonusColour = new Color(1f, 0.89f, 0.48f, 1f);
    public Color hitFlashColour = new Color(0.6f, 0.08f, 0.05f, 0.9f);

    [Header("Behaviour")]
    [Tooltip("Hide the whole card when nobody is selected.")]
    public bool hideWhenNobodySelected = true;
    [Tooltip("HP at or below this shows in red.")]
    [Min(0)] public int lowHealthWarning = 1;
    [Min(0f)] public float hitFlashTime = 0.35f;

    Soldier shown;
    int lastHealth = -1;
    float flashTimer;
    Color backgroundColour;
    readonly List<Image> healthImages = new List<Image>();
    readonly List<Image> actionImages = new List<Image>();
    readonly List<Image> bonusImages = new List<Image>();
    CanvasGroup group;

    void Awake()
    {
        if (background != null) backgroundColour = background.color;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
    }

    void Update()
    {
        Soldier soldier = Soldier.Selected;
        if (soldier != null && !soldier.IsAlive) soldier = null;

        // show or hide the card (a CanvasGroup keeps this script running while hidden)
        bool visible = soldier != null || !hideWhenNobodySelected;
        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = visible;
        if (soldier == null) { shown = null; return; }

        // a different hero was selected: refresh the fixed info
        if (soldier != shown)
        {
            shown = soldier;
            lastHealth = soldier.Health;
            ShowProfile(soldier);
        }

        // got hurt since last frame? flash the card
        if (soldier.Health < lastHealth) flashTimer = hitFlashTime;
        lastHealth = soldier.Health;

        // ---- numbers and pips ----
        bool lowHealth = soldier.Health <= lowHealthWarning;
        Color healthColour = lowHealth ? lowHealthColour : fullColour;

        if (healthNumberText != null)
        {
            healthNumberText.text = soldier.Health.ToString();
            healthNumberText.color = healthColour;
        }

        UpdatePips(healthPips, healthImages, soldier.maxHealth, soldier.Health, healthColour, healthPipSprite, healthPipSize);
        UpdatePips(actionPips, actionImages, soldier.maxActionPoints, soldier.CurrentActionPoints, fullColour, actionPipSprite, actionPipSize);
        UpdatePips(bonusPips, bonusImages, soldier.maxBonusActionPoints, soldier.BonusActionPoints, bonusColour,
                   bonusPipSprite != null ? bonusPipSprite : actionPipSprite, bonusPipSize);

        if (actionNumberText != null)
            actionNumberText.text = soldier.CurrentActionPoints + " / " + soldier.maxActionPoints;
        if (bonusNumberText != null)
        {
            bonusNumberText.text = soldier.BonusActionPoints + " / " + soldier.maxBonusActionPoints;
            bonusNumberText.color = bonusColour;
        }

        // ---- cover ----
        if (coverText != null && Gridman.Instance != null)
        {
            switch (Gridman.Instance.GetCover(soldier.GridPos))
            {
                case CoverLevel.Full: coverText.text = "IN COVER · FULL"; break;
                case CoverLevel.Half: coverText.text = "IN COVER · HALF"; break;
                default: coverText.text = "NO COVER"; break;
            }
            if (soldier.ExtraDefence > 0) coverText.text += "  +" + soldier.ExtraDefence + " DIVE";
        }

        // ---- hit flash ----
        if (background != null)
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                background.color = Color.Lerp(backgroundColour, hitFlashColour, flashTimer / hitFlashTime);
            }
            else background.color = backgroundColour;
        }
    }

    // name, role, portrait, special - only changes when a new hero is selected
    void ShowProfile(Soldier soldier)
    {
        HeroProfile profile = soldier.GetComponent<HeroProfile>();

        if (nameText != null) nameText.text = soldier.DisplayName.ToUpper();
        if (roleText != null) roleText.text = profile != null ? profile.role.ToUpper() : "";

        if (portraitImage != null)
        {
            portraitImage.sprite = profile != null ? profile.portrait : null;
            portraitImage.enabled = portraitImage.sprite != null;
        }

        if (specialNameText != null) specialNameText.text = profile != null ? profile.specialName.ToUpper() : "";
        if (specialStatusText != null) specialStatusText.text = "READY";

        if (specialIconImage != null)
        {
            specialIconImage.sprite = profile != null ? profile.specialIcon : null;
            specialIconImage.enabled = specialIconImage.sprite != null;
        }
    }

    // makes sure a row has 'max' pips, and colours the first 'filled' of them
    void UpdatePips(RectTransform row, List<Image> pips, int max, int filled, Color colour, Sprite sprite, Vector2 size)
    {
        if (row == null) return;

        // add or remove pips to match the maximum
        while (pips.Count < max)
        {
            GameObject pip = new GameObject("Pip", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            pip.transform.SetParent(row, false);
            Image image = pip.GetComponent<Image>();
            image.raycastTarget = false;
            pips.Add(image);
        }
        while (pips.Count > max)
        {
            Destroy(pips[pips.Count - 1].gameObject);
            pips.RemoveAt(pips.Count - 1);
        }

        for (int i = 0; i < pips.Count; i++)
        {
            // size: set both ways, so it works whatever the Layout Group's tick boxes say
            pips[i].rectTransform.sizeDelta = size;
            LayoutElement layout = pips[i].GetComponent<LayoutElement>();
            layout.preferredWidth = size.x;
            layout.preferredHeight = size.y;
            layout.minWidth = size.x;
            layout.minHeight = size.y;

            pips[i].sprite = sprite;
            pips[i].preserveAspect = sprite != null;
            pips[i].color = i < filled ? colour : emptyColour;
        }
    }
}