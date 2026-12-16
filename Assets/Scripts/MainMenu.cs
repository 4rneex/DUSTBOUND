using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public Options options;
    public Canvas screen;
    public RectTransform art, title, highlight;
    public GameObject shade, warning;
    public Text heading, hint, status, detail;
    public Text[] labels, values;
    public AudioSource click;
    public AudioClip move, accept;
    public Color ink, paper, amber;

    enum Panel { Home, Settings, Exit }
    Panel page;
    Dispatch run;
    DriveView view;
    CabKeys keys;
    int index, count;
    bool started, editing;
    bool inHeadset;
    int sceneMask;
    string notice, controls, vest;
    float breath;
    bool Visible => screen.gameObject.activeSelf;

    void Awake()
    {
        click.ignoreListenerPause = true;
        options.music.ignoreListenerPause = true;
    }

    public void Open(Dispatch dispatch)
    {
        run = dispatch;
        view = run.nav.dash.view;
        sceneMask = view.lens.cullingMask;
        keys = run.keys;
        run.nav.dash.motion.enabled = false;
        run.nav.rover.driver.Parked = true;
        Time.timeScale = 0;
        AudioListener.pause = true;
        screen.gameObject.SetActive(true);
        options.music.volume = 0;
        options.music.Play();
        inHeadset = view.InVR;
        PlaceScreen();
        Home();
    }

    void Resume()
    {
        started = true;
        view.lens.cullingMask = sceneMask;
        screen.gameObject.SetActive(false);
        Time.timeScale = 1;
        AudioListener.pause = false;
        run.nav.dash.motion.enabled = true;
        run.nav.rover.driver.Parked = run.PageNow != Page.Driving;
        click.PlayOneShot(accept, .5f);
    }

    void LateUpdate()
    {
        if (!Visible)
        {
            if (options.music.isPlaying)
            {
                options.music.volume = Mathf.MoveTowards(options.music.volume, 0, Time.unscaledDeltaTime);
                if (options.music.volume == 0)
                {
                    options.music.Stop();
                }
            }
            return;
        }
        options.music.volume = Mathf.MoveTowards(options.music.volume, options.MusicLevel, 2 * Time.unscaledDeltaTime);
        if (inHeadset != view.InVR)
        {
            inHeadset = view.InVR;
            PlaceScreen();
            Draw();
        }
        if (!inHeadset)
        {
            breath += Time.unscaledDeltaTime * .15f;
            art.localScale = Vector3.one * (1.012f - Mathf.Cos(breath) * .012f);
        }
        if (notice != view.Notice || controls != keys.Hint || vest != run.nav.rover.vest.Menu)
        {
            Draw();
        }
    }

    void PlaceScreen()
    {
        view.lens.cullingMask = inHeadset ? sceneMask : 0;
        var rect = (RectTransform)screen.transform;
        if (inHeadset)
        {
            screen.pixelPerfect = false;
            screen.renderMode = RenderMode.WorldSpace;
            rect.pivot = Vector2.one * .5f;
            screen.worldCamera = view.lens;
            rect.sizeDelta = new Vector2(1920, 1080);
            rect.localScale = Vector3.one * .00035f;
            rect.SetPositionAndRotation(run.transform.TransformPoint(0, 2.43f, 1.86f), run.transform.rotation);
        }
        else
        {
            rect.localRotation = Quaternion.identity;
            screen.renderMode = RenderMode.ScreenSpaceOverlay;
            screen.sortingOrder = 20;
            screen.pixelPerfect = true;
        }
    }

    public bool Handle()
    {
        var keyboard = Keyboard.current;
        bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        bool toggle = escape || keys.Pause;
        if (!Visible)
        {
            if (!toggle || keys.Binding || run.nav.rover.driver.Calibrating)
            {
                return false;
            }
            var dash = run.nav.dash;
            if (dash.help.activeSelf || dash.rig.activeSelf)
            {
                dash.help.SetActive(false);
                dash.rig.SetActive(false);
                return true;
            }
            Open(run);
            return true;
        }
        if (view.Connecting || !Application.isFocused)
        {
            return true;
        }
        if (toggle || keys.Back)
        {
            if (editing)
            {
                editing = false;
                Draw();
            }
            else if (page != Panel.Home)
            {
                Home();
            }
            else if (started)
            {
                Resume();
            }
            return true;
        }

        int step = 0;
        if (keys.Next)
        {
            step++;
        }
        if (keys.Previous)
        {
            step--;
        }
        if (step != 0)
        {
            if (editing)
            {
                options.Adjust(index, step);
            }
            else
            {
                index = (index + step + count) % count;
            }
            click.PlayOneShot(move, .4f);
            Draw();
        }

        var mouse = Mouse.current;
        if (!inHeadset && mouse != null)
        {
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            if (pressed || mouse.delta.ReadValue().sqrMagnitude > 1)
            {
                Point(mouse.position.ReadValue(), pressed);
                if (pressed)
                {
                    return true;
                }
            }
        }
        if (keys.Confirm)
        {
            Pick();
        }
        return true;
    }

    void Point(Vector2 point, bool pressed)
    {
        for (int i = 0; i < count; i++)
        {
            var row = (RectTransform)labels[i].transform.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(row, point, null, out var local);
            if (!row.rect.Contains(local))
            {
                continue;
            }
            if (index != i)
            {
                editing = false;
                index = i;
                click.PlayOneShot(move, .32f);
                Draw();
            }
            if (pressed && page == Panel.Settings && i < count - 1)
            {
                options.Adjust(i, local.x < 435 ? -1 : 1);
                click.PlayOneShot(move, .4f);
                Draw();
            }
            else if (pressed)
            {
                Pick();
            }
            return;
        }
    }

    void Home()
    {
        if (page == Panel.Settings)
        {
            PlayerPrefs.Save();
        }
        page = Panel.Home;
        editing = false;
        index = 0;
        Draw();
    }

    void Pick()
    {
        if (page == Panel.Home && index == 0)
        {
            Resume();
            return;
        }
        click.PlayOneShot(accept, .37f);
        if (page == Panel.Settings)
        {
            if (index == count - 1)
            {
                Home();
                return;
            }
            editing = !editing;
        }
        else if (page == Panel.Exit)
        {
            if (index == 1)
            {
                Application.Quit();
                return;
            }
            Home();
            return;
        }
        else if (index == 2)
        {
            view.SwitchVR();
        }
        else
        {
            page = index == 1 ? Panel.Settings : Panel.Exit;
            index = 0;
        }
        Draw();
    }

    void Draw()
    {
        bool settings = page == Panel.Settings;
        bool quit = page == Panel.Exit;
        count = 4;
        heading.text = "";
        title.gameObject.SetActive(!settings && !quit);
        warning.SetActive(quit);
        shade.SetActive(settings);
        if (settings)
        {
            count = options.names.Length + 1;
            heading.text = "SETTINGS";
            for (int i = 0; i < count - 1; i++)
            {
                labels[i].text = options.names[i];
                values[i].text = options.Value(i);
            }
            labels[count - 1].text = "Back";
        }
        else if (quit)
        {
            count = 2;
            heading.text = "END SHIFT?";
            labels[0].text = "Cancel";
            labels[1].text = "Exit to desktop";
        }
        else
        {
            labels[0].text = started || run.job.loaded ? "Resume" : "Start shift";
            labels[1].text = "Settings";
            labels[2].text = view.InVR ? "Leave VR" : "Enter VR";
            labels[3].text = "Exit";
        }
        for (int i = 0; i < labels.Length; i++)
        {
            var row = (RectTransform)labels[i].transform.parent;
            row.gameObject.SetActive(i < count);
            row.anchoredPosition = new Vector2(108, -RowTop(i));
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, settings ? 630 : 455);
            values[i].transform.parent.gameObject.SetActive(settings && i < count - 1);
            labels[i].color = i == index ? ink : paper;
            values[i].color = labels[i].color;
        }
        highlight.anchoredPosition = new Vector2(108, -RowTop(index));
        highlight.sizeDelta = new Vector2(settings ? 630 : 455, 68);
        highlight.GetComponent<RawImage>().color = editing ? paper : amber;
        var job = run.job;
        status.text = Waybill.Places[job.home].ToUpperInvariant();
        if (job.loaded)
        {
            status.text += "   /   " + Waybill.Places[job.target].ToUpperInvariant();
        }
        detail.text = $"{job.trips:00}  DELIVERIES      /      {job.credits:N0}  CR";
        if (settings && index == 2 && !options.radio.Available)
        {
            detail.text = "RADIO   /   NO VOICE PACK";
        }
        vest = run.nav.rover.vest.Menu;
        controls = keys.Hint;
        notice = view.Notice;
        hint.text = keys.Hint;
        if (editing)
        {
            hint.text = keys.Hint.Replace("SELECT", "ADJUST").Replace("OK", "DONE");
        }
        if (page == Panel.Home && !started)
        {
            hint.text = keys.Hint.Split(new[] { "OK" }, System.StringSplitOptions.None)[0] + "OK";
        }
        if (page == Panel.Home && vest.Length > 0)
        {
            if (run.nav.rover.vest.Message.Length > 0)
            {
                detail.text = vest;
            }
            else
            {
                hint.text += "     /     " + vest;
            }
        }
        if (notice.Length > 0)
        {
            hint.text = notice;
        }
    }

    int RowTop(int i)
    {
        if (page == Panel.Settings)
        {
            return 230 + i * 75;
        }
        return 446 + i * 79;
    }

    void OnDestroy()
    {
        AudioListener.pause = false;
        Time.timeScale = 1;
    }
}