using UnityEngine;

/// <summary>
/// Multi-touch controls. The left half is a floating stick and the right half turns the camera.
/// GameDirector adds this component on Android only.
/// </summary>
[DefaultExecutionOrder(-100)]
public class TouchControls : MonoBehaviour
{
    const float H = 720f, StickRadius = 90f, LookScale = 0.12f;

    public GameDirector game;

    int stickFinger = -1, lookFinger = -1, interactFinger = -1;
    Vector2 stickStart, stickNow;
    GUIStyle label;

    static float Scale => Screen.height / H;
    static float W => Screen.width / Scale;

    static Rect Interact => new Rect(W - 170f, H - 190f, 140f, 140f);
    static Rect Sprint => new Rect(W - 300f, H - 130f, 110f, 100f);
    static Rect Crouch => new Rect(W - 300f, H - 245f, 110f, 100f);
    static Rect Torch => new Rect(W - 150f, H - 310f, 110f, 100f);
    static Rect Pause => new Rect(W / 2f - 50f, 12f, 100f, 56f);

    /// <summary>Touch position in the 720-high space that OnGUI uses.</summary>
    static Vector2 ToGui(Vector2 p) => new Vector2(p.x, Screen.height - p.y) / Scale;

    void Update()
    {
        GameInput.touchLook = Vector2.zero;
        GameInput.touchInteractDown = GameInput.touchTorchDown = false;
        if (game.State != GameState.Playing)
        {
            stickFinger = lookFinger = interactFinger = -1;
            GameInput.touchMove = Vector2.zero;
            GameInput.touchSprint = GameInput.touchCrouch = GameInput.touchInteractHeld = false;
            return;
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            var touch = Input.GetTouch(i);
            Vector2 p = ToGui(touch.position);
            if (touch.phase == TouchPhase.Began) Press(touch.fingerId, p);
            else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) Release(touch.fingerId);
            else if (touch.fingerId == stickFinger) stickNow = p;
            else if (touch.fingerId == lookFinger) GameInput.touchLook += touch.deltaPosition / Scale * LookScale;
        }
        // GUI space points down, the stick points up.
        Vector2 stick = stickFinger < 0 ? Vector2.zero : Vector2.ClampMagnitude((stickNow - stickStart) / StickRadius, 1f);
        GameInput.touchMove = stick.magnitude < 0.15f ? Vector2.zero : new Vector2(stick.x, -stick.y);
        GameInput.touchInteractHeld = interactFinger >= 0;
    }

    void Press(int finger, Vector2 p)
    {
        if (Pause.Contains(p)) game.SetPaused(true);
        else if (Interact.Contains(p)) { interactFinger = finger; GameInput.touchInteractDown = true; }
        else if (Torch.Contains(p)) GameInput.touchTorchDown = true;
        else if (Sprint.Contains(p))
        {
            GameInput.touchSprint = !GameInput.touchSprint;
            GameInput.touchCrouch = false;
        }
        else if (Crouch.Contains(p))
        {
            GameInput.touchCrouch = !GameInput.touchCrouch;
            GameInput.touchSprint = false;
        }
        else if (p.x < W / 2f && stickFinger < 0) { stickFinger = finger; stickStart = stickNow = p; }
        else if (p.x >= W / 2f && lookFinger < 0) lookFinger = finger;
    }

    void Release(int finger)
    {
        if (finger == stickFinger) stickFinger = -1;
        if (finger == lookFinger) lookFinger = -1;
        if (finger == interactFinger) interactFinger = -1;
    }

    void OnGUI()
    {
        if (game.State != GameState.Playing) return;
        if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        Draw(Interact, "E", GameInput.touchInteractHeld);
        Draw(Sprint, "LARI", GameInput.touchSprint);
        Draw(Crouch, "JONGKOK", GameInput.touchCrouch);
        Draw(Torch, "SENTER", false);
        Draw(Pause, "JEDA", false);
        Vector2 center = stickFinger < 0 ? new Vector2(170f, H - 160f) : stickStart;
        Vector2 knob = stickFinger < 0 ? center : center + Vector2.ClampMagnitude(stickNow - stickStart, StickRadius);
        Draw(new Rect(center.x - StickRadius, center.y - StickRadius, StickRadius * 2f, StickRadius * 2f), "", false);
        Draw(new Rect(knob.x - 35f, knob.y - 35f, 70f, 70f), "", true);
    }

    void Draw(Rect r, string text, bool on)
    {
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, on ? 0.4f : 0.13f);
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, GUI.color, 0f, r.height / 2f);
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.Label(r, text, label);
        GUI.color = old;
    }
}
