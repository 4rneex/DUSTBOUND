using UnityEngine;
using UnityEngine.UI;

public class Terminal : MonoBehaviour
{
    public Transform monitor;
    public Text port, wallet, type, serial, stamp, page, title, caption, note, units, value, action, guide;
    public Text strip, copy, tab;
    public RawImage picture, feed;
    public RectTransform fill;
    public Camera rear;
    public AudioSource speaker;
    public AudioClip[] sounds;
    public Texture2D[] icons, charts;
    public Color amber, mint;
    float next;
    float height;
    int itemShown = -1;
    float reading;
    string cargo;

    public void Sound(string clip)
    {
        if (!Application.isPlaying)
        {
            return;
        }
        foreach (var sound in sounds)
        {
            if (sound.name == clip)
            {
                float volume = clip == "Alert" || clip == "Beacon" ? .46f : .38f;
                speaker.PlayOneShot(sound, volume);
                return;
            }
        }
    }

    public void Refresh(Dispatch run)
    {
        var job = run.job;
        var state = run.PageNow;
        bool transfer = state == Page.Loading || state == Page.Unloading;
        bool shop = state == Page.Shop;
        int slot = run.Slot;
        int station = job.home;
        if (state == Page.Unloading || state == Page.Review)
        {
            station = job.target;
        }
        port.text = Waybill.Ports[station] + "    /    " + Waybill.Places[station].ToUpperInvariant();
        wallet.text = $"{job.credits:N0}  CR";
        type.text = "CARGO    /    " + (job.item + 1).ToString("00");
        serial.text = $"VSL    86  {job.trips + 1:0000}";
        stamp.text = job.Mass + " KG";
        page.text = $"DISPATCH     /     {slot + 1:00}   OF   06";
        tab.text = "06   SERVICE";
        tab.color = mint;
        if (state != Page.Offers)
        {
            tab.text = Waybill.Ports[job.target];
        }
        title.text = Waybill.Places[job.target];
        caption.text = Waybill.Goods[job.item];
        note.text = Waybill.Care[job.item];
        units.text = "BASE RATE";
        value.text = job.rate + " CR";
        action.text = "PLAN ROUTE";
        picture.texture = icons[job.item];
        picture.gameObject.SetActive(!transfer);
        feed.gameObject.SetActive(transfer);
        fill.parent.gameObject.SetActive(transfer);
        rear.enabled = transfer;

        if ((state == Page.Offers && slot == 5) || shop)
        {
            Service(run, shop);
        }
        else if (state == Page.Route)
        {
            var nav = run.nav;
            int index = nav.Index;
            picture.texture = charts[index];
            type.text = "FROM    /    " + Waybill.Ports[job.home];
            serial.text = "TO    /    " + Waybill.Ports[job.target];
            stamp.text = $"{nav.distance[index]:0.00} KM";
            page.text = $"ROUTE     /     {job.tier + 1:00}   OF   03";
            title.text = Waybill.Trails[job.tier];
            caption.text = $"Peak slope   {nav.grade[index]:0.0}°";
            if (job.item == 3)
            {
                note.text = "Priority bonus within " + Clock(job.limit);
            }
            units.text = "BATTERY";
            value.text = $"{nav.rover.Charge:0}%";
            action.text = "LOAD";
            if (run.CanAlign)
            {
                action.text = "ALIGN + LOAD";
            }
        }
        else if (transfer)
        {
            type.text = "AFT    /    CAM 02";
            page.text = "TRANSFER IN PROGRESS";
            title.text = state == Page.Loading ? "Loading" : "Unloading";
            note.text = "Stay parked until the lock clears.";
            units.text = "LIFT";
            action.text = "BUSY";
        }
        else if (state == Page.Receipt || state == Page.Review)
        {
            bool paid = state == Page.Receipt;
            page.text = paid ? $"SIGNED    /    RUN {job.trips:0000}" : "RECEIVING    /    ON PAD";
            title.text = paid ? "Payment posted" : "Ready to unload";
            caption.text = Waybill.Goods[job.item] + $"    {job.condition:0}%";
            note.text = $"Freight {job.Freight}     Bonus +{job.Bonus}     Fees -{job.fines}";
            if (job.Pay > job.Freight + job.Bonus - job.fines)
            {
                note.text = "Service fees capped. Minimum pay applies.";
            }
            units.text = paid ? "CREDITED" : "PAYOUT";
            value.text = job.Pay + " CR";
            action.text = paid ? "NEXT JOB" : "UNLOAD";
            serial.text = "TIME    " + Clock(job.seconds);
        }
        else if (state == Page.Details)
        {
            page.text = "IN TRANSIT    /    " + Waybill.Trails[job.tier];
            serial.text = "TIME    " + Clock(job.seconds);
            units.text = "EST. PAY";
            value.text = job.Pay + " CR";
            caption.text = Waybill.Goods[job.item] + $"    {job.condition:0}%";
            note.text = "Stop on the transfer pad at " + Waybill.Ports[job.target] + ".";
            if (job.item == 3)
            {
                note.text = "Priority window   " + Clock(job.limit - job.seconds);
            }
            action.text = "RESUME";
        }
        else if (state == Page.Recovery)
        {
            page.text = "RECOVERY    /    CONFIRM";
            title.text = "Right the rover?";
            caption.text = "Lift and reset";
            note.text = "Stay here. Keep cargo and damage.";
            units.text = "SERVICE FEE";
            value.text = job.loaded ? "60 CR" : "FREE";
            action.text = "RECOVER";
        }
        else if (state == Page.Recall)
        {
            page.text = "RECOVERY    /    CONFIRM";
            title.text = "Return to depot?";
            caption.text = Waybill.Places[job.home];
            note.text = job.loaded ? "Cancels this run. No payout." : "Return empty to your last depot.";
            units.text = "TOW SERVICE";
            value.text = "FREE";
            action.text = "CALL TOW";
        }
        if (state == Page.Recovery || state == Page.Recall)
        {
            tab.text = "ARK-06";
            type.text = "RESCUE    /    07";
            picture.texture = icons[8];
            serial.text = "VSL   /   SERVICE";
            stamp.text = "ARK-06";
        }
        next = 0;
    }

