using UnityEngine;
using _4DOF;

public class Motion : MonoBehaviour
{
    public Rover rover;
    public bool sendToRig;
    public float smoothing = 0.06f;
    public MotionTelemetryData Data => sender.Data;
    public bool Live => sender.IsSending;

    readonly MotionTelemetrySender sender = new();
    Vector3 previous;
    Vector3 acceleration;
    int resets = -1;
    float yaw;
    float heave;

    void FixedUpdate()
    {
        Rigidbody body = rover.body;
        if (!Application.isFocused || rover.driver.Calibrating || resets != rover.Resets)
        {
            ResetMotion();
            previous = body.linearVelocity;
            resets = rover.Resets;
            return;
        }

        float dt = Time.fixedDeltaTime;
        float weight = dt / (smoothing + dt);
        Vector3 change = (body.linearVelocity - previous) / dt;
        previous = body.linearVelocity;
        Quaternion local = Quaternion.Inverse(body.rotation);
        Vector3 measured = Vector3.ClampMagnitude(local * change, 20);
        acceleration = Vector3.Lerp(acceleration, measured, weight);
        heave = Mathf.Lerp(heave, measured.y, dt / (0.12f + dt));
        if (Mathf.Abs(measured.y) > Mathf.Abs(heave))
        {
            heave = measured.y;
        }

        Vector3 spin = local * body.angularVelocity;
        yaw = Mathf.Lerp(yaw, spin.y * Mathf.Rad2Deg, weight);
        Vector3 angles = body.rotation.eulerAngles;
        float pitch = Mathf.DeltaAngle(0, angles.x);
        float roll = Mathf.DeltaAngle(0, angles.z);
        Data.Set(pitch, roll, yaw, acceleration.z, acceleration.x, heave);

        if (sendToRig && !Live)
        {
            sender.Start();
        }
        if (!sendToRig && Live)
        {
            sender.Stop();
        }
    }

    void ResetMotion()
    {
        acceleration = Vector3.zero;
        yaw = 0;
        heave = 0;
        Data.Reset();
        sender.Stop();
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            resets = -1;
            ResetMotion();
        }
    }

    void OnDisable()
    {
        resets = -1;
        ResetMotion();
    }
}
