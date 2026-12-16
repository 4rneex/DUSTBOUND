using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

public class Calibration : MonoBehaviour
{
    public GameObject panel;
    public Text title;
    public Text prompt;
    public Text status;
    [SerializeField] float deadZone = 0.035f;
    [SerializeField] float minimumTravel = 0.2f;

    public bool Open => panel && panel.activeSelf;
    public bool Ready { get; private set; }
    public string Source { get; private set; } = "Keyboard";

    const string Key = "DriveAxes";
    readonly Dictionary<AxisControl, float> neutral = new();
    readonly AxisControl[] inputs = new AxisControl[4];
    readonly string[] steps = {
        "Center the wheel and stick. Release both pedals.",
        "Hold the wheel or stick fully RIGHT.",
        "Center steering. Hold full GAS or push the stick forward.",
        "Release gas. Hold full BRAKE or pull the stick back.",
        "Release the pedals. Pull the stick for the parking brake. TAB skips.",
        "Center all controls and release the pedals to save."
    };

    [System.Serializable]
    class Profile
    {
        public string[] paths = new string[4];
        public float[] rest = new float[4];
        public float[] travel = new float[4];
    }

    Profile profile;
    int step;

    void Start()
    {
        Load();
    }

    void Load()
    {
        if (panel)
        {
            panel.SetActive(false);
        }
        Ready = false;
        Source = "Keyboard";
        if (!PlayerPrefs.HasKey(Key))
        {
            return;
        }
        profile = JsonUtility.FromJson<Profile>(PlayerPrefs.GetString(Key));
        for (int i = 0; i < inputs.Length; i++)
        {
            inputs[i] = null;
            if (!string.IsNullOrEmpty(profile.paths[i]))
            {
                inputs[i] = InputSystem.FindControl(profile.paths[i]) as AxisControl;
                if (inputs[i] == null || !inputs[i].device.enabled)
                {
                    Source = "Keyboard  /  F3";
                    return;
                }
            }
        }
        Source = "Center controls";
    }

    public float Read(int i)
    {
        var axis = inputs[i];
        if (axis == null)
        {
            return 0;
        }
        float delta = axis.ReadUnprocessedValue() - profile.rest[i];
        float value = delta / profile.travel[i];
        float amount = Mathf.InverseLerp(deadZone, 1, Mathf.Abs(value));
        return Mathf.Sign(value) * amount;
    }

    void Sample()
    {
        neutral.Clear();
        foreach (var device in InputSystem.devices)
        {
            bool controller = device is Joystick || device is Gamepad || device is UnityEngine.InputSystem.HID.HID;
            if (!controller || !device.enabled)
            {
                continue;
            }
            foreach (var control in device.allControls)
            {
                if (control is AxisControl axis && control is not ButtonControl && !axis.synthetic)
                {
                    neutral[axis] = axis.ReadUnprocessedValue();
                }
            }
        }
    }

    void Capture(int index)
    {
        AxisControl best = null;
        float travel = 0;
        foreach (var pair in neutral)
        {
            float delta = pair.Key.ReadUnprocessedValue() - pair.Value;
            if (Mathf.Abs(delta) > Mathf.Abs(travel))
            {
                best = pair.Key;
                travel = delta;
            }
        }
        if (best == null || Mathf.Abs(travel) < minimumTravel)
        {
            status.text = "No movement detected. Hold the control and press ENTER.";
            return;
        }
        for (int i = 0; i < index; i++)
        {
            if (profile.paths[i] == best.path)
            {
                if (index == 2 && i == 1 && travel * profile.travel[i] < 0)
                {
                    continue;
                }
                status.text = "Axis already used. Release other controls and retry.";
                return;
            }
        }
        profile.paths[index] = best.path;
        profile.rest[index] = neutral[best];
        profile.travel[index] = travel;
        inputs[index] = best;
        status.text = best.device.displayName + "   /   " + best.name;
        step++;
    }

    void Confirm()
    {
        if (step == 0)
        {
            Sample();
            if (neutral.Count == 0)
            {
                status.text = "No controller axes. Connect USB, check Windows and retry.";
                return;
            }
            profile = new Profile();
            status.text = "Axes detected   " + neutral.Count;
            step++;
        }
        else if (step < 5)
        {
            Capture(step - 1);
        }
        else if (Centered())
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(profile));
            PlayerPrefs.Save();
            Load();
        }
        else
        {
            status.text = "Return all controls to rest, then press ENTER.";
        }
    }

    bool Centered()
    {
        for (int i = 0; i < inputs.Length; i++)
        {
            if (Mathf.Abs(Read(i)) > 0.05f)
            {
                return false;
            }
        }
        return true;
    }

    public void Tick(Keyboard keys)
    {
        if (keys != null && keys.f3Key.wasPressedThisFrame && panel && panel.transform.parent.gameObject.activeInHierarchy)
        {
            if (Open)
            {
                Load();
                return;
            }
            panel.SetActive(true);
            step = 0;
            Ready = false;
            status.text = "Move each control through its full range before starting.";
        }
        if (!Open)
        {
            if (Source == "Center controls" && Centered())
            {
                Source = "USB";
                Ready = true;
            }
            return;
        }
        if (keys == null)
        {
            return;
        }
        if (keys.backspaceKey.wasPressedThisFrame)
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            Load();
            return;
        }
        if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
        {
            Confirm();
        }
        else if (step == 4 && keys.tabKey.wasPressedThisFrame)
        {
            inputs[3] = null;
            step++;
        }
        title.text = "INPUT CALIBRATION      " + (step + 1) + " / 6";
        prompt.text = steps[step];
    }

    void OnEnable()
    {
        InputSystem.onDeviceChange += DeviceChanged;
    }

    void OnDisable()
    {
        InputSystem.onDeviceChange -= DeviceChanged;
    }

    void DeviceChanged(InputDevice device, InputDeviceChange change)
    {
        if (change == InputDeviceChange.Disconnected || change == InputDeviceChange.Removed ||
            change == InputDeviceChange.Reconnected || change == InputDeviceChange.Added ||
            change == InputDeviceChange.Enabled || change == InputDeviceChange.Disabled)
        {
            Load();
        }
    }
}
