using UnityEngine;
using UnityEngine.UI;

// Turns a ring-shaped UI Image into an arc you can place by angle.
// Angles are in degrees: 0 = top, increasing clockwise.
[RequireComponent(typeof(Image))]
public class RingArc : MonoBehaviour
{
    Image img;

    void Awake() => Setup();

    void Setup()
    {
        if (img) return;
        img = GetComponent<Image>();
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Top;
        img.fillClockwise = true;
        img.raycastTarget = false;
    }

    // Arc that starts at startDeg and runs clockwise for widthDeg.
    public void Set(float startDeg, float widthDeg)
    {
        Setup();
        img.fillAmount = Mathf.Clamp01(widthDeg / 360f);
        transform.localEulerAngles = new Vector3(0f, 0f, -startDeg);
    }

    // Arc centered on centerDeg.
    public void SetCentered(float centerDeg, float widthDeg) => Set(centerDeg - widthDeg / 2f, widthDeg);

    public void SetColor(Color c)
    {
        Setup();
        img.color = c;
    }
}
