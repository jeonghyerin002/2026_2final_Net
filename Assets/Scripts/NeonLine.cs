using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 네온 라인 하나 = 메시 하나.
// 점 목록(폴리라인)을 따라 띠 모양 메시를 만들고, 띠의 가로 단면에 발광 프로필 텍스처를 입힘.
//   Core       : 가운데 아주 가는 선 (가장 밝고 거의 흰색)
//   Inner Glow : 중심선 바로 옆 은은한 빛
//   Outer Glow : 넓고 투명하게 퍼지는 빛
// 점마다 색을 줘서 한 선 안에서 색이 자연스럽게 바뀜. 끝은 투명하게 사라짐.
// 셰이더는 가산 합성(UI/NeonAdditive)이라 빛이 겹쳐도 덩어리지지 않음.
[RequireComponent(typeof(CanvasRenderer))]
public class NeonLine : MaskableGraphic
{
    public const float HalfWidth = 32f;   // 띠 전체의 반폭 (빛이 퍼지는 범위)
    public const float CapFade = 12f;     // 선 끝이 사라지는 길이

    readonly List<Vector2> pts = new List<Vector2>();
    readonly List<Color> cols = new List<Color>();
    bool closed;
    float whiten;                         // 같은 색으로 통과했을 때 잠깐 하얗게

    static Texture2D profile;
    static Material additive;

    public override Texture mainTexture { get { return Profile; } }

    public override Material defaultMaterial
    {
        get
        {
            if (additive == null)
            {
                Shader sh = Resources.Load<Shader>("NeonAdditive");
                if (sh != null) additive = new Material(sh) { name = "NeonAdditive" };
            }
            return additive != null ? additive : base.defaultMaterial;
        }
    }

    public static NeonLine Create(Transform parent, string name = "NeonLine")
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(NeonLine));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        NeonLine l = go.GetComponent<NeonLine>();
        l.raycastTarget = false;
        return l;
    }

    public void SetLine(List<Vector2> points, List<Color> colors, bool isClosed)
    {
        pts.Clear(); pts.AddRange(points);
        cols.Clear(); cols.AddRange(colors);
        closed = isClosed;
        SetVerticesDirty();
    }

    public void Whiten(float amount) { whiten = amount; SetVerticesDirty(); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int n = pts.Count;
        if (n < 2) return;

        // 열린 선은 양 끝을 조금 늘리고 그 부분을 투명하게 → 끝이 자연스럽게 사라짐
        List<Vector2> p = new List<Vector2>(n + 2);
        List<Color> c = new List<Color>(n + 2);
        if (!closed)
        {
            Vector2 t0 = (pts[1] - pts[0]).normalized;
            Vector2 t1 = (pts[n - 1] - pts[n - 2]).normalized;
            p.Add(pts[0] - t0 * CapFade); c.Add(Fade(cols[0]));
            p.AddRange(pts); c.AddRange(cols);
            p.Add(pts[n - 1] + t1 * CapFade); c.Add(Fade(cols[n - 1]));
        }
        else { p.AddRange(pts); c.AddRange(cols); }

        int m = p.Count;
        for (int i = 0; i < m; i++)
        {
            Vector2 prev = closed ? p[(i - 1 + m) % m] : p[Mathf.Max(0, i - 1)];
            Vector2 next = closed ? p[(i + 1) % m] : p[Mathf.Min(m - 1, i + 1)];
            Vector2 tIn = (p[i] - prev); Vector2 tOut = (next - p[i]);
            if (tIn.sqrMagnitude < 1e-6f) tIn = tOut;
            if (tOut.sqrMagnitude < 1e-6f) tOut = tIn;
            Vector2 nIn = new Vector2(-tIn.y, tIn.x).normalized;
            Vector2 nOut = new Vector2(-tOut.y, tOut.x).normalized;
            Vector2 miter = (nIn + nOut).normalized;
            if (miter.sqrMagnitude < 1e-6f) miter = nOut;
            float scale = Mathf.Min(2f, 1f / Mathf.Max(0.3f, Vector2.Dot(miter, nOut)));   // 꺾이는 곳에서도 폭 유지

            Color col = Color.Lerp(c[i], new Color(1, 1, 1, c[i].a), whiten) * color;
            UIVertex a = UIVertex.simpleVert, b = UIVertex.simpleVert;
            a.position = p[i] + miter * HalfWidth * scale; a.uv0 = new Vector2(0f, 0.5f); a.color = col;
            b.position = p[i] - miter * HalfWidth * scale; b.uv0 = new Vector2(1f, 0.5f); b.color = col;
            vh.AddVert(a); vh.AddVert(b);
        }
        int segs = closed ? m : m - 1;
        for (int i = 0; i < segs; i++)
        {
            int i0 = i * 2, i1 = ((i + 1) % m) * 2;
            vh.AddTriangle(i0, i0 + 1, i1 + 1);
            vh.AddTriangle(i0, i1 + 1, i1);
        }
    }

    static Color Fade(Color c) { c.a = 0f; return c; }

    // 가로 단면 프로필 (폭 = 2 * HalfWidth 기준, 단위 px)
    static Texture2D Profile
    {
        get
        {
            if (profile != null) return profile;
            const int w = 256;
            profile = new Texture2D(w, 2, TextureFormat.RGBA32, false);
            profile.wrapMode = TextureWrapMode.Clamp;
            profile.filterMode = FilterMode.Bilinear;
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Abs((x + 0.5f) / w * 2f - 1f) * HalfWidth;      // 중심에서 떨어진 거리 (px)
                float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.2f, 4.8f, d));   // 가는 중심선 (약 3px)
                float e = Mathf.Max(0f, d - 4f);                                     // 중심선 가장자리부터 잰 거리
                float inner = 0.3f * Mathf.Exp(-(e / 4.5f) * (e / 4.5f));
                float outer = 0.1f * Mathf.Exp(-(e / 12f) * (e / 12f));
                float edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HalfWidth * 0.8f, HalfWidth, d)); // 띠 가장자리 0
                float a = Mathf.Clamp01(core + (inner + outer) * (1f - core)) * edge;
                Color col = new Color(core * 0.8f, 0f, 0f, a);                  // R = 하얗게 타는 정도
                profile.SetPixel(x, 0, col); profile.SetPixel(x, 1, col);
            }
            profile.Apply();
            return profile;
        }
    }
}
