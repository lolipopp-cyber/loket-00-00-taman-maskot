using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// On-screen controls for phones: a floating stick on the left, camera drag on the right, and round buttons.
/// The EventSystem tracks every finger, so moving, looking and pressing work together.
/// </summary>
[DefaultExecutionOrder(-100)]
public class TouchControls : MonoBehaviour
{
    const float StickRadius = 85f, LookScale = 0.12f;

    GameDirector game;
    Canvas canvas;
    RectTransform stickBase, knob;
    Vector2 stickHome, stickStart, look;
    TouchArea stick, hand;
    bool handPressed, torchPressed, jumpPressed;
    Image runRing, crouchRing, handRing, handIcon;
    Text handLabel;

    public static TouchControls Create(GameDirector game, Transform hud)
    {
        var root = UiKit.Screen("Touch Controls", hud);
        var controls = root.gameObject.AddComponent<TouchControls>();
        controls.game = game;
        controls.canvas = hud.GetComponentInParent<Canvas>();
        controls.Build(root);
        return controls;
    }

    void Build(RectTransform root)
    {
        var right = Area(UiKit.Fill("Look", root, new Vector2(0.45f, 0f), Vector2.one));
        right.dragged = e => look += e.delta / canvas.scaleFactor * LookScale;

        stick = Area(UiKit.Fill("Move", root, Vector2.zero, new Vector2(0.45f, 0.72f)));
        stickHome = new Vector2(150f, 150f);
        stickBase = UiKit.Rect("Stick", root, Vector2.zero, stickHome, Vector2.one * StickRadius * 2.2f);
        stickBase.pivot = Vector2.one / 2f;
        UiKit.Image(stickBase, new Color(1f, 1f, 1f, 0.55f), UiKit.Sprite("round"));
        knob = UiKit.Rect("Knob", stickBase, Vector2.one / 2f, Vector2.zero, Vector2.one * 78f);
        UiKit.Image(knob, new Color(0.93f, 0.87f, 0.72f, 0.8f), UiKit.Sprite("dot"));
        stick.pressed = e =>
        {
            stickStart = e.position;
            stickBase.anchoredPosition = e.position / canvas.scaleFactor;
        };
        stick.dragged = e => MoveStick((e.position - stickStart) / canvas.scaleFactor);
        stick.released = ResetStick;

        hand = Round(root, new Vector2(-40f, 40f), 150f, "hand", "", out handRing, out handIcon, out handLabel);
        hand.pressed = _ => handPressed = true;
        Round(root, new Vector2(-215f, 40f), 112f, "run", "LARI", out runRing, out _, out _).pressed = _ => Toggle(true);
        Round(root, new Vector2(-200f, 172f), 112f, "crouch", "JONGKOK", out crouchRing, out _, out _).pressed = _ => Toggle(false);
        Round(root, new Vector2(-60f, 215f), 100f, "torch", "SENTER", out _, out _, out _).pressed = _ => torchPressed = true;
        Round(root, new Vector2(-335f, 52f), 100f, "jump", "LOMPAT", out _, out _, out _).pressed = _ => jumpPressed = true;
    }

    static TouchArea Area(RectTransform rect)
    {
        UiKit.Image(rect, Color.clear, null, true);
        return rect.gameObject.AddComponent<TouchArea>();
    }

    static TouchArea Round(Transform root, Vector2 position, float size, string icon, string label, out Image ring, out Image glyph, out Text text)
    {
        var rect = UiKit.Rect(icon, root, new Vector2(1f, 0f), position, Vector2.one * size);
        ring = UiKit.Image(rect, Color.white, UiKit.Sprite("round"), true);
        glyph = UiKit.Image(UiKit.Fill("Icon", rect, new Vector2(0.24f, 0.3f), new Vector2(0.76f, 0.82f)), UiKit.Paper, UiKit.Sprite("icon_" + icon));
        text = UiKit.Text(UiKit.Fill("Label", rect, new Vector2(0f, 0.1f), new Vector2(1f, 0.32f)), label, Mathf.RoundToInt(size * 0.155f), UiKit.Paper, true);
        return rect.gameObject.AddComponent<TouchArea>();
    }

    static void Toggle(bool run)
    {
        GameInput.touchSprint = run && !GameInput.touchSprint;
        GameInput.touchCrouch = !run && !GameInput.touchCrouch;
    }

    void MoveStick(Vector2 offset)
    {
        Vector2 value = Vector2.ClampMagnitude(offset / StickRadius, 1f);
        knob.anchoredPosition = value * StickRadius;
        GameInput.touchMove = value.magnitude < 0.15f ? Vector2.zero : value;
    }

    void ResetStick()
    {
        GameInput.touchMove = Vector2.zero;
        knob.anchoredPosition = Vector2.zero;
        stickBase.anchoredPosition = stickHome;
    }

    void OnDisable()
    {
        ResetStick();
        look = Vector2.zero;
        handPressed = torchPressed = jumpPressed = GameInput.touchJumpDown = false;
        GameInput.touchLook = Vector2.zero;
        GameInput.touchSprint = GameInput.touchCrouch = GameInput.touchInteractDown = GameInput.touchInteractHeld = GameInput.touchTorchDown = false;
    }

    void Update()
    {
        // Each press and drag is handed to the game for exactly one frame.
        GameInput.touchLook = look;
        GameInput.touchInteractDown = handPressed;
        GameInput.touchTorchDown = torchPressed;
        GameInput.touchJumpDown = jumpPressed;
        GameInput.touchInteractHeld = hand.Held;
        look = Vector2.zero;
        handPressed = torchPressed = jumpPressed = false;
        Refresh();
    }

    public void Refresh()
    {
        runRing.color = GameInput.touchSprint ? UiKit.Blood : Color.white;
        crouchRing.color = GameInput.touchCrouch ? UiKit.Amber : Color.white;
        var player = game.player;
        bool ready = player.Hidden != null || player.Target != null;
        handRing.color = hand.Held ? UiKit.Blood : ready ? UiKit.Amber : new Color(1f, 1f, 1f, 0.45f);
        handIcon.color = ready ? UiKit.Paper : new Color(0.93f, 0.87f, 0.72f, 0.4f);
        handLabel.text = player.Hidden != null ? "KELUAR" : player.Target != null ? player.Target.Verb : "";
    }
}

/// <summary>Forwards finger events from one UI rect.</summary>
public class TouchArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
{
    public Action<PointerEventData> pressed, dragged;
    public Action released;
    public bool Held => finger != None;

    const int None = int.MinValue;
    int finger = None;

    public void OnPointerDown(PointerEventData e)
    {
        if (Held) return;
        finger = e.pointerId;
        pressed?.Invoke(e);
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId == finger) dragged?.Invoke(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != finger) return;
        finger = None;
        released?.Invoke();
    }

    void OnDisable() => finger = None;
}
