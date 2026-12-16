using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public class VestLink
{
    const string Address = "ws://127.0.0.1:15881/v2/feedbacks?app_id=dustbound&app_name=Dustbound";
    ClientWebSocket socket;
    Task listener;
    Task sending;
    float retry;
    volatile bool paired;

    public bool Ready => socket != null && socket.State == WebSocketState.Open;

    public string Status
    {
        get
        {
            if (!Ready)
            {
                return "NO PLAYER";
            }
            return paired ? "VEST" : "PLAYER";
        }
    }

    public void Poll(float now)
    {
        if (now < retry || listener != null && !listener.IsCompleted)
        {
            return;
        }
        retry = now + 4f;
        socket?.Dispose();
        var client = new ClientWebSocket();
        client.Options.Proxy = null;
        socket = client;
        listener = Task.Run(() => Listen(client));
    }

    async Task Listen(ClientWebSocket client)
    {
        try
        {
            using (var limit = new CancellationTokenSource(2500))
            {
                await client.ConnectAsync(new Uri(Address), limit.Token);
            }
            var buffer = new byte[16384];
            int size = 0;
            while (client.State == WebSocketState.Open)
            {
                var chunk = new ArraySegment<byte>(buffer, size, buffer.Length - size);
                var result = await client.ReceiveAsync(chunk, CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }
                size += result.Count;
                if (result.EndOfMessage)
                {
                    ReadStatus(Encoding.UTF8.GetString(buffer, 0, size));
                    size = 0;
                }
                if (size == buffer.Length)
                {
                    break;
                }
            }
        }
        catch (Exception)
        {
            return;
        }
        finally
        {
            paired = false;
            client.Dispose();
        }
    }

    void ReadStatus(string text)
    {
        int start = text.IndexOf("\"ConnectedPositions\"", StringComparison.Ordinal);
        if (start < 0)
        {
            return;
        }
        int end = text.IndexOf(']', start);
        if (end > start)
        {
            paired = text.IndexOf("\"Vest", start, end - start, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    public void Play(int zones, int strength, int duration)
    {
        if (!Ready || strength <= 0 || zones == 0)
        {
            return;
        }
        if (sending != null && !sending.IsCompleted)
        {
            return;
        }
        var packet = new StringBuilder(480);
        packet.Append("{\"Register\":[],\"Submit\":[");
        int front = zones & 255;
        int back = zones >> 8;
        if (front != 0)
        {
            Frame(packet, "VestFront", front, strength, duration);
        }
        if (back != 0)
        {
            if (front != 0)
            {
                packet.Append(',');
            }
            Frame(packet, "VestBack", back, strength, duration);
        }
        packet.Append("]}");
        var data = Encoding.UTF8.GetBytes(packet.ToString());
        sending = Send(socket, data);
    }

    static void Frame(StringBuilder text, string panel, int mask, int strength, int duration)
    {
        text.Append("{\"type\":\"frame\",\"key\":\"Dustbound").Append(panel);
        text.Append("\",\"Frame\":{\"position\":\"").Append(panel);
        text.Append("\",\"durationMillis\":").Append(duration);
        text.Append(",\"pathPoints\":[],\"dotPoints\":[");
        bool first = true;
        for (int i = 0; i < 8; i++)
        {
            if ((mask & (1 << i)) == 0)
            {
                continue;
            }
            if (!first)
            {
                text.Append(',');
            }
            first = false;
            int index = i;
            if (i >= 4)
            {
                index += 8;
            }
            text.Append("{\"index\":").Append(index);
            text.Append(",\"intensity\":").Append(strength).Append('}');
        }
        text.Append("]}}");
    }

    static async Task Send(ClientWebSocket client, byte[] data)
    {
        try
        {
            var bytes = new ArraySegment<byte>(data);
            await client.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            client.Dispose();
        }
    }

    public void Close()
    {
        socket?.Dispose();
        socket = null;
        retry = 0;
    }
}
