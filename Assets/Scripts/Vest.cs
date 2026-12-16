using UnityEngine;
using UnityEngine.InputSystem;

[System.Serializable]
public class Vest
{
    public float bumpSpeed = .52f;
    public float slipLimit = .48f;
    public float minFlight = .18f;

    enum Cue { Motor, Turn, Drive, Brake, Slip, Bump, Shift, Handbrake, Load, Unload, Land, Hit, Test }

    const int Chest = 0x000F;
    const int Belt = 0x00F0;
    const int Back = 0x0F00;
    const int Seat = 0xF000;
    const int Left = 0x3333;
    const int Right = 0xCCCC;
    const int Center = 0x6666;
    const int Sides = 0x9999;

    readonly VestLink link = new VestLink();
    readonly float[] ready = new float[(int)Cue.Test + 1];
    Cue active;
    float busy, follow, air, settle, notice;
    int zoneNow, powerNow, length;
    int nextZone, nextPower, level = 60;
    bool reverse, handbrake, driving;
    Vector3 force;

    public string Message { get; private set; } = "";

    public string Menu
    {
        get
        {
            if (Message.Length > 0)
            {
                return Message;
            }
            return link.Ready ? "F7 VEST TEST    F8 LEVEL" : "";
        }
    }

    public void Open()
    {
        level = Mathf.Clamp(PlayerPrefs.GetInt("Shift.Vest", 60), 0, 100);
    }

    void Pulse(Cue cue, int zone, float power, int duration, float delay, int echo = 0)
    {
        float now = Time.unscaledTime;
        if (!link.Ready || level == 0 || now < ready[(int)cue])
        {
            return;
        }
        if (now < busy && cue <= active)
        {
            return;
        }
        int strength = Mathf.RoundToInt(Mathf.Clamp(power, 0, 80) * level / 100f);
        zoneNow = zone;
        powerNow = strength;
        length = duration;
        active = cue;
        ready[(int)cue] = now + delay;
        busy = now + duration * .001f + .06f;
        nextZone = echo;
        if (echo != 0)
        {
            follow = busy;
            nextPower = Mathf.RoundToInt(strength * .72f);
            busy += .14f;
        }
    }

    public void Tick(Driver driver)
    {
        float now = Time.unscaledTime;
        link.Poll(now);
        bool paused = Time.timeScale == 0;
        if (!Application.isFocused || driver.Calibrating)
        {
            Stop();
            return;
        }
        if (!link.Ready || (paused && active != Cue.Test))
        {
            Stop();
        }
        var keys = Keyboard.current;
        if (keys != null && keys.f8Key.wasPressedThisFrame)
        {
            Stop();
            level = level switch
            {
                0 => 30,
                30 => 60,
                60 => 100,
                _ => 0
            };
            PlayerPrefs.SetInt("Shift.Vest", level);
            notice = now + 3;
        }
        if (paused && keys != null && keys.f7Key.wasPressedThisFrame)
        {
            Pulse(Cue.Test, Chest, 45, 130, 1, Back);
            notice = now + 3;
        }
        if (now >= notice)
        {
            Message = "";
        }
        else if (level == 0)
        {
            Message = "TACTSUIT OFF    /    F8 ENABLE";
        }
        else
        {
            Message = $"TACTSUIT   /   {link.Status}   /   {level}%";
        }
        if (zoneNow != 0)
        {
            link.Play(zoneNow, powerNow, length);
            zoneNow = 0;
        }
        else if (nextZone != 0 && now >= follow)
        {
            if (now < busy && (active != Cue.Test || paused))
            {
                link.Play(nextZone, nextPower, 90);
            }
            nextZone = 0;
        }
    }

