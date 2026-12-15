using UnityEngine;
using UnityEngine.UI;

// 네온 아트용 스프라이트를 코드로 만듦 (이미지 파일 필요 없음)
//  Frame : 가장자리가 빛나는 네온 테두리 (9-slice). 버튼, 게이트에 씀
//  Glow  : 부드럽게 퍼지는 원형 빛
//  Disc  : 가장자리가 매끈한 원
//  Ring  : 빛나는 고리 (보호막)
public static class NeonArt
{
    static Sprite frame, glow, disc, ring, gradient, mtnFar, mtnNear, saw, ringGlow, ringCore, ringCenter, outline, soft, pill;

    public const float FrameInset = 20f; // 테두리 선이 텍스처 가장자리에서 들어온 거리

    public static Sprite Frame { get { if (frame == null) frame = MakeFrame(); return frame; } }
    public static Sprite Glow { get { if (glow == null) glow = MakeRadial(64, r => Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f)); return glow; } }
    public static Sprite Disc { get { if (disc == null) disc = MakeRadial(64, r => Mathf.Clamp01((1f - r) * 20f)); return disc; } }
    public static Sprite Ring
    {
        get
        {
            if (ring == null) ring = MakeRadial(128, r => { float d = (r - 0.8f) * 10f; return Mathf.Clamp01(Mathf.Exp(-d * d) + (Mathf.Abs(r - 0.8f) < 0.03f ? 1f : 0f)); });
            return ring;
        }
    }
    // 돌아가는 고리 장애물용 (고리 반지름 = 스프라이트 반 크기의 0.8)
    public const float RingAt = 0.8f;
    public static Sprite RingGlow
    {
        get
        {
            if (ringGlow == null) ringGlow = MakeRadial(256, r => { float d = Mathf.Max(0f, Mathf.Abs(r - RingAt) - 0.08f); return Mathf.Exp(-(d / 0.06f) * (d / 0.06f)) * 0.6f + Mathf.Exp(-(d / 0.16f) * (d / 0.16f)) * 0.22f; });
            return ringGlow;
        }
    }
    public static Sprite RingCore
    {
        get
        {
            if (ringCore == null) ringCore = MakeRadial(256, r => Mathf.Clamp01((0.08f - Mathf.Abs(r - RingAt)) * 128f + 0.5f));
            return ringCore;
        }
    }
    // 링 가운데 밝은 줄
    public static Sprite RingCenter
    {
        get
        {
            if (ringCenter == null) ringCenter = MakeRadial(256, r => Mathf.Clamp01((0.028f - Mathf.Abs(r - RingAt)) * 128f + 0.5f));
            return ringCenter;
        }
    }
    public static Sprite Saw { get { if (saw == null) saw = MakeSaw(); return saw; } }
    public static Sprite Gradient { get { if (gradient == null) gradient = MakeGradient(); return gradient; } }
    public static Sprite MountainsFar { get { if (mtnFar == null) mtnFar = MakeMountains(11, 0.35f, 0.95f); return mtnFar; } }
    public static Sprite MountainsNear { get { if (mtnNear == null) mtnNear = MakeMountains(37, 0.2f, 0.75f); return mtnNear; } }

    // Rider 의 길처럼: 가는 선 주위로 부드럽게 퍼지는 빛 (9-slice, 끝도 둥글게 퍼짐)
    // 끝이 둥근 막대 (9-slice). pixelsPerUnitMultiplier 로 두께에 맞춰 반원 끝을 만듦
    public static Sprite Pill { get { if (pill == null) pill = MakePill(); return pill; } }

    static Sprite MakePill()
    {
        const int s = 32; float c = s / 2f;
        Texture2D t = NewTex(s, s);
        Color[] px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(c - d));
            }
        t.SetPixels(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(15.5f, 15.5f, 15.5f, 15.5f));
    }

    public static Sprite SoftGlow { get { if (soft == null) soft = MakeSoft(); return soft; } }

    public static Image AddSoftGlow(RectTransform target, Color color, float spread)
    {
        GameObject go = new GameObject("Glow", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(target, false);
        go.transform.SetSiblingIndex(0);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-spread, -spread);
        rt.offsetMax = new Vector2(spread, spread);
        Image img = go.GetComponent<Image>();
        img.sprite = SoftGlow; img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 32f / Mathf.Max(1f, spread);   // 퍼지는 폭을 spread 에 맞춤
        img.color = color; img.raycastTarget = false;
        return img;
    }

    static Sprite MakeSoft()
    {
        const int s = 64; const float inner = 32f;   // 가장자리에서 32 들어온 곳이 선
        Texture2D t = NewTex(s, s);
        Color[] px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float dx = Mathf.Max(inner - fx, 0f, fx - (s - inner));
                float dy = Mathf.Max(inner - fy, 0f, fy - (s - inner));
                float d = Mathf.Sqrt(dx * dx + dy * dy) / inner;          // 0 (선) → 1 (가장자리)
                float a = Mathf.Exp(-d * d * 5f) * (1f - d);
                px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        t.SetPixels(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(inner - 0.5f, inner - 0.5f, inner - 0.5f, inner - 0.5f));
    }

    // 얇은 둥근 테두리 (글로우 없음). Rider 풍 버튼
    public static Sprite Outline { get { if (outline == null) outline = MakeOutline(); return outline; } }

    public static Image AddOutline(RectTransform target, Color color)
    {
        GameObject go = new GameObject("Outline", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(target, false);
        go.transform.SetSiblingIndex(0);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image img = go.GetComponent<Image>();
        img.sprite = Outline; img.type = Image.Type.Sliced;
        // 버튼 높이보다 모서리가 크면 Unity 가 세로로만 줄여서 둥근 부분이 두꺼워짐 →
        // 모서리를 높이의 절반에 맞춰 가로세로 같은 비율로 줄임 (선 두께가 어디서나 같게)
        float half = Mathf.Min(target.rect.width, target.rect.height) * 0.5f;
        if (half > 0f) img.pixelsPerUnitMultiplier = 24f / half;
        img.color = color; img.raycastTarget = false;
        return img;
    }

    static Sprite MakeOutline()
    {
        const int s = 64; const float rad = 22f, line = 2.2f;
        Texture2D t = NewTex(s, s);
        Color[] px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float qx = Mathf.Max(Mathf.Abs(fx - s / 2f) - (s / 2f - rad - 1f), 0f);
                float qy = Mathf.Max(Mathf.Abs(fy - s / 2f) - (s / 2f - rad - 1f), 0f);
                float d = Mathf.Abs(Mathf.Sqrt(qx * qx + qy * qy) - rad);   // 둥근 사각형 선까지 거리
                px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(line * 0.5f + 0.5f - d));
            }
        t.SetPixels(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(rad + 2f, rad + 2f, rad + 2f, rad + 2f));
    }

    // 대상 위에 네온 테두리를 붙임 (선이 대상의 가장자리에 오도록)
    public static Image AddFrame(RectTransform target, Color color)
    {
        GameObject go = new GameObject("Glow", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(target, false);
        go.transform.SetSiblingIndex(0); // 글자보다 뒤에
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-FrameInset, -FrameInset);
        rt.offsetMax = new Vector2(FrameInset, FrameInset);
        Image img = go.GetComponent<Image>();
        img.sprite = Frame;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Texture2D NewTex(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        return t;
    }

    static Sprite MakeFrame()
    {
        const int s = 64; float b = FrameInset;
        Texture2D t = NewTex(s, s);
        Color[] px = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float dx = Mathf.Max(b - fx, 0f, fx - (s - b));
                float dy = Mathf.Max(b - fy, 0f, fy - (s - b));
                bool outside = dx > 0f || dy > 0f;
                float d = outside
                    ? Mathf.Sqrt(dx * dx + dy * dy)                                            // 바깥쪽: 넓게 퍼지는 빛
                    : Mathf.Min(Mathf.Min(fx - b, s - b - fx), Mathf.Min(fy - b, s - b - fy)); // 안쪽: 짧게
                float sigma = outside ? 6.5f : 2.2f;
                float a = Mathf.Exp(-d * d / (2f * sigma * sigma)) * 0.8f;
                if (d < 1.5f) a = 1f;                                                          // 선 자체 (가장 밝음)
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
        t.SetPixels(px); t.Apply();
        float border = b + 8f;
        return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    static Sprite MakeRadial(int s, System.Func<float, float> alpha)
    {
        Texture2D t = NewTex(s, s);
        Color[] px = new Color[s * s];
        float c = s / 2f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float r = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c)) / c;
                px[y * s + x] = new Color(1f, 1f, 1f, r >= 1f ? 0f : alpha(r));
            }
        t.SetPixels(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
    }

    // 톱니 원 (Rider 의 톱날)
    static Sprite MakeSaw()
    {
        const int s = 128; const int teeth = 14;
        Texture2D t = NewTex(s, s);
        Color[] px = new Color[s * s];
        float c = s / 2f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x + 0.5f - c, dy = y + 0.5f - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / c;
                float a01 = (Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 1f) * teeth % 1f; // 톱니 하나 안의 위치
                float edge = 0.74f + 0.24f * (1f - a01);                               // 비스듬한 톱니
                float a = Mathf.Clamp01((edge - r) * c * 0.9f);
                if (r < 0.22f) a *= 0.25f;                                             // 가운데 구멍
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
        t.SetPixels(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
    }

    static Sprite MakeGradient()
    {
        const int h = 128;
        Texture2D t = NewTex(2, h);
        for (int y = 0; y < h; y++)
        {
            float a = Mathf.SmoothStep(0f, 1f, y / (h - 1f));
            t.SetPixel(0, y, new Color(1, 1, 1, a)); t.SetPixel(1, y, new Color(1, 1, 1, a));
        }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
    }

    // 뾰족한 산 실루엣 (아래는 채움, 위는 투명)
    static Sprite MakeMountains(int seed, float minH, float maxH)
    {
        const int w = 256, h = 128;
        Random.State old = Random.state;
        Random.InitState(seed);
        float[] peaks = new float[9];
        for (int i = 0; i < peaks.Length; i++) peaks[i] = Random.Range(minH, maxH);
        Random.state = old;

        Texture2D t = NewTex(w, h);
        Color[] px = new Color[w * h];
        for (int x = 0; x < w; x++)
        {
            float f = x / (w - 1f) * (peaks.Length - 1);
            int i = Mathf.Min((int)f, peaks.Length - 2);
            float top = Mathf.Lerp(peaks[i], peaks[i + 1], f - i) * h;
            for (int y = 0; y < h; y++) px[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01(top - y));
        }
        t.SetPixels(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f);
    }
}
