using UnityEngine;
using TMPro;

// Shows the hit counter and the EXTEND cue. Placeholder look; restyle freely.
public class ComboUI : MonoBehaviour
{
    [SerializeField] TMP_Text hitsText;
    [SerializeField] TMP_Text cueText;
    [SerializeField] string cueWord = "EXTEND!";
    [SerializeField] float hitsLinger = 1.2f;
    [SerializeField] Color cueColor = new Color32(242, 182, 50, 255);

    float hideHitsAt = -1f;
    bool cueOn;

    void Awake()
    {
        if (hitsText) hitsText.text = "";
        if (cueText) { cueText.text = ""; cueText.color = cueColor; }
    }

    public void ShowHits(int hits, float multiplier)
    {
        if (!hitsText) return;
        hitsText.text = hits >= 2
            ? $"{hits} HITS" + (multiplier > 1.001f ? $"\n<size=60%>x{multiplier:0.##} damage</size>" : "")
            : "";
        hideHitsAt = -1f;
    }

    public void ShowExtend(bool on)
    {
        cueOn = on;
        if (cueText) cueText.text = on ? cueWord : "";
    }

    public void EndCombo() => hideHitsAt = Time.time + hitsLinger;

    void Update()
    {
        if (hideHitsAt > 0f && Time.time >= hideHitsAt)
        {
            if (hitsText) hitsText.text = "";
            hideHitsAt = -1f;
        }
        if (cueText)
        {
            float s = cueOn ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.time * 18f)) : 1f;
            cueText.transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
