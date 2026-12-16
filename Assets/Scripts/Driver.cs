using UnityEngine;
using UnityEngine.InputSystem;

public class Driver : MonoBehaviour
{
    public Calibration controls;
    [SerializeField] float turnRate = 2.2f;
    [SerializeField] float returnRate = 3.2f;
    [SerializeField] float shiftLimit = 0.3f;

    public float Steer { get; set; }
    public float Gas { get; set; }
    public float Brake { get; set; }
    public bool Handbrake { get; set; }
    public bool Reverse { get; set; }
    public bool Parked { get; set; }
    public bool Calibrating => controls && controls.Open;
    public string Device { get; private set; } = "Keyboard";

    Rigidbody body;
    float shiftWarning;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    public void ResetDrive()
    {
        Steer = 0;
        Gas = 0;
        Brake = 0;
        Handbrake = false;
        Reverse = false;
        shiftWarning = 0;
    }

    void Update()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        var keys = Keyboard.current;
        Device = "Keyboard";
        if (controls)
        {
            controls.Tick(keys);
            Device = controls.Source;
        }

        if (Parked || Calibrating || !Application.isFocused)
        {
            Steer = 0;
            Gas = 0;
            Brake = 1;
            Handbrake = true;
            return;
        }

        float turn = 0;
        Gas = 0;
        Brake = 0;
        Handbrake = false;
        if (controls && controls.Ready)
        {
            turn = controls.Read(0);
            Gas = Mathf.Max(0, controls.Read(1));
            Brake = Mathf.Max(0, controls.Read(2));
            Handbrake = controls.Read(3) > 0.5f;
        }

        float rate = 10;
        if (keys != null)
        {
            if (keys.aKey.isPressed || keys.leftArrowKey.isPressed)
            {
                turn = -1;
                rate = turnRate;
            }
            if (keys.dKey.isPressed || keys.rightArrowKey.isPressed)
            {
                turn = 1;
                rate = turnRate;
            }
            if (keys.wKey.isPressed || keys.upArrowKey.isPressed)
            {
                Gas = 1;
            }
            if (keys.sKey.isPressed || keys.downArrowKey.isPressed)
            {
                Brake = 1;
            }
            if (keys.spaceKey.isPressed)
            {
                Handbrake = true;
            }
            if (keys.eKey.wasPressedThisFrame)
            {
                if (body && body.linearVelocity.magnitude < shiftLimit && Gas < 0.05f)
                {
                    Reverse = !Reverse;
                    shiftWarning = 0;
                }
                else
                {
                    shiftWarning = 1.8f;
                }
            }
        }
        if (turn == 0 && (!controls || !controls.Ready))
        {
            rate = returnRate;
        }
        Steer = Mathf.MoveTowards(Steer, turn, rate * Time.deltaTime);
        if (Brake > 0.05f || Handbrake)
        {
            Gas = 0;
        }
        if (shiftWarning > 0)
        {
            Device = "Stop and release gas";
            shiftWarning -= Time.deltaTime;
        }
    }
}
