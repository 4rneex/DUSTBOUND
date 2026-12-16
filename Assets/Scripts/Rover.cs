using UnityEngine;
using UnityEngine.InputSystem;

public class Rover : MonoBehaviour
{
    public Rigidbody body;
    public Driver driver;
    public Wheel[] wheels;
    public Vest vest = new Vest();
    public Vector3 balance = new Vector3(0, 1.26f, 0.38f);
    public float driveTorque = 695;
    public float brakeTorque = 1670;
    public float turnRadius = 5.4f;
    public float topSpeed = 17;
    public float reverseSpeed = 5;
    public Vector2[] lanes;

    public int Contacts { get; private set; }
    public float Health { get; private set; } = 100;
    public float Slip { get; private set; }
    public float Sway { get; private set; }
    public float Speed => body.linearVelocity.magnitude;
    public float Power { get; private set; }
    public float Charge { get; private set; } = 100;
    public float Wear { get; private set; }
    public float AirTime { get; private set; }
    public int Resets { get; private set; }

    public Waybill freight { get; set; }
    public bool OnDuty { get; set; }
    public string LastHit { get; private set; }
    Vector3 previous;
    float strain;
    Vector3 start;
    Quaternion facing;
    float cooldown;

    void Awake()
    {
        vest.Open();
        body.centerOfMass = balance;
        start = body.position;
        facing = body.rotation;
    }

    public void SetCargo(float health)
    {
        Health = health;
        LastHit = "";
        strain = 0;
        cooldown = .5f;
    }

    public void Service(float health, float charge)
    {
        SetCargo(health);
        Charge = charge;
        foreach (var wheel in wheels)
        {
            wheel.ResetWheel(true);
        }
    }

    void Update()
    {
        var keys = Keyboard.current;
        if (keys == null || driver.Calibrating || driver.Parked)
        {
            return;
        }
        if (!OnDuty && (keys.tKey.wasPressedThisFrame || body.position.y < -40))
        {
            ResetAt(start, facing, true);
            return;
        }
        for (int i = 0; i < lanes.Length; i++)
        {
            if (keys[Key.Digit1 + i].wasPressedThisFrame)
            {
                Vector3 lane = new Vector3(lanes[i].x, 0.02f, lanes[i].y);
                ResetAt(lane, Quaternion.identity, true);
                return;
            }
        }
        if (keys.rKey.wasPressedThisFrame && !OnDuty)
        {
            Recover();
        }
    }

    public void Recover()
    {
        Vector3 spot = body.position + Vector3.up * 12;
        if (Physics.Raycast(spot, Vector3.down, out var hit, 70))
        {
            Quaternion heading = Quaternion.Euler(0, body.rotation.eulerAngles.y, 0);
            Quaternion slope = Quaternion.FromToRotation(Vector3.up, hit.normal);
            ResetAt(hit.point + hit.normal * 0.09f, slope * heading, false);
        }
        else
        {
            ResetAt(start, facing, false);
        }
    }

    public void ResetAt(Vector3 position, Quaternion rotation, bool repair)
    {
        Terrain ground = Terrain.activeTerrain;
        if (ground)
        {
            foreach (Wheel wheel in wheels)
            {
                Vector3 foot = wheel.transform.localPosition;
                foot.y = 0;
                Vector3 point = position + rotation * foot;
                float surface = ground.SampleHeight(point) + ground.transform.position.y;
                float depth = surface - point.y;
                if (depth > wheel.bump)
                {
                    position.y += depth;
                }
            }
        }
        body.position = position;
        body.rotation = rotation;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        driver.ResetDrive();
        foreach (Wheel wheel in wheels)
        {
            wheel.ResetWheel(repair);
        }
        if (repair)
        {
            Health = 100;
            Charge = 100;
        }
        AirTime = 0;
        cooldown = 0.5f;
        previous = Vector3.zero;
        strain = 0;
        vest.Stop();
        Resets++;
    }

    void FixedUpdate()
    {
        float speed = Speed;
        float limit = topSpeed;
        float gas = driver.Gas;
        if (driver.Reverse)
        {
            limit = reverseSpeed;
            gas = -gas;
        }
        if (Charge <= 0)
        {
            gas = 0;
        }
        float drive = driveTorque * gas * Mathf.Clamp01((limit - speed) / 2);
        float turn = driver.Steer / (turnRadius + 0.40f * speed * speed);
        float impact = 0;
        Contacts = 0;
        Slip = 0;
        Wear = 0;
        foreach (Wheel wheel in wheels)
        {
            float brake = brakeTorque * driver.Brake;
            if (driver.Handbrake && wheel.transform.localPosition.z < 0)
            {
                brake = brakeTorque * 2;
            }
            wheel.Step(body, turn, drive, brake);
            if (wheel.Grounded)
            {
                Contacts++;
            }
            impact = Mathf.Max(impact, wheel.Impact);
            Slip = Mathf.Max(Slip, wheel.Slip);
            Wear = Mathf.Max(Wear, wheel.Damage);
        }
        if (Contacts == 0)
        {
            AirTime += Time.fixedDeltaTime;
        }
        else
        {
            AirTime = 0;
        }
        Power = 1.4f + Mathf.Abs(drive) * speed * 0.009f;
        float capacity = OnDuty ? 750 : 3240;
        if (!driver.Parked)
        {
            Charge = Mathf.Max(0, Charge - Power * Time.fixedDeltaTime / capacity);
        }
        Sway = 0;
        if (freight != null && !driver.Parked)
        {
            Stress();
        }
        vest.Drive(this, body.linearVelocity - previous);
        previous = body.linearVelocity;
        cooldown -= Time.fixedDeltaTime;
        Hit(impact);
    }

    void Stress()
    {
        float dt = Time.fixedDeltaTime;
        var change = body.linearVelocity - previous;
        var acceleration = transform.InverseTransformDirection(change) / dt;
        float tilt = Vector3.Angle(Vector3.up, transform.up);
        bool liquid = freight.item == 5;
        float angle = liquid ? 12 : 21;
        float lean = Mathf.InverseLerp(angle, 48, tilt);
        Sway = Mathf.Abs(acceleration.x) + Mathf.Abs(acceleration.z) * .54f;
        float force = Mathf.InverseLerp(liquid ? .95f : 2.8f, 6, Sway);
        strain = Mathf.MoveTowards(strain, force, dt * 5);
        if (cooldown > 0 || Contacts == 0)
        {
            return;
        }
        if (lean > 0 || strain > .04f)
        {
            float loss = (lean * 2.6f + strain * 3.2f) * dt;
            Health = Mathf.Max(0, Health - loss * freight.Fragility);
            LastHit = lean > strain ? "TILT" : "SWAY";
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        float speed = collision.impulse.magnitude / body.mass;
        Hit(speed - 1.5f);
        if (!driver.Parked && collision.contactCount > 0)
        {
            Vector3 point = transform.InverseTransformPoint(collision.GetContact(0).point);
            vest.Impact(point, speed);
        }
    }

    void LateUpdate()
    {
        vest.Tick(driver);
    }

    void OnDisable()
    {
        vest.Close();
    }

    void Hit(float strength)
    {
        if (strength > 0 && cooldown <= 0 && !driver.Parked)
        {
            float damage = strength * 6;
            if (freight != null)
            {
                damage *= freight.Fragility;
            }
            Health = Mathf.Max(0, Health - Mathf.Min(23, damage));
            LastHit = "IMPACT";
            cooldown = 0.42f;
        }
    }
}
