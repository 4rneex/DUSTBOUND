using UnityEngine;

public class Wheel : MonoBehaviour
{
    public Transform arm;
    public float radius = 0.746f;
    public float spring = 15200;
    public float damper = 4130;
    public float inertia = 47;
    public float grip = 0.81f;
    public float drop = 0.086f;
    public float bump = 0.22f;

    public bool Grounded { get; private set; }
    public float Travel { get; private set; }
    public float Steer => steer;
    public float Slip { get; private set; }
    public float Damage { get; private set; }
    public float Impact { get; private set; }
    public float Torque { get; private set; }
    public float RimSpeed => Mathf.Abs(spin) * radius;
    public float CompressionSpeed { get; private set; }
    public bool OnSoil { get; private set; }

    Vector3 hub;
    Quaternion armRest;
    float spin;
    float angle;
    float steer;
    float lift;
    float displayLift;
    float armLength;
    float restAngle;
    float cooldown;

    void Awake()
    {
        hub = transform.localPosition;
        armRest = arm.localRotation;
        Vector3 span = hub - arm.localPosition;
        armLength = new Vector2(span.z, span.y).magnitude;
        restAngle = Mathf.Atan2(span.y, Mathf.Abs(span.z));
    }

    public void ResetWheel(bool repair)
    {
        if (repair)
        {
            Damage = 0;
        }
        cooldown = 0;
        steer = 0;
        angle = 0;
        Travel = 0;
        spin = 0;
        Torque = 0;
        lift = 0;
        displayLift = 0;
        Grounded = false;
        Slip = 0;
        Impact = 0;
        CompressionSpeed = 0;
        OnSoil = false;
    }

    public void Step(Rigidbody body, float turn, float drive, float brake)
    {
        float dt = Time.fixedDeltaTime;
        float offset = hub.z - 0.38f;
        steer = Mathf.Atan2(turn * offset, 1 - turn * hub.x) * Mathf.Rad2Deg;
        Quaternion frame = body.rotation * Quaternion.Euler(0, steer, 0);
        Vector3 up = body.rotation * Vector3.up;
        Vector3 start = body.position + body.rotation * hub + up * 0.62f;
        bool found = Physics.SphereCast(start, radius, -up, out RaycastHit hit,
            0.62f + drop, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float torque = drive * (1 - 0.42f * Damage);
        float surfaceSpeed = Vector3.Dot(body.GetPointVelocity(start), frame * Vector3.forward);
        float excess = Mathf.Abs(spin * radius) - Mathf.Abs(surfaceSpeed);
        float threshold = Mathf.Max(0.35f, Mathf.Abs(surfaceSpeed) * 0.12f);
        torque *= 1 - Mathf.InverseLerp(threshold, threshold * 2, excess);
        Torque = Mathf.Abs(torque);
        spin += torque * dt / inertia;
        spin = Mathf.MoveTowards(spin, 0, brake * dt / inertia);
        spin = Mathf.Clamp(spin, -26, 26);

        cooldown -= dt;
        bool wasFree = !Grounded;
        Grounded = found && Vector3.Dot(up, hit.normal) > 0.28f;
        Impact = 0;
        CompressionSpeed = 0;
        OnSoil = false;
        Slip = 0;
        if (!Grounded)
        {
            lift = -drop;
            Travel = 0;
            return;
        }

        float height = 0.62f - hit.distance;
        lift = Mathf.Min(height, bump);
        Travel = lift + drop;
        Vector3 velocity = body.GetPointVelocity(hit.point);
        float approach = -Vector3.Dot(velocity, hit.normal);
        CompressionSpeed = Mathf.Max(0, approach);
        OnSoil = hit.collider is TerrainCollider;
        float compression = Mathf.Max(0, height - bump);
        float load = Travel * spring + compression * 105000;
        load += approach * damper * (1 - Damage * 0.52f);
        load = Mathf.Clamp(load, 0, 41000);
        if (cooldown <= 0 && (wasFree || compression > 0.025f))
        {
            Impact = Mathf.Max(0, approach - 2.15f);
            if (Impact > 0)
            {
                Damage = Mathf.Clamp01(Damage + Mathf.Min(0.23f, Impact * 0.062f));
                cooldown = 0.4f;
            }
        }

        Vector3 forward = Vector3.ProjectOnPlane(frame * Vector3.forward, hit.normal).normalized;
        Vector3 side = Vector3.Cross(hit.normal, forward);
        float speed = Vector3.Dot(velocity, forward);
        float drift = Vector3.Dot(velocity, side);
        float slip = spin * radius - speed;
        float reference = Mathf.Max(1.6f, Mathf.Abs(speed));
        Slip = Mathf.Sqrt(slip * slip + drift * drift) / reference;
        float limit = load * grip * (1 - 0.25f * Damage);
        limit *= 1 - 0.22f * Mathf.InverseLerp(0.18f, 0.95f, Slip);
        float stiffness = 11 * load / reference;
        float traction = slip * stiffness / (1 + stiffness * radius * radius * dt / inertia);
        float lateral = -drift * Mathf.Min(9 * load / reference, body.mass / (12 * dt));
        Vector2 force = Vector2.ClampMagnitude(new Vector2(traction, lateral), limit);
        float reaction = force.x * radius;
        float residual = spin - reaction * dt / inertia;
        if (brake > 0 && Mathf.Abs(spin) < 0.001f)
        {
            residual = Mathf.MoveTowards(residual, 0, brake * dt / inertia);
        }
        spin = residual;
        float rolling = Mathf.Clamp(speed * 3, -1, 1) * load * (0.032f + Damage * 0.047f);
        Vector3 push = forward * (force.x - rolling) + side * force.y;
        body.AddForceAtPosition(hit.normal * load + push, hit.point);
    }

    void LateUpdate()
    {
        displayLift = Mathf.MoveTowards(displayLift, lift, Time.deltaTime * 4);
        angle = (angle + spin * Mathf.Rad2Deg * Time.deltaTime) % 360;
        float height = hub.y - arm.localPosition.y + displayLift;
        float tilt = Mathf.Asin(Mathf.Clamp(height / armLength, -1, 1));
        float direction = Mathf.Sign(hub.z - arm.localPosition.z);
        float swing = (restAngle - tilt) * direction * Mathf.Rad2Deg;
        Quaternion movement = Quaternion.AngleAxis(swing, Vector3.right);
        arm.localRotation = movement * armRest;
        transform.localPosition = arm.localPosition + movement * (hub - arm.localPosition);
        transform.localRotation = Quaternion.Euler(0, steer, 0) * Quaternion.Euler(angle, 0, 0);
    }
}
