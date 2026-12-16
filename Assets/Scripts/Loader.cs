using UnityEngine;

public class Loader : MonoBehaviour
{
    public Transform gate, lift, bridge;
    public Transform first, second;
    public Transform seatA, seatB;
    public Mesh[] loads;

    int current = -1;
    float progress = -1;

    public void Show(int kind, float amount)
    {
        amount = Mathf.Clamp01(amount);
        if (progress == amount && current == kind)
        {
            return;
        }
        if (kind >= 0 && kind < loads.Length && current != kind)
        {
            first.GetComponent<MeshFilter>().sharedMesh = loads[kind];
            second.GetComponent<MeshFilter>().sharedMesh = loads[kind];
        }

        current = kind;
        progress = amount;
        float slide = Move(0, .07f) - Move(.93f, 1);
        float open = Move(.07f, .20f) - Move(.80f, .93f);
        gate.localPosition = new Vector3(0, 1.31f * open, -.58f * slide);

        float span = Move(.128f, .20f) - Move(.80f, .872f);
        bridge.gameObject.SetActive(span > 0);
        bridge.localPosition = Vector3.down * (1 - span) * 2.85f;

        float up = Move(0, .20f) - Move(.292f, .395f);
        up += Move(.395f, .565f) - Move(.657f, .79f);
        lift.gameObject.SetActive(up > 0);
        lift.localPosition = Vector3.down * (1 - up) * 2.85f;
        Place(first, seatA, 1, 0);
        Place(second, seatB, -1, .365f);
    }

    void Place(Transform cargo, Transform seat, int side, float start)
    {
        float rise = Move(0, .20f);
        float begin = 0;
        if (side < 0)
        {
            begin = .395f;
            rise = Move(begin, .565f);
        }
        cargo.gameObject.SetActive(progress > begin);
        float entry = Move(start + .20f, start + .386f);
        float shift = Move(start + .386f, start + .446f);
        float lockIn = Move(start + .446f, start + .548f);
        float lower = Move(start + .548f, start + .598f);
        seat.localPosition = Vector3.down * (.05255f * lower);
        float x = side * .433f * shift;
        float y = 1.75855f - .05255f * lower - (1 - rise) * 2.85f;
        float z = -1.2f - 3.21f * (1 - entry) - .891f * (entry - lockIn);
        cargo.localPosition = new Vector3(x, y, z);
    }

    float Move(float start, float end)
    {
        float t = Mathf.InverseLerp(start, end, progress);
        return Mathf.SmoothStep(0, 1, t);
    }
}
