using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class Options : MonoBehaviour
{
    public RideAudio ride;
    public AudioSource music;
    public Radio radio;
    public DriveView view;
    public string[] names = { "Master volume", "Vehicle", "Radio", "Menu music", "Graphics", "Display", "Mouse look" };

    readonly string[] presets = { "Performance", "Balanced", "High" };
    readonly int[] max = { 10, 10, 10, 10, 2, 1, 10 };
    readonly int[] values = { 8, 9, 9, 6, 1, 0, 4 };
    UniversalRenderPipelineAsset pipeline;
    float baseScale, baseDistance;
    int baseSamples, baseCascades;
    float baseDetail;
    Terrain ground;
    bool atDesk;

    void Awake()
    {
        baseDetail = QualitySettings.lodBias;
        ground = Terrain.activeTerrain;
        pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline)
        {
            baseDistance = pipeline.shadowDistance;
            baseScale = pipeline.renderScale;
            baseSamples = pipeline.msaaSampleCount;
            baseCascades = pipeline.shadowCascadeCount;
        }
        if (SystemInfo.graphicsMemorySize >= 6000)
        {
            values[4] = 2;
        }
        else if (SystemInfo.graphicsMemorySize <= 4096)
        {
            values[4] = 0;
        }
        if (Screen.fullScreen)
        {
            values[5] = 1;
        }
        for (int i = 0; i < names.Length; i++)
        {
            values[i] = Mathf.Clamp(PlayerPrefs.GetInt("Shift." + names[i], values[i]), 0, max[i]);
            Apply(i);
        }
    }

    public string Value(int row)
    {
        int n = values[row];
        switch (row)
        {
            case 4:
                return presets[n];
            case 5:
                return n == 1 ? "Fullscreen" : "Window";
            case 6:
                return (n + 1).ToString();
            default:
                return n * 10 + "%";
        }
    }

    public void Adjust(int row, int step)
    {
        int n = values[row] + step;
        if (row == 5 || row == 4)
        {
            n = (n + max[row] + 1) % (max[row] + 1);
        }
        values[row] = Mathf.Clamp(n, 0, max[row]);
        Apply(row);
        PlayerPrefs.SetInt("Shift." + names[row], values[row]);
    }

    public float MusicLevel => values[3] * .08f;

    void Apply(int row)
    {
        float amount = values[row] * .1f;
        switch (row)
        {
            case 0:
                AudioListener.volume = amount;
                break;
            case 1:
                ride.volume = amount;
                break;
            case 2:
                radio.speaker.volume = amount;
                break;
            case 3:
                music.volume = MusicLevel;
                break;
            case 4:
                GraphicsPreset(values[4]);
                break;
            case 5:
                bool full = values[row] == 1;
                if (!Application.isEditor && Screen.fullScreen != full)
                {
                    Screen.fullScreenMode = full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                }
                break;
            case 6:
                view.sensitivity = .05f + values[row] * .02f;
                break;
        }
    }

    void LateUpdate()
    {
        if (atDesk != (view.AtDesk && !view.InVR))
        {
            SetDetail(values[4]);
        }
    }

    void SetDetail(int level)
    {
        atDesk = view.AtDesk && !view.InVR;
        float detail = .8f + level * .25f;
        QualitySettings.lodBias = atDesk ? detail * .5f : detail;
    }

    void GraphicsPreset(int level)
    {
        SetDetail(level);
        if (ground)
        {
            ground.detailObjectDistance = 56 + level * 22;
            ground.detailObjectDensity = .55f + level * .225f;
            ground.heightmapPixelError = level == 0 ? 4.5f : 4 - level;
        }
        if (pipeline)
        {
            pipeline.shadowDistance = baseDistance * (.44f + level * .28f);
            pipeline.shadowCascadeCount = Mathf.Min(2 + level, baseCascades);
            pipeline.renderScale = baseScale * (.8f + level * .1f);
            pipeline.msaaSampleCount = level == 2 ? baseSamples : 2;
        }
    }

    void OnDestroy()
    {
        QualitySettings.lodBias = baseDetail;
        if (pipeline)
        {
            pipeline.shadowDistance = baseDistance;
            pipeline.shadowCascadeCount = baseCascades;
            pipeline.renderScale = baseScale;
            pipeline.msaaSampleCount = baseSamples;
        }
    }
}