    void Service(Dispatch run, bool shop)
    {
        var job = run.job;
        int part = run.Slot;
        tab.text = shop ? "05   PIT STOP" : "ARK-06";
        type.text = "WORKSHOP    /    07";
        title.text = "Fleet service";
        caption.text = "Charge and refit";
        note.text = "Four upgrades and a free battery swap.";
        stamp.text = "ARK-06";
        serial.text = "VSL   /   SERVICE";
        units.text = "BATTERY";
        value.text = $"{run.nav.rover.Charge:0}%";
        action.text = "OPEN SHOP";
        picture.texture = icons[7];
        if (!shop)
        {
            return;
        }
        page.text = $"WORKSHOP     /     {part + 1:00}   OF   05";
        if (part == 4)
        {
            title.text = "Pit stop";
            caption.text = "Battery and running gear";
            note.text = "Full charge and suspension service.";
            picture.texture = icons[10];
            action.text = "FREE SERVICE";
            return;
        }
        int level = job.levels[part];
        title.text = Waybill.Parts[part];
        picture.texture = icons[7 + part];
        caption.text = "Installed   " + level + " / 2";
        note.text = Waybill.Effect[part];
        units.text = "FIT COST";
        value.text = level == 2 ? "MAX" : job.Price(part) + " CR";
        action.text = level == 2 ? "FITTED" : "BUY + FIT";
    }

    static string Clock(float seconds)
    {
        int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return $"{total / 60:00}:{total % 60:00}";
    }

