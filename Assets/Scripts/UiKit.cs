using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Building blocks for the ticket-booth look. Sizes use a 720-high canvas.</summary>
public static class UiKit
{
    public static readonly Color Paper = new Color(0.93f, 0.87f, 0.72f);
    public static readonly Color Ink = new Color(0.16f, 0.09f, 0.07f);
    public static readonly Color Blood = new Color(0.82f, 0.13f, 0.09f);
    public static readonly Color Amber = new Color(1f, 0.69f, 0.2f);
    public static readonly Color Dim = new Color(0.93f, 0.87f, 0.72f, 0.65f);

    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    static Font title, body;

    static Font TitleFont => title != null ? title : title = Resources.Load<Font>("UI/Title");
    static Font BodyFont => body != null ? body : body = Resources.Load<Font>("UI/Body");

    public static Sprite Sprite(string file, float border = 0f)
    {
        if (sprites.TryGetValue(file, out var found) && found != null) return found;
        var tex = Resources.Load<Texture2D>("UI/" + file);
        var sprite = UnityEngine.Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), Vector2.one / 2f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
        sprites[file] = sprite;
        return sprite;
    }

    public static Canvas Canvas(string label)
    {
        var go = new GameObject(label);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();
        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        return canvas;
    }

    /// <summary>An empty rect. The anchor is also the pivot, so positions are offsets from that corner.</summary>
    public static RectTransform Rect(string label, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    /// <summary>A rect that fills part of its parent, from min to max (0 to 1).</summary>
    public static RectTransform Fill(string label, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = Rect(label, parent, Vector2.one / 2f, Vector2.zero, Vector2.zero);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    public static RectTransform Screen(string label, Transform parent) => Fill(label, parent, Vector2.zero, Vector2.one);

    public static Image Image(RectTransform rect, Color color, Sprite sprite = null, bool touchable = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = touchable;
        if (sprite != null && sprite.border != Vector4.zero) image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    public static Text Text(RectTransform rect, string value, int size, Color color, bool heading = false, TextAnchor align = TextAnchor.MiddleCenter)
    {
        var text = rect.gameObject.AddComponent<Text>();
        text.font = heading ? TitleFont : BodyFont;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.lineSpacing = 1.1f;
        text.raycastTarget = false;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    public static void Shadow(Text text)
    {
        var shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
    }

    /// <summary>A paper ticket button. The ink label sits between the punched ends.</summary>
    public static Button Ticket(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, string label, Action onClick, int fontSize = 30)
    {
        var rect = Rect("Ticket " + label, parent, anchor, position, size);
        var image = Image(rect, Color.white, Sprite("ticket", 62f), true);
        image.pixelsPerUnitMultiplier = 160f / size.y;
        Text(Fill("Label", rect, new Vector2(0.05f, 0f), new Vector2(0.95f, 0.96f)), label, fontSize, Ink, true);
        return MakeButton(image, onClick);
    }

    /// <summary>A square enamel key for the number pad.</summary>
    public static Button Key(Transform parent, Vector2 position, Vector2 size, string label, Color color, Action onClick)
    {
        var rect = Rect("Key " + label, parent, new Vector2(0f, 1f), position, size);
        var image = Image(rect, new Color(1.6f, 1.6f, 1.6f), Sprite("panel", 40f), true);
        image.pixelsPerUnitMultiplier = 2.6f;
        Text(Screen("Label", rect), label, label.Length > 1 ? 24 : 38, color, true);
        return MakeButton(image, onClick);
    }

    static Button MakeButton(Image image, Action onClick)
    {
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.7f);
        colors.pressedColor = new Color(0.85f, 0.35f, 0.25f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f);
        colors.fadeDuration = 0.05f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => onClick());
        return button;
    }

    public static RectTransform Panel(Transform parent, Vector2 size)
    {
        var rect = Rect("Panel", parent, Vector2.one / 2f, Vector2.zero, size);
        Image(rect, Color.white, Sprite("panel", 40f), true);
        return rect;
    }

    public static Slider Slider(Transform parent, Vector2 anchor, Vector2 position, float width, float min, float max, Action<float> onChange)
    {
        var rect = Rect("Slider", parent, anchor, position, new Vector2(width, 48f));
        // An invisible image makes the whole row easy to touch.
        Image(rect, Color.clear, null, true);
        var track = Fill("Track", rect, new Vector2(0f, 0.42f), new Vector2(1f, 0.58f));
        Image(track, new Color(0f, 0f, 0f, 0.8f));
        var fill = Fill("Fill", track, Vector2.zero, Vector2.one);
        Image(fill, Blood);
        var handle = Rect("Handle", rect, Vector2.one / 2f, Vector2.zero, new Vector2(36f, 36f));
        var knob = Image(handle, Paper, Sprite("dot"), true);
        knob.preserveAspect = true;
        var slider = rect.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = knob;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.minValue = min;
        slider.maxValue = max;
        handle.sizeDelta = new Vector2(36f, -12f);
        slider.onValueChanged.AddListener(v => onChange(v));
        return slider;
    }
}
