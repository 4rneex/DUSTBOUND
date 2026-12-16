using UnityEngine;
using UnityEngine.UI;

public class Navigator : MonoBehaviour
{
    public Rover rover;
    public Gauges gauges;
    public Transform[] docks;
    public Texture2D[] paths;
    public Vector4[] sectors;
    public Material screen;
    public RawImage panel;
    public Text hint;
    public Dash dash;
    public PadGuide guide;
    public Texture2D flow;

    [System.Serializable]
    public struct Route
    {
        public Vector2[] steps;
    }

    public Route[] routes;
    public bool OffRoute { get; private set; }
    public bool WrongWay { get; private set; }

    public float[] distance;
    public float[] grade;
    public bool overview;
    public int Index { get; private set; }

    Material desktop;
    Vector4 label, next;
    int lane, direction;
    float refresh;

    void Awake()
    {
        desktop = new Material(panel.material);
        panel.material = desktop;
    }

    public void SelectRoute(int origin, int target, int tier)
    {
        Index = (origin * 6 + target) * 3 + tier;
        int a = Mathf.Min(origin, target);
        int b = Mathf.Max(origin, target);
        int pair = a * (11 - a) / 2 + b - a - 1;
        int cell = origin * 5 + target;
        if (target > origin)
        {
            cell--;
        }
        cell = cell * 3 + tier;
        label = new Vector4(tier, cell % 6, cell / 6, 0);
        lane = pair * 3 + tier;
        direction = origin < target ? 1 : -1;
        refresh = 0;
        var dock = docks[target];
        gauges.destination = dock.position;
        SetMap(screen, pair, dock);
        SetMap(desktop, pair, dock);
    }

    void SetMap(Material map, int pair, Transform dock)
    {
        Vector3 end = dock.position;
        map.SetTexture("_Flow", flow);
        map.SetTexture("_Routes", paths[pair]);
        map.SetVector("_Sector", sectors[pair]);
        map.SetVector("_Port", new Vector4(end.x, end.z, dock.forward.x, dock.forward.z));
    }

    public int FindPad()
    {
        Vector3 position = transform.position;
        for (int i = 0; i < docks.Length; i++)
        {
            var dock = docks[i];
            Vector3 local = dock.InverseTransformPoint(position);
            bool centered = Mathf.Abs(local.x) < 1.65f && Mathf.Abs(local.z) < 4.1f;
            if (!centered || Mathf.Abs(local.y) >= 1.2f)
            {
                continue;
            }
            if (Mathf.Abs(Vector3.Dot(transform.forward, dock.forward)) > .86f)
            {
                return i;
            }
        }
        return -1;
    }

    public string Guidance(Waybill job)
    {
        var pad = docks[job.target];
        Vector3 local = pad.InverseTransformPoint(transform.position);
        if (local.magnitude > 24)
        {
            return "STOP ON PAD  " + Waybill.Ports[job.target];
        }
        float facing = Vector3.Dot(transform.forward, pad.forward);
        if (Mathf.Abs(facing) <= .86f)
        {
            return "ALIGN WITH THE RAILS";
        }
        if (Mathf.Abs(local.x) >= 1.65f)
        {
            string side = local.x * facing > 0 ? "LEFT" : "RIGHT";
            return $"PAD {side}   {Mathf.Abs(local.x):0.0} M";
        }
        if (Mathf.Abs(local.z) >= 4.1f)
        {
            string move = local.z * facing > 0 ? "REVERSE" : "FORWARD";
            return $"{move}   {Mathf.Abs(local.z):0.0} M";
        }
        return "STOP ON THE PAD";
    }

    void FollowRoute(Vector3 pos, Vector3 forward)
    {
        var steps = routes[lane].steps;
        var point = new Vector2(pos.x, pos.z);
        int nearest = 0;
        float best = float.MaxValue;
        for (int i = 0; i < steps.Length; i++)
        {
            float gap = (steps[i] - point).sqrMagnitude;
            if (gap < best)
            {
                best = gap;
                nearest = i;
            }
        }
        int ahead = Mathf.Clamp(nearest + 6 * direction, 0, steps.Length - 1);
        Vector2 delta = steps[ahead] - point;
        Vector2 heading = new Vector2(forward.x, forward.z);
        OffRoute = best > 60 * 60;
        WrongWay = Vector2.Dot(heading, delta.normalized) < -.45f;
        next = new Vector4(steps[ahead].x, steps[ahead].y, (lane + 1) * direction, 0);
        refresh = Time.time + .12f;
    }

    void LateUpdate()
    {
        bool show = !dash.AtDesk && !dash.view.InCab && !dash.help.activeSelf && !rover.driver.Calibrating;
        panel.gameObject.SetActive(show);
        Vector3 pos = transform.position;
        Vector3 forward = transform.forward;
        Vector4 pose = new Vector4(pos.x, pos.z, forward.x, forward.z);
        if (rover.freight == null)
        {
            next = Vector4.zero;
            WrongWay = OffRoute = false;
        }
        else
        {
            if (Time.time >= refresh)
            {
                FollowRoute(pos, forward);
            }
            next.w = OffRoute ? 2 : 0;
            if (guide.run.CanUnload)
            {
                next.w = 1;
            }
        }
        label.w = overview ? 1 : 0;
        Draw(screen, pose);
        if (show)
        {
            Draw(desktop, pose);
        }
    }

    void Draw(Material map, Vector4 pose)
    {
        map.SetVector("_Next", next);
        map.SetVector("_Pose", pose);
        map.SetVector("_Choice", label);
    }

    void OnDestroy()
    {
        Destroy(desktop);
    }
}
