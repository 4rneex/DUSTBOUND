using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Dash : MonoBehaviour
{
    public Rover rover;
    public DriveView view;
    public Motion motion;
    public GameObject help, info, rig, notice;
    public Text speed, gear, state, cargo, suspension, message;
    public Text device, channels, mode;
    public Image[] travel;
    public RectTransform horizon, arrow;

    public bool AtDesk { get; set; }
    float next;

    void Update()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        var keys = Keyboard.current;
        if (rover.driver.Calibrating || AtDesk)
        {
            help.SetActive(false);
            rig.SetActive(false);
            info.SetActive(false);
            notice.SetActive(view.Notice.Length > 0);
            message.text = view.Notice;
            return;
        }
        if (keys != null)
        {
            if (keys.f1Key.wasPressedThisFrame)
            {
                help.SetActive(!help.activeSelf);
            }
            if (keys.f2Key.wasPressedThisFrame)
            {
                rig.SetActive(!rig.activeSelf);
            }
            if (!rover.OnDuty && keys.escapeKey.wasPressedThisFrame)
            {
                if (help.activeSelf || rig.activeSelf)
                {
                    help.SetActive(false);
                    rig.SetActive(false);
                }
                else
                {
                    Application.Quit();
                }
            }
        }
        info.SetActive(!view.InCab);
        if (rig.activeSelf)
        {
            var data = motion.Data;
            float lift = Mathf.Clamp(data.Heave * 4, -37, 37);
            horizon.anchoredPosition = new Vector2(0, lift - data.Pitch * 0.6f);
            horizon.localRotation = Quaternion.Euler(0, 0, data.Roll);
            arrow.localRotation = Quaternion.Euler(0, 0, -data.Yaw);
        }

        if (Time.time < next)
        {
            return;
        }
        next = Time.time + 0.05f;
        string text = view.Notice;
        if (text.Length == 0)
        {
            text = rover.vest.Message;
        }
        notice.SetActive(text.Length > 0);
        message.text = text;
        if (rig.activeSelf)
        {
            var data = motion.Data;
            mode.text = motion.Live ? "4DOF    /    LINK" : "4DOF    /    SIM";
            channels.text = $"PITCH     {data.Pitch,6:F1}°\nROLL       {data.Roll,6:F1}°\nYAW        {data.Yaw,6:F1}°/s\nHEAVE    {data.Heave,6:F2}\nSURGE   {data.Surge,6:F2}\nSWAY      {data.Sway,6:F2}";
        }
        if (view.InCab)
        {
            return;
        }
        device.text = rover.driver.Device;
        speed.text = (rover.Speed * 3.6f).ToString("00");
        gear.text = rover.driver.Reverse ? "R" : "D";
        cargo.text = rover.Health.ToString("F0") + "%";
        suspension.text = ((1 - rover.Wear) * 100).ToString("F0") + "%";
        if (rover.Charge <= 0)
        {
            state.text = "EMPTY   /   T";
        }
        else if (rover.Contacts == 0)
        {
            state.text = $"AIR    {rover.AirTime:F2} s";
        }
        else if (rover.driver.Handbrake)
        {
            state.text = "PARK BRAKE";
        }
        else if (rover.Slip > 0.48f)
        {
            state.text = "SLIPPING";
        }
        else
        {
            state.text = $"{rover.Contacts} / 6    CONTACT";
        }
        for (int i = 0; i < travel.Length; i++)
        {
            Wheel wheel = rover.wheels[i];
            float height = wheel.Travel / (wheel.drop + wheel.bump);
            travel[i].rectTransform.localScale = new Vector3(1, Mathf.Max(height, 0.035f), 1);
            travel[i].color = Color.Lerp(new Color32(94,235,222,255), new Color32(255,111,48,255), wheel.Damage);
        }
    }
}
