using UnityEngine;
using UnityEngine.InputSystem;

public enum Page
{
    Driving, Offers, Route, Loading, Review, Unloading, Receipt, Shop, Recall, Recovery, Details
}

public class Dispatch : MonoBehaviour
{
    public MainMenu menu;
    public Navigator nav;
    public Terminal desk;
    public CabKeys keys;
    public Loader loader;
    public Waybill job = new Waybill();
    public Page PageNow { get; private set; } = Page.Offers;
    public int Slot { get; private set; }
    public float Progress { get; private set; }
    public int Dock { get; private set; } = -1;
    public string Message { get; private set; } = "";

    public bool CanAlign => !nav.dash.motion.sendToRig && !nav.dash.motion.Live && !nav.dash.view.InVR;

    Rover car;
    int resets;
    float nextSave, clearAt, lastHealth;
    bool approach, reviewed;
    float parked;
    public bool CanUnload => job.loaded && Dock == job.target && car.Speed < .55f && car.Contacts >= 4;
    const string SaveKey = "Freight01";

    void Start()
    {
        car = nav.rover;
        car.OnDuty = true;
        if (PlayerPrefs.HasKey(SaveKey))
        {
            job = JsonUtility.FromJson<Waybill>(PlayerPrefs.GetString(SaveKey));
        }
        if (job.loaded)
        {
            car.ResetAt(job.checkpoint + Vector3.up * .05f, job.rotation, true);
            Change(Page.Driving);
        }
        else
        {
            ReturnToPad();
            Offers();
        }
        float health = job.loaded ? job.condition : 100;
        car.Service(health, job.charge);
        ApplyLoad();
        if (menu)
        {
            menu.Open(this);
        }
        else
        {
            desk.Sound("Wake");
        }
    }

    void ReturnToPad()
    {
        var pad = nav.docks[job.home];
        car.ResetAt(pad.position + Vector3.up * .13f, pad.rotation, true);
        Dock = job.home;
    }

    void ApplyLoad()
    {
        job.Fit(car);
        nav.gauges.cargoMass = job.loaded ? job.Mass : 0;
        loader.Show(job.item, job.loaded ? 1 : 0);
        resets = car.Resets;
        lastHealth = car.Health;
        approach = false;
        reviewed = false;
        parked = 0;
    }

    void Change(Page page)
    {
        PageNow = page;
        Progress = 0;
        Message = "";
        bool open = page != Page.Driving;
        car.driver.Parked = open;
        nav.dash.AtDesk = open;
        nav.dash.view.AtDesk = open;
        if (job.home != job.target)
        {
            nav.SelectRoute(job.home, job.target, job.tier);
        }
        desk.Refresh(this);
    }

    void Offers()
    {
        Slot = 0;
        Offer();
    }

    void Offer()
    {
        if (Slot < 5)
        {
            int destination = (job.home + Slot + 1) % 6;
            int index = (job.home * 6 + destination) * 3 + 1;
            job.Offer(destination, nav.distance[index]);
        }
        Change(Page.Offers);
    }

    void Update()
    {
        keys.Read();
        if (menu && menu.Handle())
        {
            return;
        }
        bool busy = PageNow == Page.Loading || PageNow == Page.Unloading;
        bool setup = keys.Binding || car.driver.Calibrating;
        car.driver.Parked = PageNow != Page.Driving || keys.Binding;
        if (Message.Length > 0 && Time.time >= clearAt)
        {
            Message = "";
        }
        if (busy)
        {
            Transfer(Time.deltaTime);
        }
        else if (!setup && !nav.dash.help.activeSelf)
        {
            if (PageNow == Page.Driving)
            {
                Travel(Time.deltaTime);
            }
            else
            {
                Menu();
            }
        }
        desk.Tick(this);
    }