    public void Drive(Rover car, Vector3 change)
    {
        var driver = car.driver;
        if (driver.Parked || driver.Calibrating || !Application.isFocused || !link.Ready || level == 0)
        {
            driving = false;
            return;
        }
        if (!driving)
        {
            driving = true;
            settle = Time.time + .32f;
            force = Vector3.zero;
            air = 0;
            reverse = driver.Reverse;
            handbrake = driver.Handbrake;
        }
        if (driver.Reverse != reverse)
        {
            reverse = driver.Reverse;
            if (reverse)
            {
                Pulse(Cue.Shift, Seat & Sides, 38, 75, .35f, Seat & Sides);
            }
            else
            {
                Pulse(Cue.Shift, Belt & Center, 36, 90, .35f);
            }
        }
        if (driver.Handbrake && !handbrake && car.Speed > .8f)
        {
            Pulse(Cue.Handbrake, Seat, 52, 140, .55f, Seat & Center);
        }
        handbrake = driver.Handbrake;
        if (Time.time < settle)
        {
            return;
        }
        if (car.Contacts == 0)
        {
            air = car.AirTime;
            force = Vector3.zero;
            return;
        }

        float compression = 0;
        Vector3 hub = Vector3.zero;
        foreach (var wheel in car.wheels)
        {
            if (wheel.CompressionSpeed > compression)
            {
                compression = wheel.CompressionSpeed;
                hub = wheel.transform.localPosition;
            }
        }
        if (air >= minFlight)
        {
            float power = 30 + 13 * compression + 12 * air;
            Pulse(Cue.Land, Belt | Seat, power, 140, .48f, Back);
        }
        air = 0;
        if (compression > bumpSpeed && car.Speed > .4f)
        {
            int side = hub.x < 0 ? Left : Right;
            int axle = hub.z > .8f ? Belt : Seat;
            Pulse(Cue.Bump, axle & side, 18 + 14 * compression, 80, .19f);
        }

        float dt = Time.fixedDeltaTime;
        Vector3 local = Quaternion.Inverse(car.body.rotation) * change / dt;
        force = Vector3.Lerp(force, local, dt / (.12f + dt));
        if (car.Slip > slipLimit && car.Speed > .7f)
        {
            Pulse(Cue.Slip, Belt & Sides, 21 + 18 * car.Slip, 70, .44f, Seat & Sides);
        }
        if (driver.Brake > .08f && Mathf.Abs(force.z) > .25f && car.Speed > .2f)
        {
            int belt = force.z < 0 ? Chest : Back;
            Pulse(Cue.Brake, belt, 23 + 13 * Mathf.Abs(force.z), 130, .45f, belt & Center);
        }
        float surge = reverse ? -force.z : force.z;
        if (driver.Gas > .12f && surge > .28f && car.Power > 1.4f)
        {
            int push = reverse ? Chest : Back;
            Pulse(Cue.Drive, push & Center, 17 + 12 * surge, 125, .58f, push & Sides);
        }
        if (Mathf.Abs(force.x) > .52f && car.Speed > 1.2f)
        {
            int outside = force.x > 0 ? Left : Right;
            Pulse(Cue.Turn, outside & Sides, 16 + 10 * Mathf.Abs(force.x), 120, .4f);
        }
        if (car.Speed > 1 && driver.Gas > .1f && car.Power > 1.4f)
        {
            float rate = Mathf.Clamp01(car.Speed / car.topSpeed);
            Pulse(Cue.Motor, Seat & Center, 14 + 8 * driver.Gas, 85, 1.2f - .65f * rate);
        }
    }

    public void Impact(Vector3 point, float speed)
    {
        if (!driving || Time.time < settle || speed < .35f)
        {
            return;
        }
        int zone = point.z >= 0 ? Chest | Belt : Back | Seat;
        if (Mathf.Abs(point.x) > .45f)
        {
            zone &= point.x < 0 ? Left : Right;
        }
        Pulse(Cue.Hit, zone, 32 + 15 * speed, 145, .38f, zone & Sides);
    }

    public void Transfer(bool loading)
    {
        if (loading)
        {
            Pulse(Cue.Load, Back & Sides, 38, 140, .7f, Seat);
        }
        else
        {
            Pulse(Cue.Unload, Seat, 34, 95, .7f, Back & Sides);
        }
    }

    public void Stop()
    {
        driving = false;
        zoneNow = 0;
        nextZone = 0;
        busy = 0;
    }

    public void Close()
    {
        Stop();
        link.Close();
    }
}
