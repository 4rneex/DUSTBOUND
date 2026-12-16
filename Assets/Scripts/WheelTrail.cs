using UnityEngine;
using UnityEngine.Rendering;

public class WheelTrail : MonoBehaviour
{
    public Rover rover;
    public ParticleSystem dust;
    public Vector3[] towns;
    public float townRadius = 123;
    public float spacing = .17f;
    public float spray = 1;

    public struct Vertex
    {
        public Vector3 position;
        public Vector3 normal;
        public Vector4 tangent;
        public Vector4 uv;
    }

    struct Track
    {
        public Vector3 center;
        public Vector3 left;
        public Vector3 right;
        public Vector3 normal;
        public Vector3 side;
        public float phase;
        public float pressure;
        public float smear;
    }

    static readonly float[] offsets = { -.39f, -.313f, -.269f, 0, .269f, .313f, .39f };
    static readonly float[] ridges = { .005f, .019f, .009f, .005f, .009f, .019f, .005f };
    public const int Stride = 14;

    Mesh mesh;
    Track[] tracks;
    float[] grains;
    Vertex[] buffer;
    int cursor;
    int resets;
    Vector3 lastPosition;

    public static void Layout(Mesh target, int count)
    {
        target.SetVertexBufferParams(count,
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4));
    }

    void Awake()
    {
        mesh = GetComponent<MeshFilter>().mesh;
        mesh.MarkDynamic();
        if (mesh.vertexBufferCount != 1 || mesh.GetVertexBufferStride(0) != 56)
        {
            Layout(mesh, mesh.vertexCount);
        }
        tracks = new Track[rover.wheels.Length];
        grains = new float[tracks.Length];
        buffer = new Vertex[mesh.vertexCount];
        Clear();
        GetComponent<MeshRenderer>().enabled = true;
    }

    void Clear()
    {
        resets = rover.Resets;
        lastPosition = rover.transform.position;
        dust.Clear();
        cursor = 0;
        System.Array.Clear(tracks, 0, tracks.Length);
        System.Array.Clear(grains, 0, grains.Length);
        System.Array.Clear(buffer, 0, buffer.Length);
        mesh.SetVertexBufferData(buffer, 0, 0, buffer.Length);
        mesh.bounds = new Bounds(lastPosition, Vector3.one * 360);
    }

    void OnDestroy()
    {
        if (mesh != null)
        {
            Destroy(mesh);
        }
    }

    public bool Paved(Vector3 position)
    {
        foreach (var town in towns)
        {
            Vector3 delta = position - town;
            delta.y = 0;
            if (delta.sqrMagnitude < townRadius * townRadius)
            {
                return true;
            }
        }
        return false;
    }

    void LateUpdate()
    {
        var position = rover.transform.position;
        if (resets != rover.Resets || (position - lastPosition).sqrMagnitude > 16)
        {
            Clear();
        }
        lastPosition = position;
        if (Time.deltaTime <= 0)
        {
            return;
        }

        int start = cursor;
        bool ground = rover.Contacts > 0;
        for (int i = 0; i < tracks.Length; i++)
        {
            var wheel = rover.wheels[i];
            bool rolling = ground && wheel.Grounded && wheel.OnSoil && !Paved(wheel.transform.position);
            if (!rolling || !Touch(wheel, i))
            {
                tracks[i] = default;
                grains[i] = 0;
            }
        }
        if (cursor < start)
        {
            mesh.SetVertexBufferData(buffer, start, start, buffer.Length - start);
            start = 0;
        }
        if (cursor > start)
        {
            mesh.SetVertexBufferData(buffer, start, start, cursor - start);
        }
        if ((mesh.bounds.center - position).sqrMagnitude > 1600)
        {
            mesh.bounds = new Bounds(position, Vector3.one * 360);
        }
    }

    bool Soil(Vector3 origin, Vector3 down, float distance, out RaycastHit hit)
    {
        if (!Physics.Raycast(origin, down, out hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        return hit.collider is TerrainCollider;
    }

    bool Touch(Wheel wheel, int i)
    {
        var up = rover.transform.up;
        Vector3 hub = wheel.transform.position;
        if (!Soil(hub + up * .3f, -up, wheel.radius + .67f, out var contact))
        {
            return false;
        }
        Vector3 side = Vector3.ProjectOnPlane(wheel.transform.right, contact.normal).normalized;
        Vector3 forward = Vector3.Cross(side, contact.normal);
        var previous = tracks[i];
        var delta = contact.point - previous.center;
        float distance = delta.magnitude;
        bool linked = previous.pressure > 0 && distance < 1;
        if (linked && distance < spacing)
        {
            Spray(wheel, i, contact, forward, side);
            return true;
        }

        var start = contact.point + contact.normal * .38f;
        if (!Soil(start - side * .39f, -contact.normal, .76f, out var left))
        {
            return false;
        }
        if (!Soil(start + side * .39f, -contact.normal, .76f, out var right))
        {
            return false;
        }

        var track = new Track();
        track.center = contact.point;
        track.left = left.point;
        track.right = right.point;
        track.normal = contact.normal;
        track.side = side;
        track.pressure = .46f + .54f * Mathf.Clamp01(wheel.Travel / .11f);
        track.smear = Mathf.InverseLerp(.16f, .8f, wheel.Slip);
        float repeat = 2 * Mathf.PI * wheel.radius / 7;
        track.phase = wheel.transform.localPosition.z / repeat;
        if (linked)
        {
            float travel = Vector3.Dot(delta, forward);
            track.phase = previous.phase + travel / repeat;
            Write(previous, cursor);
            Write(track, cursor + 7);
            cursor = (cursor + Stride) % buffer.Length;
        }
        tracks[i] = track;
        Spray(wheel, i, contact, forward, side);
        return true;
    }

    void Write(Track row, int slot)
    {
        for (int k = 0; k < offsets.Length; k++)
        {
            float width = offsets[k] / .39f;
            Vector3 edge = row.left;
            if (width > 0)
            {
                edge = row.right;
            }
            Vector3 point = Vector3.Lerp(row.center, edge, Mathf.Abs(width));
            point += row.normal * ridges[k];
            ref Vertex v = ref buffer[slot + k];
            v.position = point;
            v.normal = row.normal;
            v.tangent = new Vector4(row.side.x, row.side.y, row.side.z, 1);
            v.uv = new Vector4(.5f + width * .5f, row.phase, row.pressure, row.smear);
        }
    }

    void Spray(Wheel wheel, int i, RaycastHit hit, Vector3 forward, Vector3 side)
    {
        var velocity = rover.body.GetPointVelocity(hit.point);
        float speed = Vector3.Dot(velocity, forward);
        float drift = Vector3.Dot(velocity, side);
        float slip = wheel.Slip * Mathf.Max(1.6f, Mathf.Abs(speed));
        float activity = Mathf.Abs(speed) + 1.7f * slip;
        if (activity < .16f)
        {
            return;
        }
        float strength = Mathf.Clamp01(activity / 15);
        grains[i] += Mathf.Min(170, activity * 12) * spray * Time.deltaTime;
        int count = Mathf.Min(10, (int)grains[i]);
        grains[i] -= Mathf.Floor(grains[i]);
        if (count < 1)
        {
            return;
        }

        if (speed < 0 || (speed < .08f && rover.driver.Reverse))
        {
            forward = -forward;
        }
        float gravity = Mathf.Max(.4f, -Vector3.Dot(Physics.gravity, hit.normal));
        for (int j = 0; j < count; j++)
        {
            float lift = (.34f + .71f * strength) * Random.Range(.41f, 1f);
            float across = Random.Range(-.27f, .27f);
            float throwSpeed = Random.Range(.16f, .56f) + Mathf.Min(1.3f, slip * .27f);
            float scatter = .34f * drift + across * Random.Range(.6f, 2.8f);
            float life = (lift + Mathf.Sqrt(lift * lift + .094f * gravity)) / gravity;
            var p = new ParticleSystem.EmitParams();
            p.position = hit.point + side * across - forward * .27f + hit.normal * .047f;
            p.velocity = hit.normal * lift - forward * throwSpeed + side * scatter;
            p.startSize = (.07f + .13f * strength) * Random.Range(.37f, 1.42f);
            p.startLifetime = Mathf.Min(life, 1.53f);
            p.rotation = Random.Range(0, 360f);
            dust.Emit(p, 1);
        }
    }
}