    void Menu()
    {
        int step = 0;
        if (keys.Next)
        {
            step++;
        }
        if (keys.Previous)
        {
            step--;
        }
        if (keys.Back)
        {
            if (PageNow == Page.Shop)
            {
                Slot = 5;
            }
            if (PageNow == Page.Route || PageNow == Page.Shop || PageNow == Page.Receipt)
            {
                Offer();
            }
            else
            {
                Change(Page.Driving);
            }
            desk.Sound("Select");
            return;
        }
        if (step != 0)
        {
            if (PageNow == Page.Offers)
            {
                Slot = (Slot + step + 6) % 6;
                Offer();
            }
            else if (PageNow == Page.Shop)
            {
                Slot = (Slot + step + 5) % 5;
                Change(Page.Shop);
            }
            else if (PageNow == Page.Route)
            {
                job.tier = (job.tier + step + 3) % 3;
                Change(Page.Route);
            }
            desk.Sound("Select");
        }
        if (keys.Confirm)
        {
            Confirm();
        }
    }

    void Confirm()
    {
        switch (PageNow)
        {
            case Page.Offers:
                if (Slot == 5)
                {
                    Slot = 0;
                    Change(Page.Shop);
                }
                else
                {
                    Change(Page.Route);
                }
                break;
            case Page.Route:
                if (car.Charge < 18)
                {
                    Note("LOW POWER    /    FLEET SERVICE   >   PIT STOP", "Denied");
                    return;
                }
                var pad = nav.docks[job.home];
                if (CanAlign)
                {
                    car.ResetAt(pad.position + Vector3.up * .13f, pad.rotation, false);
                }
                Change(Page.Loading);
                return;
            case Page.Review:
                Dock = nav.FindPad();
                if (!CanUnload)
                {
                    Change(Page.Driving);
                    Note("RETURN TO THE PAD", "Denied");
                    return;
                }
                Change(Page.Unloading);
                return;
            case Page.Receipt:
                Offers();
                break;
            case Page.Shop:
                Purchase();
                return;
            case Page.Details:
                Change(Page.Driving);
                break;
            case Page.Recovery:
                car.Recover();
                Change(Page.Driving);
                break;
            case Page.Recall:
                job.loaded = false;
                job.condition = 100;
                job.charge = 100;
                ReturnToPad();
                ApplyLoad();
                Offers();
                Save();
                break;
        }
        desk.Sound("Accept");
    }

    void Transfer(float dt)
    {
        Progress = Mathf.Min(1, Progress + dt / 3);
        bool pickup = PageNow == Page.Loading;
        loader.Show(job.item, pickup ? Progress : 1 - Progress);
        if (Progress < 1)
        {
            return;
        }
        car.vest.Transfer(pickup);
        job.loaded = pickup;
        if (pickup)
        {
            job.seconds = 0;
            job.checkpoint = car.body.position;
            job.rotation = car.body.rotation;
            car.SetCargo(100);
            nav.overview = false;
            Change(Page.Driving);
            Note("LOCKS SECURE    /    CLEAR TO DEPART", "Accept");
        }
        else
        {
            job.credits += job.Pay;
            job.trips++;
            job.home = job.target;
            car.SetCargo(100);
            Slot = 0;
            Change(Page.Receipt);
            desk.Sound("Paid");
        }
        ApplyLoad();
        Save();
    }

    void Purchase()
    {
        if (Slot == 4)
        {
            car.Service(100, 100);
        }
        else
        {
            if (job.levels[Slot] >= 2)
            {
                Note("BOTH STAGES INSTALLED", "Denied");
                return;
            }
            int cost = job.Price(Slot);
            if (job.credits < cost)
            {
                Note($"NEED {cost - job.credits} MORE CR", "Denied");
                return;
            }
            job.credits -= cost;
            job.levels[Slot]++;
            job.Fit(car);
        }
        Save();
        desk.Refresh(this);
        Note(Slot == 4 ? "BATTERY FULL    /    CHASSIS READY" : "FIT CHECK PASSED", "Fit");
    }

    void Note(string message, string sound)
    {
        Message = message;
        clearAt = Time.time + 3;
        desk.Sound(sound);
    }

