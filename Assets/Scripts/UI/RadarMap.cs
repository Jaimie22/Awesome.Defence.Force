using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// ============================================================================
// RadarMap  (the "Freedom Radar")
// ----------------------------------------------------------------------------
// A live map of the grid in the corner of the screen. It draws the level from
// the grid itself (buildings, low walls, open ground), with a blip for every
// hero and alien, and a marker for where the camera is looking.
//
//  - Click the small map (or press M) to enlarge it.
//  - On the big map, click anywhere to move the camera there.
//  - Press M (or Escape, or click the Close button) to shrink it again.
//  - "Grow By Scaling" (on by default) zooms the whole panel up, so the
//    medal, text, map and blips all grow together in proportion.
//
// SETUP: put this on the radar's panel. Inside it, a Raw Image for the map.
// Make an empty "BigMapSlot" next to the panel (same parent) and size/place
// it where the enlarged map should go. Drag both in below.
// ============================================================================
public class RadarMap : MonoBehaviour, IPointerClickHandler
{
    [Header("Parts")]
    [Tooltip("The panel that grows when enlarged. Leave empty to use this object.")]
    public RectTransform panel;

    [Tooltip("The Raw Image the map is drawn into. Blips are placed on top of it.")]
    public RawImage mapImage;

    [Tooltip("An empty RectTransform (same parent as the panel) showing where and how big the enlarged map goes.")]
    public RectTransform bigMapSlot;

    [Tooltip("OPTIONAL. A button that closes the big map.")]
    public Button closeButton;

    [Tooltip("OPTIONAL. Anything that should only show while the map is big (title, legend, close button...).")]
    public GameObject[] showWhenBig;

    [Tooltip("OPTIONAL. An image that spins like a radar sweep.")]
    public RectTransform sweep;

    [Tooltip("OPTIONAL. A round sprite for the blips. Empty = square blips.")]
    public Sprite blipSprite;

    [Tooltip("The gameplay camera. Found automatically if left empty.")]
    public IsoCamera isoCamera;

    [Header("Map Colours")]
    public Color openColour = new Color(0.04f, 0.12f, 0.07f, 1f);
    public Color coverColour = new Color(0.06f, 0.18f, 0.10f, 1f);
    public Color lowWallColour = new Color(0.48f, 0.42f, 0.20f, 1f);
    public Color buildingColour = new Color(0.18f, 0.42f, 0.27f, 1f);

    [Header("Blip Colours")]
    public Color squadColour = new Color(0.55f, 0.96f, 0.65f, 1f);
    public Color selectedColour = new Color(1f, 0.89f, 0.48f, 1f);
    public Color alienColour = new Color(1f, 0.42f, 0.34f, 1f);
    public Color cameraColour = new Color(0.79f, 1f, 0.84f, 0.6f);

    [Header("Blip Sizes (pixels)")]
    public float blipSize = 7f;
    public float bigBlipSize = 16f;
    public bool pulseAliens = true;

    [Header("Behaviour")]
    public KeyCode toggleKey = KeyCode.M;
    [Tooltip("Click the big map to move the camera there.")]
    public bool clickToMoveCamera = true;
    [Tooltip("Turn the map with the camera, so 'up' on the map is always 'up' on screen.")]
    public bool rotateWithCamera = false;
    [Tooltip("Ticked = the whole panel zooms up (medal, text and blips grow with it). Unticked = the panel is resized to the Big Map Slot and only the map stretches.")]
    public bool growByScaling = true;
    [Min(0.01f)] public float resizeTime = 0.2f;
    public float sweepSpeed = 120f;
    [Tooltip("How often the map redraws the level (seconds), e.g. after a crate is blown up.")]
    [Min(0.1f)] public float redrawEvery = 0.5f;

    public bool IsBig { get; private set; }

    Texture2D texture;
    int texWidth, texHeight;
    float redrawTimer;
    readonly Dictionary<Unit, Image> blips = new Dictionary<Unit, Image>();
    Image cameraMarker;

    // the small layout, remembered so we can go back to it
    Vector2 smallAnchorMin, smallAnchorMax, smallPivot, smallPosition, smallSize;
    Vector3 smallScale;
    Coroutine resizing;

    void Awake()
    {
        if (panel == null) panel = (RectTransform)transform;
        if (isoCamera == null) isoCamera = FindFirstObjectByType<IsoCamera>();

        smallAnchorMin = panel.anchorMin;
        smallAnchorMax = panel.anchorMax;
        smallPivot = panel.pivot;
        smallPosition = panel.anchoredPosition;
        smallSize = panel.sizeDelta;
        smallScale = panel.localScale;

        if (closeButton != null) closeButton.onClick.AddListener(() => SetBig(false));
        ShowBigExtras(false);
        if (bigMapSlot != null) bigMapSlot.gameObject.SetActive(false);   // it's only a guide
    }

