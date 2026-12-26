using UnityEngine;

/// <summary>One input source for keyboard and mouse (PC) and for TouchControls (Android).</summary>
public static class GameInput
{
    public static bool Touch => Application.isMobilePlatform;

    // Written by TouchControls every frame.
    public static Vector2 touchMove, touchLook;
    public static bool touchSprint, touchCrouch, touchInteractDown, touchInteractHeld, touchTorchDown, touchJumpDown;

    public static Vector2 Move => Touch ? touchMove : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
    public static Vector2 Look => Touch ? touchLook : new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
    public static bool Sprint => Touch ? touchSprint : Input.GetKey(KeyCode.LeftShift);
    public static bool Crouch => Touch ? touchCrouch : Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
    public static bool InteractDown => Touch ? touchInteractDown : Input.GetKeyDown(KeyCode.E);
    public static bool InteractHeld => Touch ? touchInteractHeld : Input.GetKey(KeyCode.E);
    public static bool JumpDown => Touch ? touchJumpDown : Input.GetKeyDown(KeyCode.Space);
    public static bool TorchDown => Touch ? touchTorchDown : Input.GetKeyDown(KeyCode.F);
}
