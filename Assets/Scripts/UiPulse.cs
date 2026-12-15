using UnityEngine;
using TMPro;

// "tap to play" 처럼 천천히 숨쉬듯 깜빡이는 글자
public class UiPulse : MonoBehaviour
{
    public float speed = 2.2f;
    public float min = 0.35f, max = 0.95f;
    TMP_Text t;

    void Awake() { t = GetComponent<TMP_Text>(); }
    void Update() { if (t != null) t.alpha = Mathf.Lerp(min, max, (Mathf.Sin(Time.unscaledTime * speed) + 1f) * 0.5f); }
}