    void Travel(float dt)
    {
        Dock = nav.FindPad();
        float distance = Vector3.Distance(transform.position, nav.gauges.destination);
        bool stopped = car.Speed < .55f;
        var keyboard = Keyboard.current;
        bool recover = keyboard != null && keyboard.rKey.wasPressedThisFrame;
        bool tow = keyboard != null && keyboard.tKey.wasPressedThisFrame;
        if (keys.OnWheel)
        {
            recover |= keys.Previous;
            tow |= keys.Next;
        }
        if (recover)
        {
            if (stopped)
            {
                Change(Page.Recovery);
            }
            else
            {
                Note("STOP BEFORE RECOVERY", "Denied");
            }
            return;
        }
        if (transform.position.y < 0)
        {
            ReturnToPad();
            tow = true;
        }
        if (tow)
        {
            if (stopped)
            {
                Change(Page.Recall);
            }
            else
            {
                Note("STOP TO REQUEST A TOW", "Denied");
            }
            return;
        }

        if (job.loaded)
        {
            Track(dt, distance);
        }
        if (keys.Route)
        {
            job.tier = (job.tier + 1) % 3;
            nav.SelectRoute(job.home, job.target, job.tier);
            desk.Sound("Select");
        }
        if (keys.Map)
        {
            nav.overview = !nav.overview;
            desk.Sound("Select");
        }
        if (keys.Shift)
        {
            if (stopped && car.driver.Gas < .05f)
            {
                car.driver.Reverse = !car.driver.Reverse;
                desk.Sound("Select");
            }
            else
            {
                Note("STOP AND RELEASE GAS", "Denied");
            }
        }
        if (!CanUnload)
        {
            parked = 0;
            reviewed = false;
        }
        else if (!reviewed && !keys.Held)
        {
            parked += dt;
            if (parked >= .65f)
            {
                Review();
                return;
            }
        }
        if (keys.Confirm)
        {
            CheckIn(stopped, distance);
        }
    }

    void Track(float dt, float distance)
    {
        job.seconds += dt;
        job.condition = car.Health;
        if (resets != car.Resets)
        {
            job.fines += 60;
            resets = car.Resets;
            Note("RECOVERY    /    60 CR SERVICE FEE", "Denied");
        }
        if (lastHealth - car.Health >= 1)
        {
            lastHealth = car.Health;
            Note(car.LastHit + "    /    CHECK FREIGHT", "Alert");
        }
        if (!approach && distance < 140)
        {
            approach = true;
            desk.Sound("Beacon");
        }
        if (Time.time >= nextSave && car.Contacts >= 4)
        {
            Save();
        }
    }

    void Review()
    {
        reviewed = true;
        Change(Page.Review);
        desk.Sound("Wake");
    }

    void CheckIn(bool stopped, float distance)
    {
        if (!stopped)
        {
            Note("STOP BEFORE CHECK-IN", "Denied");
        }
        else if (Dock >= 0 && !job.loaded)
        {
            job.home = Dock;
            Offers();
            desk.Sound("Wake");
        }
        else if (CanUnload)
        {
            Review();
        }
        else if (car.Charge <= 0)
        {
            Change(Page.Recall);
        }
        else if (job.loaded && Dock >= 0 && Dock != job.target)
        {
            Note($"AT {Waybill.Ports[Dock]}    /    DELIVER TO {Waybill.Ports[job.target]}", "Denied");
        }
        else if (job.loaded && distance > 40)
        {
            Change(Page.Details);
            desk.Sound("Wake");
        }
        else
        {
            Note(nav.Guidance(job), "Denied");
        }
    }

    void Save()
    {
        job.charge = car.Charge;
        if (job.loaded && car.Contacts >= 4)
        {
            job.checkpoint = car.body.position;
            job.rotation = car.body.rotation;
        }
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(job));
        PlayerPrefs.Save();
        nextSave = Time.time + 15;
    }

    void OnApplicationQuit()
    {
        if (car && PageNow != Page.Loading && PageNow != Page.Unloading)
        {
            Save();
        }
    }
}
