using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

public class Radio : MonoBehaviour
{
    public Dispatch dispatch;
    public AudioSource speaker;
    public int[] lengths;
    public float firstCall = 9;
    public float interval = 46;
    public float minReply = .5f;
    public float maxReply = 2.5f;
    public bool Available => calls.Count > 0;

    readonly List<string[]> calls = new();

    void Awake()
    {
        string folder = Path.Combine(Application.streamingAssetsPath, "Voices");
        for (int i = 0; i < lengths.Length; i++)
        {
            var files = new string[lengths[i]];
            for (int j = 0; j < files.Length; j++)
            {
                files[j] = Path.Combine(folder, $"Air{i + 1:00}{j + 1}.wav");
            }
            if (Array.TrueForAll(files, File.Exists))
            {
                calls.Add(files);
            }
        }
    }

    IEnumerator Start()
    {
        float delay = firstCall;
        while (Available)
        {
            foreach (var call in calls)
            {
                while (delay > 0 || dispatch.PageNow != Page.Driving || speaker.volume == 0 || AudioListener.pause)
                {
                    if (dispatch.PageNow == Page.Driving)
                    {
                        delay -= Time.deltaTime;
                    }
                    yield return null;
                }
                yield return Talk(call);
                delay = interval;
                if (calls.Count < 4)
                {
                    delay = 145;
                }
            }
        }
    }

    IEnumerator Talk(string[] files)
    {
        float ready = Time.time;
        for (int i = 0; i < files.Length; i++)
        {
            string path = new Uri(files[i]).AbsoluteUri;
            using var request = UnityWebRequestMultimedia.GetAudioClip(path, AudioType.WAV);
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"Radio {files[i]}: {request.error}");
                yield break;
            }
            AudioClip line = DownloadHandlerAudioClip.GetContent(request);
            if (!line)
            {
                yield break;
            }
            while (Time.time < ready || AudioListener.pause)
            {
                yield return null;
            }
            if (speaker.volume == 0)
            {
                Destroy(line);
                yield break;
            }
            speaker.clip = line;
            speaker.Play();
            while (speaker.isPlaying || AudioListener.pause)
            {
                if (!AudioListener.pause && speaker.volume == 0)
                {
                    speaker.Stop();
                    break;
                }
                yield return null;
            }
            speaker.clip = null;
            Destroy(line);
            if (speaker.volume == 0)
            {
                yield break;
            }
            if (i + 1 < files.Length)
            {
                ready = Time.time + UnityEngine.Random.Range(minReply, maxReply);
            }
        }
    }
}