    void Update()
    {
        if (mapImage == null || Gridman.Instance == null) return;

        // redraw the level now and then (cover can be destroyed)
        redrawTimer -= Time.deltaTime;
        if (texture == null || redrawTimer <= 0f)
        {
            DrawLevel();
            redrawTimer = redrawEvery;
        }

        UpdateBlips();
        UpdateCameraMarker();

        if (sweep != null) sweep.Rotate(0f, 0f, -sweepSpeed * Time.deltaTime);
        if (rotateWithCamera && isoCamera != null)
            mapImage.rectTransform.localEulerAngles = new Vector3(0f, 0f, isoCamera.transform.eulerAngles.y);

        if (Input.GetKeyDown(toggleKey)) SetBig(!IsBig);
        if (IsBig && Input.GetKeyDown(KeyCode.Escape)) SetBig(false);
    }

    // ------------------------------------------------------------------------
    // DRAWING THE LEVEL (one pixel per tile)
    // ------------------------------------------------------------------------
    void DrawLevel()
    {
        Gridman grid = Gridman.Instance;

        if (texture == null || texWidth != grid.width || texHeight != grid.height)
        {
            texWidth = grid.width;
            texHeight = grid.height;
            texture = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;     // crisp squares, no blur
            texture.wrapMode = TextureWrapMode.Clamp;
            mapImage.texture = texture;

            // keep the map's shape right if there's an Aspect Ratio Fitter on it
            AspectRatioFitter fitter = mapImage.GetComponent<AspectRatioFitter>();
            if (fitter != null) fitter.aspectRatio = (float)texWidth / texHeight;
        }

        Color[] pixels = new Color[texWidth * texHeight];
        for (int x = 0; x < texWidth; x++)
            for (int y = 0; y < texHeight; y++)
            {
                Vector2Int tile = new Vector2Int(x, y);
                Color colour;
                switch (grid.GetTile(tile))
                {
                    case TileType.Blocked: colour = buildingColour; break;
                    case TileType.LowWall: colour = lowWallColour; break;
                    default: colour = grid.IsCover(tile) ? coverColour : openColour; break;
                }
                pixels[y * texWidth + x] = colour;
            }

        texture.SetPixels(pixels);
        texture.Apply();
    }

    // ------------------------------------------------------------------------
    // BLIPS
    // ------------------------------------------------------------------------
    void UpdateBlips()
    {
        GameManager game = GameManager.Instance;
        if (game == null) return;

        // everyone alive right now
        List<Unit> alive = new List<Unit>();
        foreach (Unit unit in game.PlayerUnits) if (unit != null && unit.IsAlive) alive.Add(unit);
        foreach (Alien alien in game.Aliens) if (alien != null && alien.IsAlive) alive.Add(alien);

        // remove blips for anyone who's gone
        List<Unit> gone = new List<Unit>();
        foreach (var pair in blips) if (!alive.Contains(pair.Key)) gone.Add(pair.Key);
        foreach (Unit unit in gone)
        {
            if (blips[unit] != null) Destroy(blips[unit].gameObject);
            blips.Remove(unit);
        }

        // when the panel zooms up, the blips grow with it, so keep them at the small size
        float size = IsBig && !growByScaling ? bigBlipSize : blipSize;
        float pulse = 1f + 0.25f * Mathf.Sin(Time.time * 6f);

        foreach (Unit unit in alive)
        {
            if (!blips.TryGetValue(unit, out Image blip) || blip == null)
            {
                blip = MakeDot(unit.DisplayName + " blip");
                blips[unit] = blip;
            }

            bool isSelected = unit == Soldier.Selected;
            bool isAlien = unit is Alien;

            blip.color = isAlien ? alienColour : (isSelected ? selectedColour : squadColour);
            float thisSize = size * (isSelected ? 1.4f : 1f) * (isAlien && pulseAliens ? pulse : 1f);
            blip.rectTransform.sizeDelta = new Vector2(thisSize, thisSize);
            PlaceOnMap(blip.rectTransform, unit.transform.position);
        }
    }

    void UpdateCameraMarker()
    {
        if (isoCamera == null) return;
        if (cameraMarker == null)
        {
            cameraMarker = MakeDot("Camera marker");
            cameraMarker.sprite = null;   // a square
        }

        float size = (IsBig && !growByScaling ? bigBlipSize : blipSize) * 1.6f;
        cameraMarker.color = cameraColour;
        cameraMarker.rectTransform.sizeDelta = new Vector2(size, size);
        cameraMarker.rectTransform.SetAsFirstSibling();   // behind the blips
        PlaceOnMap(cameraMarker.rectTransform, isoCamera.transform.position);
    }

    Image MakeDot(string dotName)
    {
        GameObject dot = new GameObject(dotName, typeof(RectTransform), typeof(Image));
        dot.transform.SetParent(mapImage.rectTransform, false);
        Image image = dot.GetComponent<Image>();
        image.sprite = blipSprite;
        image.raycastTarget = false;   // clicks go through to the map
        return image;
    }

