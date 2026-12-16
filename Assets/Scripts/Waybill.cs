using UnityEngine;

[System.Serializable]
public class Waybill
{
    public int credits, trips, home, item, target, rate, limit, fines;
    public int tier = 1;
    public int[] levels = new int[4];
    public bool loaded;
    public float seconds;
    public float condition = 100;
    public float charge = 100;
    public Vector3 checkpoint;
    public Quaternion rotation = Quaternion.identity;

    public static readonly string[] Places = { "Central Hub", "Mining Facility", "Research Outpost", "Power Station", "Habitat", "Landing Site" };
    public static readonly string[] Ports = { "CH-01", "MF-12", "RS-07", "PS-03", "HB-16", "LS-04" };
    public static readonly string[] Goods = { "Steel beams", "Optical bench", "Core samples", "Medical kit", "Oxygen tanks", "Fluid drums", "Heat exchanger" };
    public static readonly string[] Care = { "Heavy load. Brake early.", "Fragile optics. Avoid hard landings.", "Keep the sample cases upright.", "Priority freight. Beat the clock for a bonus.", "Sealed tanks. Keep clear of rocks.", "Liquid load. Take bends gently.", "Heavy and fragile. Avoid crater rims." };
    public static readonly string[] Parts = { "Dampers", "Mesh wheels", "Cargo cradle", "Drive motors" };
    public static readonly string[] Effect = { "More damping on landing", "More grip on loose ground", "Less damage to freight", "More torque on climbs" };
    public static readonly string[] Trails = { "SAFE", "BALANCED", "EXTREME" };
    static readonly int[] weight = { 840, 240, 570, 175, 450, 680, 960 };
    static readonly int[] premium = { 60, 170, 80, 110, 125, 165, 215 };
    static readonly int[] price = { 460, 580, 490, 640 };
    static readonly float[] risk = { .46f, 1.55f, .84f, .78f, 1.23f, 1.03f, 1.47f };
    static readonly int[,] goods = {
        { 0,0,1,6,3,4 },
        { 2,0,2,0,4,2 },
        { 1,1,0,5,3,2 },
        { 6,6,5,0,4,6 },
        { 3,4,3,4,0,3 },
        { 0,0,1,6,3,0 }
    };
    public int Mass => weight[item];
    public float Fragility => risk[item] * (1 - .18f * levels[2]);
    public int Price(int part) => price[part] * (levels[part] + 1);

    public void Offer(int destination, float km)
    {
        target = destination;
        item = goods[home, destination];
        if (trips > 0 && (trips + target) % 3 == 0)
        {
            item = (item + trips + 1) % weight.Length;
        }
        rate = 150 + Mathf.RoundToInt(km * 8) * 10 + premium[item];
        limit = Mathf.CeilToInt(km * 135 + 90);
        seconds = 0;
        condition = 100;
        fines = 0;
    }

    public int Freight => Mathf.RoundToInt(rate * (.40f + .60f * condition / 100));
    public int Bonus
    {
        get
        {
            if (item == 3 && seconds <= limit)
            {
                return Mathf.RoundToInt(rate * .35f);
            }
            if (condition >= 95)
            {
                return Mathf.RoundToInt(rate * .15f);
            }
            return 0;
        }
    }

    public int Pay => Mathf.Max(rate / 4, Freight + Bonus - fines);

    public void Fit(Rover rover)
    {
        foreach (var wheel in rover.wheels)
        {
            wheel.grip = .81f * (1 + .10f * levels[1]);
            wheel.damper = 4130 * (1 + .12f * levels[0]);
        }
        rover.driveTorque = 695 * (1 + .12f * levels[3]);
        int mass = loaded ? Mass : 0;
        rover.body.mass = 4800 + mass;
        Vector3 slot = new Vector3(0, 2.12f, -2.04f);
        rover.body.centerOfMass = Vector3.Lerp(rover.balance, slot, mass / rover.body.mass);
        rover.freight = loaded ? this : null;
    }
}
