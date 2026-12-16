using UnityEngine;

public class RideAudio : MonoBehaviour
{
    public Rover rover;
    public DriveView view;
    public Dispatch dispatch;
    public WheelTrail trail;
    public AudioSource motor, coil, brake;
    public AudioSource cabin, gravel, deck, hull;
    public AudioSource thud, shock, cargo, lift;
    public AudioClip spring, strut, frame;
    public AudioClip clamps, latch, flex, relay;
    public AudioClip pickup, drop;
    public float volume = 1f;

    float inside, level, previousLevel;
    float compression, collision;
    Vector3 hub, contact;
    float nextSpring, nextHit, nextRattle, nextCreak;
    float vibration, sway;
    int resets = -1;
    bool reverse, strained;
    Page lastPage;

    void FixedUpdate()
    {
        foreach (var wheel in rover.wheels)
        {
            if (wheel.CompressionSpeed > compression)
            {
                compression = wheel.CompressionSpeed;
                hub = wheel.transform.localPosition;
            }
        }
        sway = Mathf.MoveTowards(sway, rover.Sway, Time.fixedDeltaTime * 8);
    }

    void OnCollisionEnter(Collision hit)
    {
        float speed = hit.impulse.magnitude / rover.body.mass;
        if (speed > collision && hit.contactCount > 0)
        {
            collision = speed;
            contact = transform.InverseTransformPoint(hit.GetContact(0).point);
        }
    }

    void LateUpdate()
    {
        if (Time.timeScale == 0)
        {
            return;
        }

        bool seated = view.InCab || view.InVR || view.AtDesk;
        float target = seated ? 1 : 0;
        inside = Mathf.MoveTowards(inside, target, 7 * Time.deltaTime);
        previousLevel = level;
        level = inside * volume;
        thud.volume = level;
        shock.volume = level;
        cargo.volume = level;
        lift.volume = level * .31f;
        if (dispatch)
        {
            dispatch.desk.speaker.volume = inside;
            Transfer();
        }
        if (resets != rover.Resets || rover.driver.Parked)
        {
            resets = rover.Resets;
            reverse = rover.driver.Reverse;
            nextSpring = nextHit = nextRattle = Time.time + .32f;
            vibration = 0;
            strained = false;
            sway = 0;
        }
        else
        {
            Suspension();
            Cargo();
        }

        Drive();
        compression = 0;
        collision = 0;
    }

    void Drive()
    {
        float rim = 0;
        float torque = 0;
        int soil = 0;
        foreach (var wheel in rover.wheels)
        {
            rim += wheel.RimSpeed;
            torque += wheel.Torque;
            if (wheel.OnSoil && (!trail || !trail.Paved(wheel.transform.position)))
            {
                soil++;
            }
        }
        int count = rover.wheels.Length;
        rim /= count;
        float pitch = Mathf.Clamp(rim / 10, .15f, 1.92f);
        float spin = Mathf.InverseLerp(.12f, 2.5f, rim);
        float speed = Mathf.Clamp01(rim / rover.topSpeed);
        float load = torque / (count * rover.driveTorque);
        Blend(motor, spin * (.057f + .086f * speed + .057f * load), pitch);
        Blend(coil, spin * load * .102f, pitch);
        Blend(brake, spin * rover.driver.Brake * .096f, pitch);
        Blend(cabin, .085f, 1);

        float travel = Vector3.ProjectOnPlane(rover.body.linearVelocity, transform.up).magnitude;
        float rolling = Mathf.InverseLerp(.12f, 1.65f, Mathf.Max(travel, rim));
        float rate = Mathf.Clamp01(travel / rover.topSpeed);
        float slip = Mathf.Clamp01(rover.Slip);
        float gain = rolling * (.07f + .135f * rate + .085f * slip) / count;
        float pace = .56f + .74f * rate;
        Blend(gravel, gain * soil * 1.15f, pace);
        Blend(deck, gain * (rover.Contacts - soil) * .68f, pace);
        float hum = rolling * (.038f + .087f * rate) * rover.Contacts / count;
        Blend(hull, hum + vibration * .16f, 1);
        vibration = Mathf.MoveTowards(vibration, 0, Time.deltaTime * 2.7f);
    }

    void Suspension()
    {
        float force = Mathf.Max(compression, collision);
        vibration = Mathf.Max(vibration, Mathf.InverseLerp(.12f, 2.6f, force));
        if (collision > .35f || compression > 1.95f)
        {
            if (Time.time >= nextHit)
            {
                bool frameHit = collision > compression;
                AudioClip sound = frameHit ? frame : thud.clip;
                thud.transform.localPosition = frameHit ? contact : hub;
                thud.pitch = Random.Range(.94f, 1.04f);
                thud.PlayOneShot(sound, Mathf.Lerp(.16f, .62f, force / 3.9f));
                nextHit = Time.time + .38f;
                nextSpring = Time.time + .18f;
            }
        }
        else if (compression > .42f && Time.time >= nextSpring)
        {
            shock.transform.localPosition = hub;
            shock.pitch = Random.Range(.9f, 1.08f);
            AudioClip part = Random.value < .5f ? strut : spring;
            shock.PlayOneShot(part, .062f + .095f * compression);
            nextSpring = Time.time + Random.Range(.14f, .24f);
        }
    }

    void Cargo()
    {
        if (reverse != rover.driver.Reverse)
        {
            reverse = rover.driver.Reverse;
            lift.PlayOneShot(relay, .68f);
        }
        if (rover.freight == null)
        {
            return;
        }

        float mass = rover.freight.Mass / 960f;
        float jolt = Mathf.Max(compression, collision);
        if (jolt > .84f && Time.time >= nextRattle)
        {
            AudioClip sound = jolt > 1.85f ? clamps : latch;
            cargo.pitch = 1.08f - .14f * mass;
            cargo.PlayOneShot(sound, (.12f + .11f * mass) * Mathf.Clamp01(jolt / 2));
            nextRattle = Time.time + .64f;
            nextCreak = Time.time + .8f;
        }
        if (rover.Contacts == 0 || sway < .27f)
        {
            strained = false;
        }
        else if (sway > .66f && !strained && Time.time > nextCreak)
        {
            strained = true;
            cargo.pitch = 1.06f - .14f * mass;
            cargo.PlayOneShot(flex, .072f + .06f * mass);
            nextCreak = Time.time + Random.Range(2.2f, 3.6f);
        }
    }

    void Blend(AudioSource source, float gain, float pitch)
    {
        float amount = 1 - Mathf.Exp(-Time.deltaTime * 19);
        float current = gain;
        if (previousLevel > .001f)
        {
            current = source.volume / previousLevel;
        }
        float mix = Mathf.Lerp(current, gain, amount);
        if (mix < .00001f)
        {
            mix = 0;
        }
        source.volume = mix * level;
        source.pitch = Mathf.Lerp(source.pitch, pitch, amount);
    }

    void Transfer()
    {
        if (lastPage == dispatch.PageNow)
        {
            return;
        }
        lastPage = dispatch.PageNow;
        if (lastPage == Page.Loading)
        {
            lift.PlayOneShot(pickup);
        }
        if (lastPage == Page.Unloading)
        {
            lift.PlayOneShot(drop);
        }
    }
}
