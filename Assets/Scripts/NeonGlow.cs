using UnityEngine;
using UnityEngine.UI;

// 버튼 테두리 (실행할 때 만들어짐). outline = 얇은 선 (Rider 풍), 아니면 네온 글로우
public class NeonGlow : MonoBehaviour
{
    public Color color = Color.white;
    public bool outline = true;
    Image glow;

    void Awake() { glow = outline ? NeonArt.AddOutline((RectTransform)transform, color) : NeonArt.AddFrame((RectTransform)transform, color); }

    public void SetColor(Color c) { color = c; if (glow != null) glow.color = c; }
}
