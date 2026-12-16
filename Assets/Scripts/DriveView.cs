using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Management;

public class DriveView : MonoBehaviour
{
    public Rover rover;
    public Camera lens;
    public Canvas canvas;
    public TrackedPoseDriver tracking;
    public Vector3 eye = new Vector3(0, 2.38f, 1.23f);
    public float desktopLift = 0.08f;
    public float distance = 10.6f;
    public float chasePitch = 13;
    public float chaseFov = 60;
    public float cabFov = 73;
    public float sensitivity = 0.13f;
    public float follow = 7;

    public bool InCab { get; private set; }
    public bool InVR { get; private set; }
    public string Notice { get; private set; } = "";

    XRManagerSettings manager;
    XRDisplaySubsystem display;
    bool connecting;
    bool lastView;
    Vector3 seat;
    Quaternion alignment;
    float heading;
    float yaw;
    float pitch;
    float zoom;
    int resets;

    public bool AtDesk { get; set; }

    void Start()
    {
        Center();
    }

    void Center()
    {
        if (InVR)
        {
            alignment = Quaternion.Euler(0, -lens.transform.localEulerAngles.y, 0);
            seat = eye - alignment * lens.transform.localPosition;
            return;
        }
        heading = rover.transform.eulerAngles.y;
        zoom = distance;
        yaw = 0;
        pitch = chasePitch;
        lens.fieldOfView = chaseFov;
        if (InCab)
        {
            pitch = 10;
            lens.fieldOfView = cabFov;
        }
    }

    public bool Connecting => connecting;

    public void SwitchVR()
    {
        if (InVR)
        {
            Desktop("");
        }
        else if (!connecting)
        {
            StartCoroutine(Connect());
        }
    }

    void LateUpdate()
    {
        if (clearAt > 0 && Time.unscaledTime > clearAt)
        {
            Notice = "";
            clearAt = 0;
        }
        var keys = Keyboard.current;
        if (InVR && (display == null || !display.running))
        {
            Desktop("OpenXR disconnected. Press F4 to retry.");
        }
        if (keys != null && !connecting && !rover.driver.Calibrating)
        {
            if (keys.f4Key.wasPressedThisFrame)
            {
                SwitchVR();
            }
            if (Time.timeScale > 0 && keys.vKey.wasPressedThisFrame && !AtDesk && !InVR && !connecting)
            {
                InCab = !InCab;
                Center();
            }
            if (keys.cKey.wasPressedThisFrame && !connecting)
            {
                Center();
            }
        }

        Transform car = rover.transform;
        if (InVR || connecting)
        {
            transform.SetPositionAndRotation(car.TransformPoint(seat), car.rotation * alignment);
            return;
        }
        if (AtDesk)
        {
            transform.SetPositionAndRotation(car.TransformPoint(0, 2.49f, 1.24f), car.rotation);
            lens.fieldOfView = 35;
            return;
        }
        lens.fieldOfView = InCab ? cabFov : chaseFov;
        if (resets != rover.Resets)
        {
            resets = rover.Resets;
            Center();
        }
        var mouse = Mouse.current;
        if (Time.timeScale > 0 && mouse != null && !rover.driver.Calibrating)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 look = mouse.delta.ReadValue() * sensitivity;
                yaw += look.x;
                pitch -= look.y;
            }
            float scroll = mouse.scroll.y.ReadValue();
            if (!InCab && scroll != 0)
            {
                zoom = Mathf.Clamp(zoom - Mathf.Sign(scroll), 7, 18);
            }
        }
        if (InCab)
        {
            pitch = Mathf.Clamp(pitch, -80, 80);
            yaw = Mathf.Clamp(yaw, -155, 155);
            Vector3 position = car.TransformPoint(eye + Vector3.up * desktopLift);
            transform.SetPositionAndRotation(position, car.rotation * Quaternion.Euler(pitch, yaw, 0));
            return;
        }
        Follow(car);
    }

    void Follow(Transform car)
    {
        float blend = 1 - Mathf.Exp(-follow * Time.deltaTime);
        heading = Mathf.LerpAngle(heading, car.eulerAngles.y, blend);
        pitch = Mathf.Clamp(pitch, 2, 72);
        var rotation = Quaternion.Euler(pitch, heading + yaw, 0);
        var target = car.position + Vector3.up * 2.5f;
        var back = rotation * Vector3.back;
        float range = zoom;
        if (Physics.SphereCast(target, 0.22f, back, out var hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            range = Mathf.Max(4.5f, hit.distance - 0.1f);
        }
        transform.SetPositionAndRotation(target + back * range, rotation);
    }

    IEnumerator Connect()
    {
        if (!XRGeneralSettings.Instance || !XRGeneralSettings.Instance.Manager)
        {
            Notice = "OpenXR settings missing";
            yield break;
        }
        connecting = true;
        clearAt = 0;
        Notice = "OpenXR connecting. Face forward.";
        lastView = InCab;
        seat = eye;
        alignment = Quaternion.identity;
        manager = XRGeneralSettings.Instance.Manager;
        yield return manager.InitializeLoader();
        if (!manager.activeLoader)
        {
            Desktop("OpenXR unavailable. Start Quest Link and press F4.");
            yield break;
        }
        manager.StartSubsystems();
        display = manager.activeLoader.GetLoadedSubsystem<XRDisplaySubsystem>();
        tracking.enabled = true;
        float timeout = Time.realtimeSinceStartup + 12;
        while (Time.realtimeSinceStartup < timeout)
        {
            yield return null;
            if (rover.driver.Calibrating)
            {
                Desktop("Close calibration before switching to VR.");
                yield break;
            }
            int state = tracking.trackingStateInput.action.ReadValue<int>();
            if (display != null && display.running && (state & 3) == 3)
            {
                connecting = false;
                InCab = true;
                InVR = true;
                Notice = "";
                canvas.gameObject.SetActive(false);
                Center();
                yield break;
            }
        }
        Desktop("Tracking unavailable. Wear the headset and press F4.");
    }

    void Desktop(string message)
    {
        tracking.enabled = false;
        if (manager && manager.isInitializationComplete)
        {
            manager.DeinitializeLoader();
        }
        lens.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        lens.ResetProjectionMatrix();
        canvas.gameObject.SetActive(true);
        connecting = false;
        InVR = false;
        InCab = lastView;
        Notice = message;
        clearAt = Time.unscaledTime + 7;
        Center();
    }

    float clearAt;

    void OnDestroy()
    {
        if (manager && manager.isInitializationComplete)
        {
            manager.DeinitializeLoader();
        }
    }
}