    string CargoStatus(Waybill job, float health)
    {
        bool timed = job.item == 3;
        float amount = timed ? Mathf.Ceil(job.limit - job.seconds) : health;
        if (itemShown != job.item || reading != amount)
        {
            itemShown = job.item;
            reading = amount;
            string detail = timed ? Clock(amount) : $"{health:0}%";
            cargo = Waybill.Goods[job.item].ToUpperInvariant() + "    /    " + detail;
        }
        return cargo;
    }

    public void Tick(Dispatch run)
    {
        var nav = run.nav;
        var keys = run.keys;
        bool open = run.PageNow != Page.Driving;
        float slide = open ? 1 : 0;
        if (height != slide || monitor.gameObject.activeSelf != open)
        {
            height = Mathf.MoveTowards(height, slide, Time.deltaTime * 5);
            monitor.gameObject.SetActive(height > 0);
            monitor.localPosition = new Vector3(0, 2.49f - .46f * (1 - height), 1.954f);
        }
        strip.transform.parent.gameObject.SetActive(!open);
        bool desktop = !open && !nav.dash.view.InCab && !nav.rover.driver.Calibrating;
        var banner = copy.transform.parent.gameObject;
        var hints = nav.hint.transform.parent.gameObject;
        if (banner.activeSelf != desktop || hints.activeSelf != desktop)
        {
            banner.SetActive(desktop);
            hints.SetActive(desktop);
            next = 0;
        }
        if (rear.enabled)
        {
            fill.localScale = new Vector3(run.Progress, 1, 1);
            value.text = $"{run.Progress * 100:0}%";
        }
        if (Time.time < next)
        {
            return;
        }
        next = Time.time + .09f;
        string message = run.Message;
        if (!string.IsNullOrEmpty(keys.Prompt))
        {
            message = keys.Prompt;
        }
        if (open)
        {
            guide.color = message.Length > 0 ? amber : mint;
            if (message.Length > 0)
            {
                guide.text = message;
            }
            else if (run.PageNow == Page.Review)
            {
                guide.text = keys.Accept + "    UNLOAD        " + keys.Leave + "    BACK";
            }
            else if (rear.enabled)
            {
                guide.text = "PARK BRAKE SET    /    AUTOMATIC TRANSFER";
            }
            else if (run.PageNow == Page.Offers || run.PageNow == Page.Shop || run.PageNow == Page.Route)
            {
                guide.text = keys.Hint;
            }
            else
            {
                guide.text = keys.OK + "   CONFIRM        " + keys.Leave + "   BACK";
            }
            return;
        }
        var job = run.job;
        string status = "EMPTY    /    PARK AT A DEPOT";
        if (job.loaded)
        {
            nav.guide.Refresh(desktop);
            status = CargoStatus(job, nav.rover.Health);
        }
        else if (run.Dock >= 0)
        {
            status = nav.rover.Speed < .55f ? keys.Accept + "   DISPATCH" : "STOP AT THE DEPOT";
        }
        if (desktop)
        {
            bool idle = job.loaded && nav.rover.Speed < .55f && nav.guide.Cabin.Length == 0;
            nav.hint.text = idle && Time.time % 12 > 8
                ? keys.Tools + "    F1   HELP"
                : keys.RoadHint + "   " + keys.PauseHint;
            nav.guide.meters.transform.parent.gameObject.SetActive(job.loaded);
        }

        string text = message.Length > 0 ? message : status;
        Color color = message.Length > 0 ? amber : mint;
        bool guidance = job.loaded && nav.guide.Cabin.Length > 0 && keys.Prompt.Length == 0;
        bool empty = nav.rover.Charge <= 0 && !run.CanUnload;
        if (empty)
        {
            text = "BATTERY EMPTY    /    STOP + " + keys.OK;
        }
        if (desktop)
        {
            copy.text = text;
            copy.color = color;
        }
        strip.text = guidance && !empty ? nav.guide.Cabin : text;
        strip.color = guidance ? nav.guide.stripe.color : color;
    }
}
