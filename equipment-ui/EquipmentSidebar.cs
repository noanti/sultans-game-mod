using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using Il2CppInterop.Runtime;
using Object = UnityEngine.Object;
using BepInEx.Logging;

namespace SultanEquipment;

public sealed class EquipmentSidebar : IDisposable
{
    private const float PanelWidth = 256, Width = 240, CellWidth = 118, CellHeight = 36, Gap = 4,
        EquipmentX = 104, StatusX = 204, BackpackTop = 74;
    private readonly NativeOverviewSkin _skin = new();
    private readonly EquipmentIcons _icons = new();
    private readonly GameObject _root, _panel, _tab;
    private readonly RectTransform _content, _characters, _tooltip, _ghost,
        _inventoryViewport, _header, _rosterViewport;
    private readonly TMP_FontAsset _font;
    private readonly TextMeshProUGUI _tooltipText, _ghostText;
    private Button? _hovered;
    private readonly ScrollRect _scroll, _characterScroll;
    private readonly UnityEngine.UI.Toggle _visibility;
    private readonly NativeButtonActions _clicks;
    private readonly NativeDragActions _drags;
    private readonly OverviewInputGate _input;
    private readonly Action<int> _select, _showCharacter, _think, _openRite;
    private readonly List<GameObject> _rows = new();
    private OverviewSnapshot? _previous, _pending;
    private readonly Color _text = new(0.93f, 0.88f, 0.76f);
    private readonly Color _muted = new(0.67f, 0.66f, 0.61f);

    public bool IsDragging => _drags.IsDragging;

