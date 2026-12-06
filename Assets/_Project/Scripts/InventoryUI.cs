using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class InventoryUI : MonoBehaviour
{
    [System.Serializable]
    public class ItemIcon
    {
        public MaterialType type;
        public Sprite sprite;
    }

    private class SlotView
    {
        public RectTransform rt;
        public Image bg;
        public Outline outline;
        public Image icon;
        public Text glyph;
        public Text count;
        public bool hasTip;
        public string tipTitle;
        public string tipBody;
        public Color tipColor;
    }

    [SerializeField] private bool isInBase = false;
    [SerializeField] private ItemIcon[] icons = new ItemIcon[0];

    private const int Columns = 6;
    private const int MaxGridSlots = 30;
    private const int StashSlots = 18;
    private const float SlotSize = 80f;
    private const float SlotStep = 88f;
    private const float GridX = 360f;
    private const float GridY = 104f;

    private static readonly Color Green = new Color(0.45f, 0.95f, 0.5f);
    private static readonly Color Gold = new Color(1f, 0.85f, 0.4f);
    private static readonly Color Red = new Color(0.85f, 0.25f, 0.25f);
    private static readonly Color Yellow = new Color(0.95f, 0.8f, 0.3f);
    private static readonly Color SlotEmpty = new Color(0.11f, 0.11f, 0.14f, 1f);
    private static readonly Color EmptyOutline = new Color(0.22f, 0.22f, 0.27f, 1f);
    private static readonly Color EquipColor = new Color(0.35f, 0.6f, 0.95f);
    private static readonly Color Muted = new Color(0.55f, 0.58f, 0.65f);

    private static readonly Color[] RarityColors =
    {
        new Color(0.62f, 0.62f, 0.66f),
        new Color(0.4f, 0.8f, 0.45f),
        new Color(0.35f, 0.6f, 0.95f),
        new Color(0.7f, 0.45f, 0.9f)
    };

    private static readonly string[] RarityNames = { "Common", "Uncommon", "Rare", "Epic" };

    private Font font;
    private Canvas canvas;
    private GameObject root;
    private MaterialType[] types;
    private bool isOpen;

    private Text titleText, creditsText, gridLabel, capText;
    private RectTransform capFill;
    private Image capFillImage;

    private readonly List<SlotView> gridSlots = new List<SlotView>();
    private readonly SlotView[] equipSlots = new SlotView[3];
    private readonly Text[] equipTexts = new Text[3];

    private Image chipFilterBg, chipLampBg;
    private Text chipFilterText, chipLampText;

    private RectTransform tipRoot;
    private Text tipTitle, tipBody;

    private readonly List<MaterialType> entryTypes = new List<MaterialType>();
    private readonly List<int> entryCounts = new List<int>();

    private void Awake()
    {
        GameInventory.EnsureExists();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        types = (MaterialType[])System.Enum.GetValues(typeof(MaterialType));
        BuildUI();
        root.SetActive(false);
    }

    private void Update()
    {
        if (ReadTogglePressed())
        {
            isOpen = !isOpen;
            root.SetActive(isOpen);
        }

        if (isInBase && ReadCheatPressed())
        {
            GameInventory.EnsureExists().ActivateBaseMaterialCheat();
            isOpen = true;
            root.SetActive(true);
        }

        if (!isOpen) return;

        Refresh();
        UpdateTooltip();
    }

    private bool ReadTogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null) return false;
        return Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.iKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I);
#endif
    }

    private bool ReadCheatPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F1);