    // puts a UI element over the spot on the map matching a world position
    void PlaceOnMap(RectTransform element, Vector3 worldPosition)
    {
        Vector2 normalised = WorldToMap(worldPosition);
        element.anchorMin = normalised;
        element.anchorMax = normalised;
        element.pivot = new Vector2(0.5f, 0.5f);
        element.anchoredPosition = Vector2.zero;
    }

    // world position -> 0..1 across the map (smooth, so blips glide as units walk)
    Vector2 WorldToMap(Vector3 worldPosition)
    {
        Gridman grid = Gridman.Instance;
        Vector3 corner = grid.GridToWorld(Vector2Int.zero);   // centre of tile (0,0)
        float tileX = (worldPosition.x - corner.x) / grid.cellSize;
        float tileY = (worldPosition.z - corner.z) / grid.cellSize;
        return new Vector2(Mathf.Clamp01((tileX + 0.5f) / grid.width),
                           Mathf.Clamp01((tileY + 0.5f) / grid.height));
    }

    // ------------------------------------------------------------------------
    // CLICKING AND RESIZING
    // ------------------------------------------------------------------------
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (!IsBig)
        {
            SetBig(true);
            return;
        }

        if (!clickToMoveCamera || isoCamera == null || mapImage == null) return;

        // where on the map did we click?
        RectTransform rect = mapImage.rectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out Vector2 local))
            return;

        Vector2 normalised = Rect.PointToNormalized(rect.rect, local);
        if (normalised.x <= 0f || normalised.x >= 1f || normalised.y <= 0f || normalised.y >= 1f) return;   // clicked the frame, not the map

        Gridman grid = Gridman.Instance;
        Vector2Int tile = new Vector2Int(Mathf.FloorToInt(normalised.x * grid.width),
                                         Mathf.FloorToInt(normalised.y * grid.height));
        isoCamera.FocusOn(grid.GridToWorld(tile));
    }

    public void SetBig(bool big)
    {
        if (big == IsBig || bigMapSlot == null) return;
        IsBig = big;
        ShowBigExtras(big);

        if (resizing != null) StopCoroutine(resizing);

        if (!big)
        {
            resizing = StartCoroutine(ResizeTo(smallAnchorMin, smallAnchorMax, smallPivot, smallPosition, smallSize, smallScale));
        }
        else if (growByScaling)
        {
            // keep the panel's own size, move it to the slot, and zoom it up to fill the slot
            Vector2 slotSize = SizeOf(bigMapSlot);
            Vector2 panelSize = SizeOf(panel);
            float zoom = Mathf.Min(slotSize.x / Mathf.Max(panelSize.x, 1f),
                                   slotSize.y / Mathf.Max(panelSize.y, 1f));
            resizing = StartCoroutine(ResizeTo(bigMapSlot.anchorMin, bigMapSlot.anchorMax, bigMapSlot.pivot,
                                               bigMapSlot.anchoredPosition, smallSize, smallScale * zoom));
        }
        else
        {
            resizing = StartCoroutine(ResizeTo(bigMapSlot.anchorMin, bigMapSlot.anchorMax, bigMapSlot.pivot,
                                               bigMapSlot.anchoredPosition, bigMapSlot.sizeDelta, smallScale));
        }
    }

    IEnumerator ResizeTo(Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size, Vector3 scale)
    {
        Vector2 startMin = panel.anchorMin, startMax = panel.anchorMax, startPivot = panel.pivot;
        Vector2 startPosition = panel.anchoredPosition, startSize = panel.sizeDelta;
        Vector3 startScale = panel.localScale;

        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(t + Time.unscaledDeltaTime / resizeTime, 1f);
            float eased = t * t * (3f - 2f * t);
            panel.anchorMin = Vector2.Lerp(startMin, anchorMin, eased);
            panel.anchorMax = Vector2.Lerp(startMax, anchorMax, eased);
            panel.pivot = Vector2.Lerp(startPivot, pivot, eased);
            panel.anchoredPosition = Vector2.Lerp(startPosition, position, eased);
            panel.sizeDelta = Vector2.Lerp(startSize, size, eased);
            panel.localScale = Vector3.Lerp(startScale, scale, eased);
            yield return null;
        }
        resizing = null;
    }

    // how big a UI element is on screen (works even while it's hidden)
    static Vector2 SizeOf(RectTransform rt)
    {
        Vector2 size = new Vector2(rt.rect.width, rt.rect.height);
        if (size.x < 1f || size.y < 1f) size = rt.sizeDelta;
        return size;
    }

    void ShowBigExtras(bool show)
    {
        if (showWhenBig == null) return;
        foreach (GameObject extra in showWhenBig)
            if (extra != null) extra.SetActive(show);
    }
} 