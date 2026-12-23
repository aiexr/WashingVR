using WashingVR.Core;

namespace WashingVR.Quest;

// The native render thread samples both hands at the same OpenXR display time.
struct Joint
{
    public Vector3 position;
    public float radius; // Zero for a missing joint.
}

[System.Runtime.CompilerServices.InlineArray(26)]
struct HandJoints
{
    Joint first;
}

struct HandState
{
    public Vector3 position;
    public int flags;
    public Vector2 stick;
    public HandJoints joints;
    public Vector3 aimOrigin, aimDirection;
}
struct FrameInput
{
    public HandState left, right;
    public int menu;
}

sealed class HandInput(int index)
{
    HandState current;
    int previous;
    public bool Tracked => (current.flags & 48) != 0;
    public bool Fingertip => (current.flags & 32) != 0;
    public Vector3 Position => current.position;
    public bool Pinched => Pressed(128);

    public bool KeyAim(Vector3 board, out Vector3 target)
    {
        var origin = current.aimOrigin - board;
        var direction = current.aimDirection;
        target = default;
        if (origin.z >= 0 || direction.z <= .05f) return false;
        target = origin + direction * (-origin.z / direction.z);
        return true;
    }
    public bool TryJoint(int i, out Vector3 position, out float radius)
    {
        var joint = current.joints[i];
        position = joint.position;
        radius = joint.radius;
        return radius > 0;
    }
    public bool TapHeld { get; private set; }
    public bool TapChanged { get; private set; }
    public Vector2 Stick => current.stick;
    public bool Pressed(int mask) => ((current.flags & ~previous) & mask) != 0;
    public bool Held(int mask) => (current.flags & mask) != 0;
    public void Update(HandState next, int tap)
    {
        previous = current.flags;
        current = next;
        TapChanged = Held(tap) != TapHeld;
        TapHeld = Held(tap);
    }
    public void Pulse(float strength,float duration)
    {
        if (Tracked && !Fingertip) Platform.Pulse(index,strength,duration);
    }
    public void StopPulse() => Platform.Pulse(index,0,0);
}

sealed class PlayerControls
{
    const string Preferences = "WashingVR.bindings.v1.";
    static readonly string[] Names = { "triggerPressed", "gripPressed", "primaryButton", "secondaryButton" };
    readonly HandInput[] hands;
    readonly int[,] masks = new int[2,4];
    public ControlLayout Layout { get; } = new();
    bool menu;
    public bool Pause { get; private set; }
    public bool Center => hands[0].Pressed(masks[0,ControlLayout.HandShortcut]);
    public bool Start => hands[1].Pressed(masks[1,ControlLayout.HandShortcut]);
    public bool NextMode => Either(ControlLayout.HandMode);
    public bool ToggleLights => Either(ControlLayout.HandLights);
    public Vector2 Placement => hands[0].Stick;
    public float SpeedAxis => hands[1].Stick.y;
    bool Either(int slot) => hands[0].Pressed(masks[0,slot]) || hands[1].Pressed(masks[1,slot]);

    public PlayerControls(HandInput[] hands)
    {
        this.hands = hands;
        foreach (var device in new[] { ControlDevice.Left, ControlDevice.Right })
        {
            Layout.Restore(device,PlayerPrefs.GetString(Preferences+device));
            Bind(device);
        }
    }

    void Bind(ControlDevice device)
    {
        var row = Layout.Save(device).Split(',');
        for (int i=0;i<4;++i) masks[(int)device-1,i] = 1 << System.Array.IndexOf(Names,row[i]);
    }

    public void SaveBindings(ControlDevice device, HandInput[] inputs)
    {
        Bind(device);
        PlayerPrefs.SetString(Preferences+device,Layout.Save(device));
        PlayerPrefs.Save();
    }

    public void Update(FrameInput input)
    {
        Pause = input.menu != 0 && !menu;
        menu = input.menu != 0;
        hands[0].Update(input.left,masks[0,ControlLayout.HandTap]);
        hands[1].Update(input.right,masks[1,ControlLayout.HandTap]);
    }

    public string Capture(ControlDevice device)
    {
        if (device == ControlDevice.Keyboard) return null;
        for (int i=0; i<Names.Length; ++i)
            if (hands[(int)device-1].Pressed(1<<i)) return Names[i];
        return null;
    }
}
