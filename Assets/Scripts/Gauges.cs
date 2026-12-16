using UnityEngine;

public class Gauges : MonoBehaviour
{
    public Rover rover;
    public MeshFilter digits;
    public MeshRenderer screens;
    public Transform steering, gas, brake, stick;
    public Transform needle, power, charge, health;
    public Transform bearing, reserve, horizon;
    public Transform[] travel;
    public GameObject forward, reverse, pitchPlus, rollPlus;
    public Vector3 destination = new Vector3(0, 0, 300);
    public float cargoMass = 640;
    public float steeringRange = 450;
    public float motorLimit = 240;

    Vector3 north;
    Mesh display;
    MaterialPropertyBlock axles;
    Vector2[] uv;
    Vector4 anglesShown;
    bool changed;
    int cursor;
    float nextReading;

    void Awake()
    {
        north = bearing.localPosition;
        axles = new MaterialPropertyBlock();
        display = digits.mesh;
        display.MarkDynamic();
        uv = display.uv;
    }

    void OnDestroy()
    {
        Destroy(display);
    }

    void LateUpdate()
    {
        var wheels = rover.wheels;
        var left = new Vector2(wheels[0].Steer, wheels[2].Steer);
        var right = new Vector2(wheels[3].Steer, wheels[5].Steer);
        var angles = new Vector4(left.x, left.y, right.x, right.y);
        if (!angles.Equals(anglesShown))
        {
            anglesShown = angles;
            axles.SetVector("_Steer", angles);
            screens.SetPropertyBlock(axles, 2);
        }

        Driver driver = rover.driver;
        Vector3 shaft = new Vector3(0, -.292f, .956f);
        steering.localRotation = Quaternion.AngleAxis(-driver.Steer * steeringRange, shaft);
        gas.localRotation = Quaternion.Euler(14 * driver.Gas, 0, 0);
        brake.localRotation = Quaternion.Euler(14 * driver.Brake, 0, 0);
        float pull = 0;
        if (driver.Handbrake)
        {
            pull = -13;
        }
        stick.localRotation = Quaternion.Euler(pull, 0, 0);
        forward.SetActive(!driver.Reverse);
        reverse.SetActive(driver.Reverse);

        float speed = rover.Speed * 3.6f;
        float angle = Mathf.Lerp(111, -111, speed / 60);
        needle.localRotation = Quaternion.AngleAxis(angle, new Vector3(0, -.174f, .985f));
        if (Time.time >= nextReading)
        {
            nextReading = Time.time + .04f;
            Read(speed);
        }
    }

    void Read(float speed)
    {
        Vector3 angles = rover.transform.eulerAngles;
        float pitch = Mathf.DeltaAngle(angles.x, 0);
        float roll = Mathf.DeltaAngle(angles.z, 0);
        float meters = Vector3.Distance(rover.transform.position, destination);
        bearing.localPosition = north + Vector3.right * (.081432f * angles.y / 360);
        float busAngle = Mathf.Lerp(130, -130, rover.Charge / 100);
        reserve.localRotation = Quaternion.AngleAxis(busAngle, new Vector3(-.229f, -.326f, .917f));
        horizon.localRotation = Quaternion.AngleAxis(roll, new Vector3(-.562f, -.292f, .774f));
        cursor = 0;
        changed = false;
        Number(speed, 2);
        Number(Mathf.RoundToInt(angles.y) % 360);
        Number(rover.Power);
        Number(rover.Charge);
        Number(rover.Health);
        Bar(power, rover.Power / motorLimit);
        Bar(charge, rover.Charge / 100);
        Bar(health, rover.Health / 100);
        for (int i = 0; i < travel.Length; i++)
        {
            Wheel wheel = rover.wheels[i];
            Number(wheel.Travel * 1000);
            Bar(travel[i], wheel.Travel / (wheel.drop + wheel.bump));
        }
        Number(Mathf.Abs(pitch), 2);
        Number(Mathf.Abs(roll), 2);
        pitchPlus.SetActive(pitch >= 0);
        rollPlus.SetActive(roll >= 0);
        Number(meters / 10);
        Number(cargoMass);
        if (changed)
        {
            display.uv = uv;
        }
    }

    void Bar(Transform bar, float fraction)
    {
        bar.localScale = new Vector3(Mathf.Clamp(fraction, .0001f, 1), 1, 1);
    }

    void Number(float value, int width = 3)
    {
        int maximum = 999;
        if (width == 2)
        {
            maximum = 99;
        }
        int number = Mathf.Clamp(Mathf.RoundToInt(value), 0, maximum);
        cursor += width * 4;
        for (int i = 1; i <= width; i++)
        {
            int corner = cursor - 4 * i;
            float left = (number % 10) * .1f;
            number /= 10;
            if (uv[corner].x == left)
            {
                continue;
            }
            changed = true;
            uv[corner].x = left;
            uv[corner + 1].x = left + .1f;
            uv[corner + 2].x = left + .1f;
            uv[corner + 3].x = left;
        }
    }
}
