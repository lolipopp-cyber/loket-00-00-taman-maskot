using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Slow glow under the pointer and a small dip on a press.</summary>
public class WhisperButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    static readonly Color Glow = new Color(0.86f, 0.16f, 0.10f), Rust = new Color(0.42f, 0.17f, 0.09f, 0.9f);

    public Text label;
    public Image line, back;
    public Color normal;

    bool over, down;
    float heat, press;

    public void OnPointerEnter(PointerEventData e) => over = true;
    public void OnPointerExit(PointerEventData e) => over = down = false;
    public void OnPointerDown(PointerEventData e) => down = true;
    public void OnPointerUp(PointerEventData e) => down = false;

    void OnDisable()
    {
        over = down = false;
        heat = press = 0f;
        Apply();
    }

    void Update()
    {
        heat = Mathf.MoveTowards(heat, over || down ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        press = Mathf.MoveTowards(press, down ? 1f : 0f, Time.unscaledDeltaTime * 10f);
        Apply();
    }

    void Apply()
    {
        float t = Mathf.SmoothStep(0f, 1f, heat);
        label.color = Color.Lerp(normal, Glow, t);
        line.color = Color.Lerp(Rust, Glow, t);
        line.rectTransform.localScale = new Vector3(Mathf.Lerp(1f, 1.35f, t), 1f, 1f);
        back.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.6f, 0.85f, t));
        transform.localScale = Vector3.one * (1f - 0.04f * press);
    }
}
