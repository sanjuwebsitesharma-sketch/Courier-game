using UnityEngine;

public struct DriveInput
{
    public Vector2 move;          // joystick + keyboard / gamepad, combined
    public bool accelerate;       // on-screen ACCELERATE button
    public bool brake;            // on-screen BRAKE button, Ctrl, B
    public bool boost;            // on-screen BOOST button, Shift, Space
}

// One place that reads touch and keyboard so the vehicle code does not care where input comes from.
public static class GameInput
{
    static bool legacyBroken;

    public static DriveInput Read()
    {
        var d = new DriveInput();
        Vector2 m = VirtualJoystick.Value;
        bool kbBrake = false, kbBoost = false;
        if (!legacyBroken)
        {
            try
            {
                m.x += Input.GetAxisRaw("Horizontal");
                m.y += Input.GetAxisRaw("Vertical");
                kbBoost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.Space);
                kbBrake = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.B);
            }
            catch (System.InvalidOperationException)
            {
                legacyBroken = true;
                Debug.LogWarning("Old Input Manager is disabled. Set Project Settings > Player > Active Input Handling = Both for keyboard support. Touch controls still work.");
            }
        }
        d.move = Vector2.ClampMagnitude(m, 1f);
        d.accelerate = HoldButton.Accelerate;
        d.brake = HoldButton.Brake || kbBrake;
        d.boost = HoldButton.Boost || kbBoost;
        return d;
    }

    // Escape also covers the Android back button.
    public static bool BackPressed()
    {
        if (legacyBroken) return false;
        try { return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P); }
        catch (System.InvalidOperationException) { legacyBroken = true; return false; }
    }
}
