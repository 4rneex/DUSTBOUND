using UnityEngine;
using UnityEngine.UI;

public class PadGuide : MonoBehaviour
{
    public Dispatch run;
    public Text title, prompt, meters;
    public RawImage stripe;
    public MeshRenderer border;
    public string Cabin { get; private set; }
    public Color amber, mint;

    MaterialPropertyBlock glow;
    Transform currentDock;
    bool ready;

    void Awake()
    {
        glow = new MaterialPropertyBlock();
    }

    void LateUpdate()
    {
        var nav = run.nav;
        var job = run.job;
        bool driving = run.PageNow == Page.Driving && job.loaded;
        if (!driving)
        {
            border.enabled = false;
            prompt.transform.parent.gameObject.SetActive(false);
            return;
        }

        var dock = nav.docks[job.target];
        bool near = (transform.position - dock.position).sqrMagnitude < 265 * 265;
        bool visible = near && Time.timeScale > 0 && !nav.dash.help.activeSelf;
        visible = visible && !nav.rover.driver.Calibrating && !run.keys.Binding;
        if (border.enabled != visible)
        {
            border.enabled = visible;
        }
        if (!visible)
        {
            return;
        }
        if (currentDock != dock)
        {
            currentDock = dock;
            border.transform.SetPositionAndRotation(dock.position, dock.rotation);
        }
        bool parked = run.CanUnload;
        if (ready != parked)
        {
            ready = parked;
            glow.SetFloat("_Ready", ready ? 1 : 0);
            border.SetPropertyBlock(glow);
        }
    }

    public void Refresh(bool desktop)
    {
        var nav = run.nav;
        var job = run.job;
        var driver = nav.rover.driver;
        string target = Waybill.Ports[job.target];
        string key = run.keys.Gear;
        string instruction = "";
        var pad = nav.docks[job.target];
        float range = Vector3.Distance(transform.position, pad.position);
        bool wrongPad = run.Dock >= 0 && run.Dock != job.target;
        bool offRoute = run.Dock < 0 && range >= 120 && (nav.OffRoute || nav.WrongWay);
        stripe.color = wrongPad || offRoute ? amber : mint;

        if (run.Dock == job.target)
        {
            instruction = run.CanUnload ? run.keys.Accept + "    CHECK IN" : "STOP TO UNLOAD";
        }
        else if (wrongPad)
        {
            instruction = "FOLLOW ROUTE ARROWS";
            var exit = nav.docks[run.Dock].forward;
            if (Vector3.Dot(exit, transform.forward) < 0)
            {
                instruction = driver.Reverse ? "BACK OFF THE PAD" : key + "    REVERSE OFF PAD";
            }
        }
        else if (range < 120)
        {
            Vector3 offset = transform.InverseTransformPoint(pad.position);
            instruction = nav.Guidance(job);
            if (range > 24)
            {
                if (offset.z < -range * .55f)
                {
                    instruction = "PAD BEHIND YOU";
                }
                else if (Mathf.Abs(offset.x) > range * .55f)
                {
                    instruction = offset.x < 0 ? "PAD TO YOUR LEFT" : "PAD TO YOUR RIGHT";
                }
            }
        }
        else if (offRoute)
        {
            instruction = nav.OffRoute ? "REJOIN THE ROUTE" : "TURN AROUND";
            if (driver.Reverse && nav.WrongWay)
            {
                instruction = "STOP    /    " + key + "    FOR DRIVE";
            }
        }
        Cabin = instruction;
        if (wrongPad)
        {
            Cabin = Waybill.Ports[run.Dock] + " > " + target + "   /   " + instruction;
        }
        if (!desktop)
        {
            return;
        }
        meters.text = range < 1000 ? $"{range:0} M" : $"{range / 1000:0.00} KM";
        if (wrongPad)
        {
            title.text = $"AT {Waybill.Ports[run.Dock]}    /    DELIVER TO {target}";
        }
        else
        {
            title.text = (offRoute ? "ROUTE    /    " : "TRANSFER    /    ") + target;
        }
        prompt.text = instruction;
        prompt.transform.parent.gameObject.SetActive(instruction.Length > 0);
    }
}