#endif
    }

    private Vector2 ReadMousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    private static int Rarity(MaterialType t)
    {
        int p = ItemInfo.GetSellPrice(t);
        if (p >= 90000) return 3;
        if (p >= 30000) return 2;
        if (p >= 15000) return 1;
        return 0;
    }

    private static string Glyph(MaterialType t)
    {
        switch (t)
        {
            case MaterialType.Charcoal: return "CH";
            case MaterialType.FilterCloth: return "FC";
            case MaterialType.WaterPipe: return "WP";
            case MaterialType.Lamp: return "LP";
            case MaterialType.Wiring: return "WR";
            case MaterialType.Compressor: return "CP";
            case MaterialType.EngineParts: return "EN";
            case MaterialType.Fuel: return "FU";
            default: return "??";
        }
    }

    private static string Describe(MaterialType t)
    {
        switch (t)
        {
            case MaterialType.Charcoal: return "Water filter part 1/3. Needed to build the base water filtration system.";
            case MaterialType.FilterCloth: return "Water filter part 2/3. Needed to build the base water filtration system.";
            case MaterialType.WaterPipe: return "Water filter part 3/3. Needed to build the base water filtration system.";
            case MaterialType.Lamp: return "Lights up the safe house. Build it at the base lamp spot.";
            case MaterialType.Wiring: return "Infrastructure part for repairing base facilities. Found in guarded boss areas.";
            case MaterialType.Compressor: return "Heavy infrastructure part for base upgrades. Found in guarded boss areas.";
            case MaterialType.EngineParts: return "Heavy infrastructure part for the generator. Found in guarded boss areas.";
            case MaterialType.Fuel: return "Keeps the base generator and heater running.";
            default: return "";
        }
    }

    private Sprite FindIcon(MaterialType t)
    {
        if (icons == null) return null;
        foreach (ItemIcon ic in icons)
            if (ic != null && ic.type == t && ic.sprite != null) return ic.sprite;
        return null;
    }

    private void Refresh()
    {
        GameInventory inv = GameInventory.EnsureExists();

        titleText.text = isInBase ? "SAFE HOUSE  -  STASH & LOADOUT" : "RAID  -  BACKPACK & LOADOUT";
        creditsText.text = "CREDITS  " + inv.Currency.ToString("N0") + " CR";

        RefreshEquipment(inv);
        RefreshGrid(inv);

        SetChip(chipFilterBg, chipFilterText, "WATER FILTER", inv.IsFiltrationBuilt);
        SetChip(chipLampBg, chipLampText, "BASE LAMP", inv.IsLampBuilt);
    }

    private void RefreshEquipment(GameInventory inv)
    {
        bool hasHelmet = inv.HasEquippedHelmet;
        SetEquip(0, "HD", "HELMET", hasHelmet,
            hasHelmet ? "Equipped" : "Empty",
            hasHelmet
                ? Mathf.RoundToInt(inv.EquippedHelmetSaveChance * 100f) + "% headshot save"
                : (isInBase ? "Buy one at the Flea Market [M]" : "Nothing equipped"));

        bool hasArmor = inv.HasEquippedBodyArmor;
        SetEquip(1, "BA", "BODY ARMOR", hasArmor,
            hasArmor ? "Equipped" : "Empty",
            hasArmor
                ? "-" + Mathf.RoundToInt(inv.EquippedBodyArmorReduction * 100f) + "% torso damage"
                : (isInBase ? "Buy one at the Flea Market [M]" : "Nothing equipped"));

        bool hasOptic = inv.EquippedScopeMultiplier > 1.001f;
        SetEquip(2, "OP", "OPTIC", hasOptic,
            inv.EquippedScopeName,
            inv.EquippedScopeMultiplier.ToString("F2") + "x accuracy");
    }

    private void SetEquip(int index, string glyph, string header, bool equipped, string line1, string line2)
    {
        Color c = equipped ? EquipColor : Muted;
        SlotView s = equipSlots[index];
        s.bg.color = equipped ? Color.Lerp(SlotEmpty, c, 0.18f) : SlotEmpty;
        s.outline.effectColor = equipped ? c : EmptyOutline;
        s.glyph.text = glyph;
        s.glyph.color = c;
        s.count.text = "";

        equipTexts[index].text =
            "<size=17><color=#8b92a0>" + header + "</color></size>\n<b>" + line1 + "</b>\n" + line2;

        s.hasTip = true;
        s.tipTitle = header;
        s.tipColor = c;
        s.tipBody = line1 + "\n" + line2;
    }

    private void RefreshGrid(GameInventory inv)
    {
        entryTypes.Clear();
        entryCounts.Clear();
        int totalUnits = 0;

        foreach (MaterialType t in types)
        {
            int c = isInBase ? inv.GetStashCount(t) : inv.GetBackpackCount(t);
            if (c <= 0) continue;
            totalUnits += c;

            if (isInBase)
            {
                entryTypes.Add(t);
                entryCounts.Add(c);
            }
            else
            {
                for (int k = 0; k < c; k++)
                {
                    entryTypes.Add(t);
                    entryCounts.Add(1);
                }
            }
        }

        int visible = isInBase
            ? StashSlots
            : Mathf.Clamp(Mathf.Max(inv.BackpackCapacity, entryTypes.Count), 1, MaxGridSlots);

        for (int i = 0; i < gridSlots.Count; i++)
        {
            SlotView s = gridSlots[i];
            bool active = i < visible;
            if (s.rt.gameObject.activeSelf != active) s.rt.gameObject.SetActive(active);
            if (!active) continue;

            if (i < entryTypes.Count) FillSlot(s, inv, entryTypes[i], entryCounts[i]);
            else ClearSlot(s);
        }

        if (isInBase)
        {
            gridLabel.text = "STASH  -  SAFE AT BASE";
            capText.text = "ITEM TYPES: " + entryTypes.Count + "     TOTAL ITEMS: " + totalUnits;
            capFill.anchorMax = new Vector2(0f, 1f);
        }
        else
        {
            gridLabel.text = "RAID BACKPACK  -  LOST ON DEATH";
            int cap = Mathf.Max(1, inv.BackpackCapacity);
            float r = Mathf.Clamp01((float)totalUnits / cap);
            capFill.anchorMax = new Vector2(r, 1f);
            capFillImage.color = r >= 1f ? Red : (r >= 0.7f ? Yellow : Green);
            capText.text = "CAPACITY  " + totalUnits + " / " + cap;
        }
    }

    private void FillSlot(SlotView s, GameInventory inv, MaterialType t, int count)
    {
        int rarity = Rarity(t);
        Color rc = RarityColors[rarity];

        s.bg.color = Color.Lerp(SlotEmpty, rc, 0.18f);
        s.outline.effectColor = rc;

        Sprite sp = FindIcon(t);
        s.icon.enabled = sp != null;
        s.icon.sprite = sp;
        s.glyph.text = sp == null ? Glyph(t) : "";
        s.glyph.color = rc;
        s.count.text = count > 1 ? "x" + count : "";

        int owned = isInBase ? inv.GetStashCount(t) : inv.GetBackpackCount(t);
        s.hasTip = true;
        s.tipTitle = ItemInfo.GetName(t);
        s.tipColor = rc;
        s.tipBody = RarityNames[rarity] + "\nValue: " + ItemInfo.GetSellPrice(t).ToString("N0") + " CR\n\n" +
                    Describe(t) + "\n\n" + (isInBase ? "In stash: " : "In backpack: ") + owned;
    }

    private void ClearSlot(SlotView s)
    {
        s.bg.color = SlotEmpty;
        s.outline.effectColor = EmptyOutline;
        s.icon.enabled = false;
        s.glyph.text = "";
        s.count.text = "";
        s.hasTip = false;
    }

    private void SetChip(Image bg, Text label, string name, bool online)
    {
        bg.color = online ? new Color(0.12f, 0.28f, 0.16f, 1f) : new Color(0.14f, 0.14f, 0.18f, 1f);
        label.text = name + ":  " + (online ? "ONLINE" : "NOT BUILT");
        label.color = online ? Green : Muted;
    }

    private void UpdateTooltip()
    {
        Vector2 mouse = ReadMousePosition();
        SlotView hovered = null;

        for (int i = 0; i < gridSlots.Count; i++)
        {
            SlotView s = gridSlots[i];
            if (s.rt.gameObject.activeSelf && s.hasTip &&
                RectTransformUtility.RectangleContainsScreenPoint(s.rt, mouse, null))
            {
                hovered = s;
                break;
            }
        }

        if (hovered == null)
        {
            for (int i = 0; i < equipSlots.Length; i++)
            {
                SlotView s = equipSlots[i];
                if (s.hasTip && RectTransformUtility.RectangleContainsScreenPoint(s.rt, mouse, null))
                {
                    hovered = s;
                    break;
                }
            }
        }

        if (hovered == null)
        {
            if (tipRoot.gameObject.activeSelf) tipRoot.gameObject.SetActive(false);
            return;
        }

        tipTitle.text = hovered.tipTitle;
        tipTitle.color = hovered.tipColor;
        tipBody.text = hovered.tipBody;
        if (!tipRoot.gameObject.activeSelf) tipRoot.gameObject.SetActive(true);

        float px = mouse.x > Screen.width * 0.6f ? 1f : 0f;
        float py = mouse.y < Screen.height * 0.35f ? 0f : 1f;
        tipRoot.pivot = new Vector2(px, py);

        float scale = canvas.scaleFactor;
        float ox = (px > 0.5f ? -18f : 18f) * scale;
        float oy = (py > 0.5f ? -18f : 18f) * scale;
        tipRoot.position = new Vector3(mouse.x + ox, mouse.y + oy, 0f);
    }

    private void BuildUI()
    {
        var canvasGO = new GameObject("InventoryCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        BuildHintButton(canvasGO.transform);

        Image dim = NewImage("Dim", canvasGO.transform, new Color(0f, 0f, 0f, 0.6f));
        root = dim.gameObject;
        Stretch(dim.rectTransform);

        Image panelImg = NewImage("Panel", root.transform, new Color(0.07f, 0.07f, 0.09f, 0.98f));
        var panelOutline = panelImg.gameObject.AddComponent<Outline>();
        panelOutline.effectColor = new Color(0.3f, 0.3f, 0.36f, 1f);
        panelOutline.effectDistance = new Vector2(2f, -2f);

        RectTransform prt = panelImg.rectTransform;
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = new Vector2(70f, 0f);
        prt.sizeDelta = new Vector2(980f, 600f);
        Transform p = panelImg.transform;

        Image header = NewImage("Header", p, new Color(0.11f, 0.11f, 0.14f, 1f));
        Place(header.rectTransform, 0f, 0f, 980f, 56f);

        titleText = NewText("Title", p, 28, TextAnchor.MiddleLeft, true);
        Place(titleText.rectTransform, 24f, 0f, 560f, 56f);

        creditsText = NewText("Credits", p, 24, TextAnchor.MiddleRight, true);
        creditsText.color = Gold;
        Place(creditsText.rectTransform, 560f, 0f, 396f, 56f);

        Text equipLabel = NewText("EquipLabel", p, 20, TextAnchor.MiddleLeft, true);
        equipLabel.text = "EQUIPMENT";
        equipLabel.color = Muted;
        Place(equipLabel.rectTransform, 24f, 72f, 290f, 28f);

        for (int i = 0; i < 3; i++)
        {
            float y = 104f + i * 116f;
            SlotView s = BuildSlot(p, "Equip_" + i);
            Place(s.rt, 24f, y, 96f, 96f);
            equipSlots[i] = s;

            Text label = NewText("EquipText_" + i, p, 20, TextAnchor.MiddleLeft, false);
            Place(label.rectTransform, 134f, y, 190f, 96f);
            equipTexts[i] = label;
        }

        BuildChip(p, 456f, out chipFilterBg, out chipFilterText);
        BuildChip(p, 504f, out chipLampBg, out chipLampText);

        gridLabel = NewText("GridLabel", p, 20, TextAnchor.MiddleLeft, true);
        gridLabel.color = Muted;
        Place(gridLabel.rectTransform, GridX, 72f, 596f, 28f);

        for (int i = 0; i < MaxGridSlots; i++)
        {
            SlotView s = BuildSlot(p, "Slot_" + i);
            int col = i % Columns;
            int row = i / Columns;
            Place(s.rt, GridX + col * SlotStep, GridY + row * SlotStep, SlotSize, SlotSize);
            gridSlots.Add(s);
        }

        Image capBg = NewImage("CapBar", p, new Color(0.14f, 0.14f, 0.18f, 1f));
        Place(capBg.rectTransform, GridX, 548f, 520f, 28f);

        capFillImage = NewImage("CapFill", capBg.transform, Green);
        capFill = capFillImage.rectTransform;
        capFill.anchorMin = new Vector2(0f, 0f);
        capFill.anchorMax = new Vector2(0f, 1f);
        capFill.offsetMin = Vector2.zero;
        capFill.offsetMax = Vector2.zero;

        capText = NewText("CapText", capBg.transform, 18, TextAnchor.MiddleCenter, true);
        Stretch(capText.rectTransform);

        BuildTooltip(root.transform);
    }

    private void BuildTooltip(Transform parent)
    {
        Image bg = NewImage("Tooltip", parent, new Color(0.04f, 0.04f, 0.06f, 0.97f));
        var outline = bg.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.4f, 0.4f, 0.45f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);

        tipRoot = bg.rectTransform;
        tipRoot.anchorMin = tipRoot.anchorMax = new Vector2(0.5f, 0.5f);
        tipRoot.pivot = new Vector2(0f, 1f);
        tipRoot.sizeDelta = new Vector2(300f, 100f);

        var vlg = bg.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 12, 12);
        vlg.spacing = 6;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var fitter = bg.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        tipTitle = NewText("TipTitle", bg.transform, 24, TextAnchor.UpperLeft, true);
        tipBody = NewText("TipBody", bg.transform, 19, TextAnchor.UpperLeft, false);
        tipBody.color = new Color(0.8f, 0.82f, 0.88f);

        bg.gameObject.SetActive(false);
    }

    private void BuildChip(Transform parent, float y, out Image bg, out Text label)
    {
        bg = NewImage("Chip", parent, new Color(0.14f, 0.14f, 0.18f, 1f));
        Place(bg.rectTransform, 24f, y, 298f, 40f);
        label = NewText("ChipText", bg.transform, 19, TextAnchor.MiddleCenter, true);
        Stretch(label.rectTransform);
    }

    private SlotView BuildSlot(Transform parent, string slotName)
    {
        Image bg = NewImage(slotName, parent, SlotEmpty);
        Outline outline = bg.gameObject.AddComponent<Outline>();
        outline.effectDistance = new Vector2(2f, -2f);
        outline.effectColor = EmptyOutline;

        Image icon = NewImage("Icon", bg.transform, Color.white);
        icon.rectTransform.anchorMin = Vector2.zero;
        icon.rectTransform.anchorMax = Vector2.one;
        icon.rectTransform.offsetMin = new Vector2(10f, 10f);
        icon.rectTransform.offsetMax = new Vector2(-10f, -10f);
        icon.preserveAspect = true;
        icon.enabled = false;

        Text glyph = NewText("Glyph", bg.transform, 28, TextAnchor.MiddleCenter, true);
        Stretch(glyph.rectTransform);

        Text count = NewText("Count", bg.transform, 20, TextAnchor.LowerRight, true);
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = new Vector2(0f, 4f);
        count.rectTransform.offsetMax = new Vector2(-6f, 0f);
        count.gameObject.AddComponent<Shadow>();

        return new SlotView
        {
            rt = bg.rectTransform,
            bg = bg,
            outline = outline,
            icon = icon,
            glyph = glyph,
            count = count
        };
    }

    private void BuildHintButton(Transform canvasTransform)
    {
        Image box = NewImage("HintButton", canvasTransform, new Color(0.22f, 0.22f, 0.24f, 0.95f));
        var outline = box.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        outline.effectDistance = new Vector2(2f, -2f);

        RectTransform rt = box.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -24f);
        rt.sizeDelta = new Vector2(300f, 56f);

        Text label = NewText("Label", box.transform, 26, TextAnchor.MiddleCenter, true);
        label.text = "[TAB / I] INVENTORY";
        Stretch(label.rectTransform);
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private RectTransform NewRect(string n, Transform parent)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private Image NewImage(string n, Transform parent, Color c)
    {
        var img = NewRect(n, parent).gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    private Text NewText(string n, Transform parent, int size, TextAnchor anchor, bool bold)
    {
        var t = NewRect(n, parent).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.alignment = anchor;
        t.color = Color.white;
        return t;
    }
}