    public EquipmentSidebar(Action<int> select, Action<int> showCharacter, Func<int, bool> place, Func<bool> placing, Action<int> think,
        Action<int> openRite, Func<int, bool> canDrag, Action<int, int> move,
        ManualLogSource log)
    {
        _select = select; _showCharacter = showCharacter; _think = think; _openRite = openRite;
        _font = Resources.FindObjectsOfTypeAll<TMP_Text>()
            .FirstOrDefault(text => text.font != null)?.font
            ?? throw new InvalidOperationException("Waiting for the game's Chinese TMP font.");
        _root = Node("SultanEquipmentSidebar", null).gameObject;
        Object.DontDestroyOnLoad(_root);
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        _root.AddComponent<GraphicRaycaster>();
        _clicks = new NativeButtonActions(log);

        var panel = Node("EquipmentOverview", _root.transform);
        panel.anchorMin = panel.anchorMax = new Vector2(0, 0.5f);
        panel.pivot = new Vector2(0, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(PanelWidth, 518);
        _panel = panel.gameObject;
        _skin.Paint(panel);
        Label(panel, "装备人物一览", 24, 10, 180, 34, 22, _text);
        var collapse = CloseButton(panel);
        _clicks.BindPersistent(collapse, () => SetExpanded(false));
        var tab = Node("EquipmentTab", _root.transform);
        tab.anchorMin = tab.anchorMax = tab.pivot = new Vector2(0, 0.5f);
        tab.sizeDelta = new Vector2(36, 116);
        _tab = tab.gameObject;
        _skin.Paint(tab);
        Label(tab, "一\n览", 7, 22, 26, 72, 21, _text);
        _visibility = tab.gameObject.AddComponent<UnityEngine.UI.Toggle>();
        _visibility.targetGraphic = tab.gameObject.GetComponent<Image>();
        _visibility.isOn = true;
        _visibility.onValueChanged.AddListener(
            Il2CppSystem.Delegate.CreateDelegate(Il2CppType.Of<UnityAction<bool>>(),
                _panel, "SetActive").Cast<UnityAction<bool>>());
        _tab.SetActive(false);

        Divider(panel, "TitleDivider", 8, 44);
        Label(panel, "装备", 8, 46, Width, 24, 19, _text);
        var inventoryViewport = Node("BackpackViewport", panel);
        _inventoryViewport = inventoryViewport;
        Top(inventoryViewport, 8, BackpackTop, Width, 3 * CellHeight + 2 * Gap);
        (_content, _scroll) = Scroller(inventoryViewport, "Backpack");
        var header = Node("CharacterHeader", panel);
        _header = header;
        Top(header, 8, 224, Width, 30);
        Paint(header, new Color(0.26f, 0.21f, 0.11f, 0.58f));
        Label(header, "名字", 6, 0, EquipmentX - 10, 30, 17, _text);
        Label(header, "装备栏", EquipmentX, 0, StatusX - EquipmentX - Gap, 30, 17, _text);
        Label(header, "状态", StatusX, 0, Width - StatusX, 30, 17, _text);
        var rosterViewport = Node("CharacterViewport", panel);
        _rosterViewport = rosterViewport;
        rosterViewport.anchorMin = Vector2.zero;
        rosterViewport.anchorMax = Vector2.one;
        rosterViewport.offsetMin = new Vector2(8, 12);
        rosterViewport.offsetMax = new Vector2(-8, -259);
        (_characters, _characterScroll) = Scroller(rosterViewport, "Characters");

        _tooltip = Node("EquipmentTooltip", _root.transform);
        Top(_tooltip, 0, 0, 300, 80);
        _skin.Paint(_tooltip, 12);
        _tooltip.GetComponent<Image>().raycastTarget = false;
        _tooltipText = Label(_tooltip, "", 12, 12, 276, 56, 18, new Color(0.69f, 0.80f, 0.66f));
        HideTooltip();
        _ghost = Node("EquipmentDrag", _root.transform);
        Top(_ghost, 0, 0, CellWidth, CellHeight);
        _skin.Paint(_ghost, 12);
        _ghost.GetComponent<Image>().raycastTarget = false;
        _ghostText = Label(_ghost, "", 8, 4, CellWidth - 16, CellHeight - 8, 18, _text);
        _ghost.gameObject.SetActive(false);
        try
        {
            _drags = new NativeDragActions(canDrag, move, ShowGhost,
                () => _ghost.gameObject.SetActive(false), place, log);
            _input = new OverviewInputGate(ContainsPointer, () => _drags.IsInteracting || placing(), log);
        }
        catch { _drags?.Dispose(); _clicks.Dispose(); Object.Destroy(_root); throw; }
        _drags.Bind(inventoryViewport.gameObject, _scroll, character: 0, viewport: true);
        _drags.Bind(rosterViewport.gameObject, _characterScroll, viewport: true);
    }

    public void SetVisible(bool visible)
    {
        if (!visible) { HideTooltip(); _drags.Cancel(); }
        _root.SetActive(visible);
    }

    public void UpdateHover()
    {
        _drags.Tick();
        var scale = Mathf.Min(1, _root.GetComponent<RectTransform>().rect.width / (5 * PanelWidth));
        if (scale > 0 && _panel.transform.localScale.x != scale)
            _panel.transform.localScale = Vector3.one * scale;
        _tab.SetActive(!_visibility.isOn);
        if (!_panel.activeInHierarchy)
        {
            HideTooltip();
            if (_drags.IsInteracting) _drags.Cancel();
        }
        else
        {
            ApplyPending();
            if (_hovered != null && !_hovered.IsActive()) HideTooltip();
        }
    }

    public bool Refresh(OverviewSnapshot snapshot)
    {
        if (IsDragging) return false;
        var previous = _pending ?? _previous;
        if (previous != null && previous.Equipment.SequenceEqual(snapshot.Equipment) &&
            previous.Characters.SequenceEqual(snapshot.Characters)) return false;
        // Inactive TMP labels have not run Awake; measure them only after the panel opens.
        if (!_panel.activeInHierarchy)
        {
            _pending = new(snapshot.Equipment.ToArray(), snapshot.Characters.ToArray());
            return true;
        }
        _pending = null;
        var reset = _previous == null;
        _previous = new(snapshot.Equipment.ToArray(), snapshot.Characters.ToArray());
        HideTooltip();
        foreach (var row in _rows) { row.SetActive(false); Object.Destroy(row); }
        _rows.Clear(); _clicks.Clear(); _drags.Clear();
        _drags.Bind(_scroll.gameObject, _scroll, character: 0, viewport: true);
        _drags.Bind(_characterScroll.gameObject, _characterScroll, viewport: true);
        var loose = snapshot.Equipment.Where(item => item.OwnerUid == 0).ToArray();
        var x = 0f;
        var y = 0f;
        var column = 0;
        for (var i = 0; i < loose.Length; i++)
        {
            var item = loose[i];
            var rect = Node($"Equipment-{item.Uid}", _content);
            Top(rect, 0, 0, Width, CellHeight);
            EquipmentCell(rect, item, _scroll, 0);
            if (column > 0 && (column == 3 || x + rect.sizeDelta.x > Width))
            {
                x = 0;
                y += CellHeight + Gap;
                column = 0;
            }
            rect.anchoredPosition = new Vector2(x, -y);
            x += rect.sizeDelta.x + Gap;
            column++;
            _rows.Add(rect.gameObject);
        }
        if (loose.Length == 0)
            _rows.Add(Label(_content, "暂无未穿戴装备", 10, 6, Width - 20, 32, 18, _muted).gameObject);
        var contentHeight = y + CellHeight;
        _content.sizeDelta = new Vector2(0, contentHeight);
        var viewportHeight = Math.Min(3 * CellHeight + 2 * Gap, contentHeight);
        _inventoryViewport.sizeDelta = new Vector2(Width, viewportHeight);
        var headerY = BackpackTop + viewportHeight + 10;
        _header.anchoredPosition = new Vector2(8, -headerY);
        _rosterViewport.offsetMax = new Vector2(-8, -(headerY + 35));
        y = 0;
        var byOwner = snapshot.Equipment.ToLookup(item => item.OwnerUid);
        foreach (var character in snapshot.Characters)
        {
            var row = Node($"Character-{character.Uid}", _characters);
            Top(row, 0, y, Width, 36);
            Paint(row, new Color(0.08f, 0.065f, 0.035f, 0.60f));
            _drags.Bind(row.gameObject, _characterScroll, character: character.Uid);
            var nameX = 6;
            var nameWidth = EquipmentX - Gap - nameX - (character.CanThink ? 22 : 0);
            var name = Label(row, character.Name, nameX, 4,
                nameWidth, 28, 17, RarityColor(character.Rarity));
            var cellX = EquipmentX;
            var cellY = 5f;
            foreach (var item in byOwner[character.Uid])
            {
                var cell = Node($"Worn-{item.Uid}", row);
                Top(cell, cellX, cellY, 26, 26);
                EquipmentCell(cell, item, _characterScroll, character.Uid);
                if (cellX > EquipmentX && cellX + cell.sizeDelta.x > StatusX - Gap)
                {
                    cellX = EquipmentX;
                    cellY += 30;
                }
                cell.anchoredPosition = new Vector2(cellX, -cellY);
                cellX += cell.sizeDelta.x + Gap;
            }
            var height = Math.Max(36, cellY + 31);
            row.sizeDelta = new Vector2(Width, height);
            name.rectTransform.sizeDelta = new Vector2(nameWidth, height - 8);
            var nameButton = Clickable(name.gameObject, name);
            _clicks.Bind(nameButton, () => { if (!_drags.SuppressClick) _showCharacter(character.Uid); });
            _clicks.BindHover(nameButton, position =>
                ShowTooltip(nameButton, character.Name + "\n" + character.Attributes, position), HideTooltip);
            _drags.Bind(name.gameObject, _characterScroll, character: character.Uid);
            if (character.Locked)
            {
                var lockButton = LockIcon(row, StatusX + 6, (height - 28) / 2,
                    StateColor(character.State));
                _clicks.Bind(lockButton, () => { if (!_drags.SuppressClick) _openRite(character.Uid); });
                _clicks.BindHover(lockButton, position =>
                    ShowTooltip(lockButton, character.LockedRiteName, position), HideTooltip);
                _drags.Bind(lockButton.gameObject, _characterScroll, character: character.Uid);
            }
            if (character.CanPlace)
            {
                var hand = HandIcon(row, StatusX + 6, (height - 28) / 2);
                _clicks.BindHover(hand, position =>
                    ShowTooltip(hand, "按住拖动人物卡片", position), HideTooltip);
                _drags.BindPickup(hand.gameObject, _characterScroll, character.Uid);
            }
            if (character.CanThink)
            {
                var shownWidth = Math.Min(nameWidth, name.GetPreferredValues().x);
                name.rectTransform.sizeDelta = new Vector2(shownWidth, height - 8);
                var think = ThinkIcon(row, nameX + shownWidth + 4, (height - 24) / 2);
                think.interactable = !character.Locked;
                _clicks.Bind(think, () => { if (!_drags.SuppressClick) _think(character.Uid); });
                _clicks.BindHover(think, position => ShowTooltip(think, "寻思", position), HideTooltip);
                _drags.Bind(think.gameObject, _characterScroll, character: character.Uid);
            }
            _rows.Add(row.gameObject);
            y += height + 1;
        }
        if (snapshot.Characters.Count == 0)
            _rows.Add(Label(_characters, "目前没有人物", 10, 6, Width - 20, 32, 18, _muted).gameObject);
        _characters.sizeDelta = new Vector2(0, Math.Max(y, 36));
        Canvas.ForceUpdateCanvases();
        if (reset) { _scroll.verticalNormalizedPosition = 1; _characterScroll.verticalNormalizedPosition = 1; }
        return true;
    }

    private void EquipmentCell(RectTransform rect, EquipmentRow item, ScrollRect scroll, int owner)
    {
        Paint(rect, owner == 0 ? new Color(0.20f, 0.16f, 0.085f, 0.65f) : Color.clear);
        var button = Clickable(rect.gameObject, rect.GetComponent<Image>());
        _clicks.Bind(button, () => { if (!_drags.SuppressClick) _select(item.Uid); });
        if (owner == 0)
        {
            var label = Label(rect, item.Name, 6, 3, rect.sizeDelta.x - 12,
                rect.sizeDelta.y - 6, 17, RarityColor(item.Rarity));
            label.enableWordWrapping = false;
            var width = Math.Min(rect.sizeDelta.x - 12, Mathf.Ceil(label.GetPreferredValues().x));
            label.rectTransform.sizeDelta = new Vector2(width, rect.sizeDelta.y - 6);
            rect.sizeDelta = new Vector2(width + 12, rect.sizeDelta.y);
        }
        else
        {
            var glyph = Node("Icon-" + item.Icon, rect);
            Top(glyph, 2, 2, 22, 22);
            var image = glyph.gameObject.AddComponent<Image>();
            image.sprite = _icons.Get(item.Icon);
            image.color = RarityColor(item.Rarity);
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        _clicks.BindHover(button, position =>
            ShowTooltip(button, item.Name + "\n属性加成\n" + item.Bonuses, position), HideTooltip);
        _drags.Bind(rect.gameObject, scroll, item.Uid, owner);
    }

    public void SetExpanded(bool expanded)
    {
        if (!expanded) { HideTooltip(); _drags.Cancel(); }
        _visibility.isOn = expanded;
        _tab.SetActive(!expanded);
        if (expanded) ApplyPending();
    }

    private void ApplyPending()
    {
        if (_pending == null || !_panel.activeInHierarchy || IsDragging) return;
        var snapshot = _pending;
        _pending = null;
        Refresh(snapshot);
    }

    public static Color RarityColor(int rarity) => rarity switch
    {
        2 => new Color(0.48f, 0.79f, 0.45f),
        3 => new Color(0.72f, 0.83f, 0.98f),
        4 => new Color(1f, 0.80f, 0.28f),
        _ => new Color(0.67f, 0.69f, 0.70f)
    };

    public static Color StateColor(CharacterState state) => state switch
    {
        CharacterState.RunningRite => new Color(0.92f, 0.27f, 0.24f),
        CharacterState.WaitingRite => new Color(1f, 0.80f, 0.28f),
        _ => new Color(0.48f, 0.79f, 0.45f)
    };

    private void ShowTooltip(Button button, string text, Vector2 position)
    {
        if (!_panel.activeInHierarchy || IsDragging) return;
        _hovered = button;
        _tooltipText.text = text;
        var canvas = _root.GetComponent<RectTransform>();
        var height = Math.Min(canvas.rect.height - 16,
            _tooltipText.GetPreferredValues(_tooltipText.text, 276, float.PositiveInfinity).y + 24);
        _tooltip.sizeDelta = new Vector2(300, height);
        _tooltipText.rectTransform.sizeDelta = new Vector2(276, height - 24);
        PositionFloating(_tooltip, position, 300, height);
        _tooltip.gameObject.SetActive(true);
    }

    private void ShowGhost(int uid, Vector2 position)
    {
        HideTooltip();
        var equipment = _previous?.Equipment.FirstOrDefault(item => item.Uid == uid);
        if (equipment == null) return;
        _ghostText.text = equipment.Name;
        _ghostText.color = RarityColor(equipment.Rarity);
        PositionFloating(_ghost, position, CellWidth, CellHeight);
        _ghost.gameObject.SetActive(true);
    }

    private void PositionFloating(RectTransform rect, Vector2 position, float width, float height)
    {
        var canvas = _root.GetComponent<RectTransform>();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, position, null, out var point);
        var x = Mathf.Clamp(point.x + 14, canvas.rect.xMin + 8, canvas.rect.xMax - width - 8);
        var y = Mathf.Clamp(point.y - 14, canvas.rect.yMin + height + 8, canvas.rect.yMax - 8);
        rect.position = canvas.TransformPoint(new Vector3(x, y, 0));
        rect.SetAsLastSibling();
    }

    private void HideTooltip() { _hovered = null; _tooltip.gameObject.SetActive(false); }

    private bool ContainsPointer(Vector2 position) => _root.activeInHierarchy &&
        ((_panel.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(
            _panel.GetComponent<RectTransform>(), position)) ||
        (_tab.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(
            _visibility.GetComponent<RectTransform>(), position)));

    private static Button LockIcon(RectTransform parent, float x, float y, Color color) =>
        Icon(parent, "Lock", x, y, 24, 28, color,
            ("Body", 4f, 13f, 16f, 12f), ("ShackleTop", 7f, 5f, 10f, 3f),
            ("ShackleLeft", 7f, 8f, 3f, 7f), ("ShackleRight", 14f, 8f, 3f, 7f),
            ("Keyhole", 11f, 17f, 3f, 5f));

    private static Button ThinkIcon(RectTransform parent, float x, float y) =>
        Icon(parent, "Think", x, y, 18, 24, StateColor(CharacterState.WaitingRite),
            ("Stroke", 9f, 3f, 4f, 12f), ("Dot", 9f, 18f, 4f, 3f));

    private static Button HandIcon(RectTransform parent, float x, float y) =>
        Icon(parent, "Place", x, y, 24, 28, StateColor(CharacterState.Free),
            ("Index", 6f, 3f, 3f, 13f), ("Middle", 10f, 1f, 3f, 15f),
            ("Ring", 14f, 3f, 3f, 13f), ("Little", 18f, 6f, 3f, 10f),
            ("Palm", 6f, 13f, 15f, 9f), ("Thumb", 2f, 12f, 4f, 8f),
            ("Wrist", 9f, 22f, 10f, 4f));

    private static Button Icon(RectTransform parent, string name, float x, float y,
        float width, float height, Color color,
        params (string Name, float X, float Y, float Width, float Height)[] parts)
    {
        var icon = Node(name, parent);
        Top(icon, x, y, width, height);
        Paint(icon, Color.clear);
        foreach (var part in parts)
        {
            var rect = Node(part.Name, icon);
            Top(rect, part.X, part.Y, part.Width, part.Height);
            Paint(rect, part.Name == "Keyhole" ? new Color(0.12f, 0.13f, 0.14f) : color);
            rect.GetComponent<Image>().raycastTarget = false;
        }
        return Clickable(icon.gameObject, icon.GetComponent<Image>());
    }

    private static (RectTransform, ScrollRect) Scroller(RectTransform viewport, string name)
    {
        Paint(viewport, new Color(0, 0, 0, 0.01f));
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Node(name, viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = viewport;
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35; scroll.inertia = true;
        return (content, scroll);
    }

    private Button CloseButton(RectTransform parent)
    {
        var rect = Node("Close", parent);
        Top(rect, 216, 10, 32, 32);
        var background = rect.gameObject.AddComponent<Image>();
        background.sprite = _skin.CloseBackground;
        background.preserveAspect = true;
        var cross = Node("Image", rect);
        Top(cross, 7, 8, 18, 16);
        var image = cross.gameObject.AddComponent<Image>();
        image.sprite = _skin.CloseIcon;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return Clickable(rect.gameObject, rect.GetComponent<Image>());
    }

    private void Divider(RectTransform parent, string name, float x, float y)
    {
        var rect = Node(name, parent);
        Top(rect, x, y, Width, 3);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = _skin.Divider;
        image.raycastTarget = false;
    }

    private static Button Clickable(GameObject node, Graphic graphic)
    {
        graphic.raycastTarget = true;
        var button = node.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.None;
        var navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        return button;
    }

    private TextMeshProUGUI Label(Transform parent, string text, float x, float y,
        float width, float height, int size, Color color)
    {
        var rect = Node("Text", parent);
        Top(rect, x, y, width, height);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = _font; label.fontSize = size; label.text = text; label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping = true; label.richText = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Node(string name, Transform? parent)
    {
        var rect = new GameObject(name).AddComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Top(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Paint(RectTransform rect, Color color) => rect.gameObject.AddComponent<Image>().color = color;

    public void Dispose()
    {
        _input.Dispose(); _drags.Dispose(); _clicks.Dispose();
        Object.Destroy(_root); _icons.Dispose();
    }
}
