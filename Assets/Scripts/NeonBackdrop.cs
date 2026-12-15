using UnityEngine;
using UnityEngine.UI;

// Rider 풍 배경: 어두운 그라데이션 + 산 실루엣 2겹 + 아래로 흐르는 빛 입자
// 화면 전체를 덮는 Background 이미지에 붙임. 게임은 Speed 와 Theme 을 바꿔 속도감과 색 변화를 줌
public class NeonBackdrop : MonoBehaviour
{
    public float baseSpeed = 40f;
    public int particleCount = 26;

    public static float Speed = 40f;   // 입자가 내려오는 속도
    public static int Theme;           // 0 보라, 1 남색, 2 진홍

    // 라운드마다 바뀌는 배경 (어둡고 차분하게): 블루 → 틸 → 인디고 → 퍼플 → 와인 → 딥그린 → 다시 블루
    static readonly Color[] Tops = {
        new Color(0.04f, 0.12f, 0.36f), new Color(0.02f, 0.22f, 0.28f), new Color(0.1f, 0.08f, 0.34f),
        new Color(0.2f, 0.06f, 0.3f), new Color(0.3f, 0.05f, 0.14f), new Color(0.03f, 0.2f, 0.14f) };
    static readonly Color[] Bases = {
        new Color(0.005f, 0.015f, 0.06f), new Color(0f, 0.03f, 0.045f), new Color(0.015f, 0.01f, 0.06f),
        new Color(0.03f, 0.008f, 0.05f), new Color(0.045f, 0.008f, 0.025f), new Color(0f, 0.03f, 0.025f) };

    Image baseImg, gradImg, farImg, nearImg;
    Color top, bottom;
    RectTransform[] parts;
    float[] depth;
    RectTransform self;

    void Awake()
    {
        Speed = baseSpeed; Theme = 0;
        self = (RectTransform)transform;
        baseImg = GetComponent<Image>();
        if (baseImg == null) baseImg = gameObject.AddComponent<Image>();
        baseImg.raycastTarget = false;
        top = Tops[0]; bottom = Bases[0];

        gradImg = Child("Gradient", NeonArt.Gradient, Vector2.zero, Vector2.one, Vector2.zero);

        parts = new RectTransform[particleCount];
        depth = new float[particleCount];
        for (int i = 0; i < particleCount; i++)
        {
            Image p = Child("Particle", NeonArt.Glow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            depth[i] = Random.Range(0.3f, 1f);
            float size = Mathf.Lerp(2f, 5f, depth[i]);
            p.rectTransform.sizeDelta = new Vector2(size, size * Random.Range(1f, 3f));
            p.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.05f, 0.22f, depth[i]));
            p.rectTransform.anchoredPosition = new Vector2(Random.Range(-260f, 260f), Random.Range(-450f, 450f));
            parts[i] = p.rectTransform;
        }

        farImg = Child("MountainsFar", NeonArt.MountainsFar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 300f));
        nearImg = Child("MountainsNear", NeonArt.MountainsNear, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 190f));
        Apply();
    }

    Image Child(string name, Sprite sprite, Vector2 aMin, Vector2 aMax, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        if (aMin == Vector2.zero && aMax == Vector2.one) { rt.offsetMin = rt.offsetMax = Vector2.zero; }
        else if (aMin.y == 0f && aMax.y == 0f && aMax.x == 1f) { rt.pivot = new Vector2(0.5f, 0f); rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero; }
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    void Update()
    {
        // 색 테마는 천천히 바뀜
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 0.6f);   // 몇 초에 걸쳐 천천히 바뀜
        int th = Mathf.Abs(Theme) % Tops.Length;
        top = Color.Lerp(top, Tops[th], k);
        bottom = Color.Lerp(bottom, Bases[th], k);
        Apply();

        float h = self.rect.height * 0.5f + 20f, w = self.rect.width * 0.5f;
        float dt = Time.deltaTime;
        for (int i = 0; i < parts.Length; i++)
        {
            Vector2 p = parts[i].anchoredPosition;
            p.y -= Speed * depth[i] * dt;
            if (p.y < -h) { p.y = h; p.x = Random.Range(-w, w); }
            parts[i].anchoredPosition = p;
        }
    }

    void Apply()
    {
        baseImg.color = bottom;
        gradImg.color = new Color(top.r, top.g, top.b, 0.45f);
        farImg.color = Color.Lerp(top, bottom, 0.7f);
        nearImg.color = bottom * 0.55f + new Color(0, 0, 0, 0.45f);
    }
}
