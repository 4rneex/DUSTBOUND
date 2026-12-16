using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class CabKeys : MonoBehaviour
{
    [NonSerialized] public bool Next, Previous, Confirm, Back, Route, Map, Held;
    public bool Pause { get; private set; }
    float mapStart;
    public bool OnWheel => source >= 2;
    public bool Shift => Back && OnWheel;
    public string PauseHint => source switch
    {
        2 => "START   MENU",
        3 => "HOLD " + Label(buttons[5]) + "   MENU",
        _ => "ESC   MENU"
    };
    public string OK => ok[source];
    public string Accept => OnWheel ? OK : "ENTER / LMB";
    public string Gear => OnWheel ? Leave : "E";
    public string Leave => leave[source];
    public string Tools => tools[source];
    public bool Binding => slot >= 0;
    public string Prompt { get; private set; } = "";
    public string Hint => menus[source];
    public string RoadHint => roads[source];

    const string Key = "CabButtons";
    readonly string[] actions = { "PREVIOUS", "NEXT", "CONFIRM", "BACK", "ROUTE", "MAP" };
    readonly string[] menus = {
        "A/D   SELECT    ENTER   OK    BACKSPACE   BACK",
        "SCROLL   SELECT    LMB   OK    RMB   BACK",
        "D-PAD   SELECT    A   OK    B   BACK", ""
    };
    readonly string[] roads = {
        "Q   ROUTE    M   MAP    ENTER   OK",
        "Q   ROUTE    M   MAP    LMB   OK",
        "LB   ROUTE    RB   MAP    A   OK", ""
    };
    readonly string[] ok = { "ENTER", "LMB", "A", "" };
    readonly string[] leave = { "BACKSPACE", "RMB", "B", "" };
    readonly string[] tools = { "R   RESET     T   TOW", "R   RESET     T   TOW", "LEFT   RESET     RIGHT   TOW", "" };
    readonly ButtonControl[] buttons = new ButtonControl[6];
    Driver driver;
    Rigidbody body;
    int slot = -1;
    int source;
    float expires;
    bool ready;
    bool axes;

    void OnEnable()
    {
        driver = GetComponent<Driver>();
        body = GetComponent<Rigidbody>();
        InputSystem.onDeviceChange += Changed;
        Load();
    }

    void OnDisable()
    {
        InputSystem.onDeviceChange -= Changed;
    }

    static bool Controller(InputDevice device)
    {
        return device is Joystick || device is Gamepad || device is UnityEngine.InputSystem.HID.HID;
    }

    void Changed(InputDevice device, InputDeviceChange change)
    {
        if (!Controller(device))
        {
            return;
        }
        bool lost = change == InputDeviceChange.Disconnected || change == InputDeviceChange.Disabled;
        bool found = change == InputDeviceChange.Reconnected || change == InputDeviceChange.Enabled;
        if (lost || found || change == InputDeviceChange.Removed || change == InputDeviceChange.Added)
        {
            if (Binding)
            {
                Message("USB CHANGED    F6 TO START AGAIN");
            }
            Load();
        }
    }

    void Message(string text)
    {
        Prompt = text;
        expires = Time.unscaledTime + 4;
    }

    static string Label(ButtonControl button)
    {
        string name = button.name;
        if (name.StartsWith("button") && int.TryParse(name.Substring(6), out int number))
        {
            string product = button.device.displayName.ToUpperInvariant();
            if (product.Contains("MOZA"))
            {
                return "W" + number;
            }
            if (product.Contains("THRUSTMASTER"))
            {
                return "J" + number;
            }
            return "B" + number;
        }
        string label = (button.shortDisplayName ?? button.displayName ?? name).ToUpperInvariant();
        return label.Substring(0, Mathf.Min(6, label.Length));
    }

    void Load()
    {
        mapStart = 0;
        slot = -1;
        source = 0;
        ready = false;
        var paths = PlayerPrefs.GetString(Key).Split('|');
        if (paths.Length != buttons.Length || Array.Exists(paths, string.IsNullOrEmpty))
        {
            return;
        }
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = InputSystem.FindControl(paths[i]) as ButtonControl;
            if (button == null || !button.device.enabled || !button.device.added)
            {
                Message("CONTROL OFFLINE    CHECK USB OR USE KEYBOARD");
                return;
            }
            buttons[i] = button;
        }
        var names = Array.ConvertAll(buttons, Label);
        menus[3] = $"{names[0]}/{names[1]}   SELECT    {names[2]}   OK    {names[3]}   BACK";
        roads[3] = $"{names[4]}   ROUTE    {names[5]}   MAP    {names[2]}   OK";
        ok[3] = names[2];
        leave[3] = names[3];
        tools[3] = $"{names[0]}   RESET     {names[1]}   TOW";
        source = 3;
        ready = true;
    }

    void Record()
    {
        bool found = false;
        foreach (var device in InputSystem.devices)
        {
            if (!Controller(device) || !device.enabled)
            {
                continue;
            }
            foreach (var control in device.allControls)
            {
                if (control is not ButtonControl key || key.synthetic || key.noisy)
                {
                    continue;
                }
                if (device is Gamepad pad && (key == pad.leftTrigger || key == pad.rightTrigger))
                {
                    continue;
                }
                found = true;
                if (!key.wasPressedThisFrame)
                {
                    continue;
                }
                if (Array.IndexOf(buttons, key, 0, slot) >= 0)
                {
                    Prompt = $"{Label(key)} IN USE    PRESS {actions[slot]}";
                    return;
                }
                buttons[slot++] = key;
                if (slot < buttons.Length)
                {
                    Prompt = $"{slot + 1}/6   {Label(key)} SET    PRESS {actions[slot]}    F6 CANCEL";
                    return;
                }
                var paths = Array.ConvertAll(buttons, b => b.path);
                PlayerPrefs.SetString(Key, string.Join("|", paths));
                PlayerPrefs.Save();
                Message("BUTTONS SAVED");
                Load();
                return;
            }
        }
        if (!found)
        {
            Message("NO BUTTONS FOUND    CHECK USB AND RETRY F6");
            Load();
        }
    }

    void Press(int device, ButtonControl left, ButtonControl right, ButtonControl ok,
        ButtonControl back, ButtonControl route, ButtonControl map)
    {
        Previous = left.wasPressedThisFrame;
        Next = right.wasPressedThisFrame;
        Confirm = ok.wasPressedThisFrame;
        Held = ok.isPressed;
        Back = back.wasPressedThisFrame;
        Route = route.wasPressedThisFrame;
        Map = map.wasPressedThisFrame;
        if (Used())
        {
            source = device;
        }
    }

    bool Used()
    {
        return Previous || Next || Confirm || Held || Back || Route || Map;
    }

    public void Read()
    {
        Pause = false;
        Next = Previous = Confirm = Back = Route = Map = Held = false;
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        bool blocked = axes || !Application.isFocused || keys != null && keys.f3Key.wasPressedThisFrame;
        axes = driver && driver.Calibrating;
        bool setup = keys != null && keys.f6Key.wasPressedThisFrame;
        bool moving = body && body.linearVelocity.sqrMagnitude > .09f;
        if (Binding)
        {
            bool cancel = keys != null && keys.backspaceKey.wasPressedThisFrame;
            cancel |= mouse != null && mouse.rightButton.wasPressedThisFrame;
            if (setup || cancel || moving || blocked || axes)
            {
                Message("SETUP CANCELLED");
                Load();
                return;
            }
            Record();
            return;
        }
        if (blocked || axes)
        {
            return;
        }
        if (setup && Time.timeScale > 0)
        {
            if (moving)
            {
                Message("STOP FIRST    THEN PRESS F6");
                return;
            }
            slot = 0;
            Prompt = "1/6   PRESS PREVIOUS    F6 CANCEL";
            return;
        }
        if (Time.unscaledTime > expires)
        {
            Prompt = "";
        }

        var pad = Gamepad.current;
        if (ready)
        {
            Press(3, buttons[0], buttons[1], buttons[2], buttons[3], buttons[4], buttons[5]);
            if (Map)
            {
                mapStart = Time.unscaledTime;
            }
            Map = false;
            if (mapStart > 0 && buttons[5].wasReleasedThisFrame)
            {
                Map = true;
                mapStart = 0;
            }
            if (mapStart > 0 && buttons[5].isPressed && Time.unscaledTime - mapStart > .65f)
            {
                Pause = true;
                mapStart = 0;
            }
            foreach (var button in buttons)
            {
                if (button.device == pad)
                {
                    pad = null;
                }
            }
        }
        if (pad != null && pad.startButton.wasPressedThisFrame)
        {
            Pause = true;
        }
        if (!Used() && pad != null && pad.enabled)
        {
            Press(2, pad.dpad.left, pad.dpad.right, pad.buttonSouth, pad.buttonEast, pad.leftShoulder, pad.rightShoulder);
        }
        if (Time.timeScale == 0 && pad != null)
        {
            Previous |= pad.dpad.up.wasPressedThisFrame;
            Next |= pad.dpad.down.wasPressedThisFrame;
            if (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame)
            {
                source = 2;
            }
        }
        if (!Used() && mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            Previous = scroll > 0;
            Next = scroll < 0;
            Confirm = mouse.leftButton.wasPressedThisFrame;
            Held = mouse.leftButton.isPressed;
            Back = mouse.rightButton.wasPressedThisFrame;
            if (Used())
            {
                source = 1;
            }
        }
        if (!Used() && keys != null)
        {
            Press(0, keys.aKey, keys.dKey, keys.enterKey, keys.backspaceKey, keys.qKey, keys.mKey);
            Previous |= keys.leftArrowKey.wasPressedThisFrame;
            if (Time.timeScale == 0)
            {
                Previous |= keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame;
                Next |= keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame;
            }
            Next |= keys.rightArrowKey.wasPressedThisFrame;
            Confirm |= keys.numpadEnterKey.wasPressedThisFrame;
            Held |= keys.numpadEnterKey.isPressed;
            if (Used())
            {
                source = 0;
            }
        }
    }
}
