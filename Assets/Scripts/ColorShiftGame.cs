using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

// COLOR SHIFT 플레이 (Rider 풍)
//  DRAG : 손가락을 따라 좌우로 이동
//  색 전환선 : 화면을 가로지르는 가는 선을 지나가면 그 색으로 바뀜 (탭 없음)
//  보호막 : 이어하기를 하면 생김 (충돌 1회 방어)
//
// 내려오는 것들 (시간이 지날수록 늘어남)
//  색 막대 (화면 전체)   : 같은 색이어야 통과
//  컬러 링               : 색이 나뉜 고리가 돌아감. 고리를 지날 때 그 부분과 같은 색이어야 함
//  틈 링                 : 한 색 고리에 틈. 틈으로 빠지거나 같은 색으로 통과
//  왕복 막대             : 좌우로 움직이는 색 막대
//  더블 크로스           : 두 십자가가 마주 보며 돌아감. 가운데서 같은 색 팔끼리 만남
//  풍차                  : 화면을 가로지르는 긴 막대가 돌아감
//  틈 벽                 : 어두운 벽의 틈으로만 통과
//  톱니 / 위성 톱니       : 무조건 피함
//  다이아                : +3
public class ColorShiftGame : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [Header("연결")]
    public RectTransform gateLayer;
    public RectTransform player;
    public Image playerImage;
    public Image shieldRing;
    public Image shieldGauge;           // 쓰지 않음 (비워 둬도 됨)
    public TMP_Text comboText;
    public TMP_Text hintText;           // 카운트다운 3, 2, 1

    [Header("배치 (480x854 기준)")]
    public float playerY = -250f;
    public float playerRadius = 18f;
    public float spawnY = 560f;
    public float halfWidth = 240f;

    [Header("난이도")]
    public float startSpeed = 300f;
    public float maxSpeed = 780f;
    public float speedUpPerSec = 8f;
    public float startGap = 380f;
    public float minGap = 280f;

    [Header("스릴")]
    public float nearMissDist = 14f;    // 다른 색을 이 거리 안으로 스치면 close!
    public float feverSeconds = 6f;     // 콤보 15, 30, 45... 에서 피버 (빠르고 점수 2배)

    [Header("조작")]
    public float dragSensitivity = 1.1f;

    [Header("안내")]
    public float tutorialSeconds = 25f;
    public float countdownSeconds = 3f;

    // 라이더 라인 색: 라임 옐로 / 터쿼이즈(시안) / 네온 핑크
    public static readonly Color[] Colors = {
        new Color(0.875f, 1f, 0.21f),    // #DFFF35 라임 옐로
        new Color(0.1f, 0.95f, 0.88f),   // #1AF2E0 터쿼이즈
        new Color(1f, 0.37f, 0.82f),     // #FF5ED1 네온 핑크
    };
    static readonly string[] Praise = { "nice", "smooth", "send it", "on fire", "unhinged", "legendary" };
    static readonly int[] PraiseAt = { 5, 10, 20, 30, 45, 70 };

    const int Gap = -3;      // 고리의 빈 칸
    const int Deadly = -1;   // 색과 상관없이 맞으면 끝
    const int None = -2;     // 닿지 않음

    enum Kind { Bar, Slider, Wall, Saw, Gem, Ring, Cross, Windmill, Orbiter }

    class Ob
    {
        public Kind kind; public int color = -1;
        public RectTransform rt; public Graphic core; public Image glow;
        public float x, y, w, h, r;                    // 막대 w,h / 원 r / 링 반지름 r
        public float baseX, amp, freq, phase;          // 좌우 왕복
        public float fall = 1f;                        // 내려오는 속도 배율 (낙하 막대)
        public float r0, pulse;                        // 숨 쉬는 링
        public float rot, rotSpeed;                    // 회전 (도, 반시계 +)
        public int[] segs;                             // 링 칸 색, 팔 색
        public float armLen, thick;
        public bool scored, harmless, matched;
        public float minDist = 999f;                   // 위험한 부분에 가장 가까이 간 거리 (아슬아슬 판정)
        public int points = 10;
        public float blink, blinkPhase; public bool off;   // 셔터: 깜빡이는 막대 (꺼져 있으면 안전)
    }

    // 색이 돌아가는 줄: 내 색 칸이 일정 시간마다 옆 칸으로 옮겨 감
    class SpinRow { public Ob[] blocks; public int[] perm; public float period, t0; public int step = -1; public NeonLine line; public float[] edges; }
    readonly List<SpinRow> spinRows = new List<SpinRow>();

    // 레이저: 세로 경고선이 깜빡인 뒤 잠깐 켜짐
    class Laser { public float x, t; public NeonLine line; }
    readonly List<Laser> lasers = new List<Laser>();
    const float LaserWarn = 0.8f, LaserOn = 0.55f;
    class Floater { public TMP_Text t; public float life, max, rise; public Vector2 start; }
    class Dot { public RectTransform rt; public Image img; public float life; }

    readonly List<Ob> obs = new List<Ob>();
    readonly List<Floater> floaters = new List<Floater>();
    readonly List<Dot> trail = new List<Dot>();
    readonly HashSet<Ob> hinted = new HashSet<Ob>();

    int colorIdx, combo;
    float elapsed, speed, sinceSpawn, nextGap, countdown, comboTimer, trailTimer, punch = 1f, flashA;
    bool shieldOn, running, revived;
    float playerX, scale = 1f;
    Kind lastKind = Kind.Gem;
    string lastPat = "";
    int expected;              // 장애물에 닿을 때 플레이어가 가지고 있을 색 (마지막으로 만든 색 전환선의 색)
    float nextSwitchAt;        // 다음 색 전환선이 나오는 시간

    RectTransform fxLayer;
    Image core, flash;

    bool down, moved;
    Vector2 downPos, lastPos;
    float downTime;

    float fever, shake, rush, slowmo;   // rush = 스피드 라운드, slowmo = 아슬아슬할 때 잠깐 느려짐

    public float Elapsed => elapsed;

    // 위험한 부분(내 색이 아닌 선)까지의 거리. 0 이하면 닿음
    float DangerDist(Ob o)
    {
        if (o.off) return 999f;
        float pr = playerRadius * 0.85f;
        switch (o.kind)
        {
            case Kind.Slider: case Kind.Wall:
            {
                if (o.kind == Kind.Slider && o.color == colorIdx) return 999f;
                float cx = Mathf.Clamp(playerX, o.x - o.w * 0.5f, o.x + o.w * 0.5f);
                float cy = Mathf.Clamp(playerY, o.y - o.h * 0.5f, o.y + o.h * 0.5f);
                return new Vector2(cx - playerX, cy - playerY).magnitude - pr;
            }
            case Kind.Ring:
            {
                Vector2 p = Local(o);
                float cw = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg; if (cw < 0f) cw += 360f;
                int k = Mathf.Min(o.segs.Length - 1, (int)(cw / (360f / o.segs.Length)));
                int prev = (k + o.segs.Length - 1) % o.segs.Length, next = (k + 1) % o.segs.Length;
                bool danger = Bad(o.segs[k]) || Bad(o.segs[prev]) || Bad(o.segs[next]);
                return danger ? Mathf.Abs(p.magnitude - o.r) - o.thick * 0.5f - pr : 999f;
            }
            case Kind.Cross: case Kind.Windmill:
            {
                Vector2 p = Local(o);
                float step = 360f / o.segs.Length, best = 999f;
                for (int k = 0; k < o.segs.Length; k++)
                    if (Bad(o.segs[k])) best = Mathf.Min(best, SegDist(p, Vector2.zero, Dir(k * step) * o.armLen) - o.thick * 0.5f - pr);
                return best;
            }
        }
        return 999f;
    }

    bool Bad(int seg) { return seg != Gap && seg != colorIdx; }

    void Start()
    {
        Canvas cv = GetComponentInParent<Canvas>();
        if (cv != null) scale = cv.rootCanvas.scaleFactor;
        if (shieldGauge != null) shieldGauge.gameObject.SetActive(false);
        BuildVisuals();
        StartRun();
    }

    void BuildVisuals()
    {
        fxLayer = NewRect("FX", transform.parent, true);
        fxLayer.SetSiblingIndex(transform.GetSiblingIndex() + 1);

        playerImage.sprite = NeonArt.Glow;
        player.sizeDelta = new Vector2(78f, 78f);               // 공 주변 빛 범위 절반
        player.sizeDelta = new Vector2(120f, 120f);
        RectTransform c = NewRect("Core", player, false);
        c.sizeDelta = new Vector2(playerRadius * 2f, playerRadius * 2f);
        core = c.gameObject.AddComponent<Image>();
        core.sprite = NeonArt.Disc; core.raycastTarget = false;
        shieldRing.sprite = NeonArt.Ring;
        shieldRing.rectTransform.sizeDelta = new Vector2(90f, 90f);
        shieldRing.transform.SetAsLastSibling();

        RectTransform f = NewRect("Flash", fxLayer, true);
        flash = f.gameObject.AddComponent<Image>();
        flash.color = new Color(1f, 1f, 1f, 0f); flash.raycastTarget = false;
    }

    static RectTransform NewRect(string name, Transform parent, bool stretch)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        if (stretch) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
        else rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        return rt;
    }

    // ───────── 판 시작과 이어하기 ─────────
    public void StartRun()
    {
        Clear();
        colorIdx = Random.Range(0, 3); expected = colorIdx; nextSwitchAt = 8f;
        elapsed = 0f; combo = 0; fever = 0f;
        shieldOn = false; running = true; revived = false;
        speed = startSpeed; playerX = 0f;
        sinceSpawn = 0f; nextGap = 150f;
        countdown = countdownSeconds;
        UpdateVisuals();
    }

    public void Revive()
    {
        Clear();
        shieldOn = true; combo = 0;
        running = true; revived = true; down = false;
        sinceSpawn = 0f; nextGap = 200f;
        countdown = countdownSeconds;
        UpdateVisuals();
    }

    void Update()
    {
        AnimateFx(Time.unscaledDeltaTime);
        if (!running) return;

        float dt = Time.deltaTime;
        player.anchoredPosition = new Vector2(playerX, playerY);

        if (countdown > 0f)
        {
            int before = Mathf.CeilToInt(countdown);
            countdown -= dt;
            int now = Mathf.CeilToInt(countdown);
            if (hintText != null)
            {
                float frac = countdown - Mathf.Floor(countdown);
                hintText.text = now > 0 ? now.ToString() : "";
                hintText.alpha = Mathf.Clamp01(frac * 1.6f) * 0.9f;
                hintText.rectTransform.localScale = Vector3.one * (0.8f + 0.4f * frac);
            }
            if (now <= 0 && before > 0)
            {
                if (hintText != null) hintText.text = "";
                Praise1(revived ? "back in it" : "go!");
            }
            Trail(dt);
            return;
        }

        elapsed += dt;
        if (fever > 0f) fever -= dt;
        if (rush > 0f) rush -= dt;
        speed = Mathf.Min(maxSpeed, startSpeed + speedUpPerSec * elapsed) * (fever > 0f ? 1.2f : 1f) * (rush > 0f ? 1.35f : 1f);
        NeonBackdrop.Speed = speed * 0.9f;
        // 라운드: 20초마다 배경 색이 바뀜
        int round = (int)(elapsed / 20f);
        if (round != NeonBackdrop.Theme)
        {
            NeonBackdrop.Theme = round;
            if (round % 2 == 1) { rush = 5f; Praise1("speed round x2"); shake = 0.3f; }   // 홀수 라운드 시작 5초: 빠르고 점수 2배
            else if (round > 0) Praise1("round " + (round + 1));
        }

        float dist = speed * dt;
        for (int i = obs.Count - 1; i >= 0; i--)
        {
            Ob o = obs[i];
            o.y -= dist * (o.y > 200f ? o.fall : 1f);   // 낙하 막대는 화면 위쪽에서만 빠르게 → 앞 장애물을 따라잡아 겹치지 않음
            if (o.pulse > 0f) { o.r = o.r0 * (1f + o.pulse * Mathf.Sin(elapsed * 3.2f + o.phase)); o.rt.localScale = Vector3.one * (o.r / o.r0); }
            if (o.amp > 0f) o.x = o.baseX + Mathf.Sin(elapsed * o.freq * Mathf.PI * 2f + o.phase) * o.amp;
            if (o.rotSpeed != 0f) o.rot += o.rotSpeed * dt;
            o.rt.anchoredPosition = new Vector2(o.x, o.y);
            o.rt.localEulerAngles = new Vector3(0f, 0f, o.rot);
            if (o.blink > 0f)
            {
                bool on = Mathf.Sin(elapsed * o.blink * Mathf.PI * 2f + o.blinkPhase) > 0f;
                o.off = !on;
                if (o.core != null) o.core.color = new Color(1f, 1f, 1f, on ? 1f : 0.12f);
            }

            if (!o.harmless)
            {
                int hit = HitColor(o);
                if (hit != None) { Collide(o, hit); if (!running) return; }
                if (!o.scored) o.minDist = Mathf.Min(o.minDist, DangerDist(o));
            }
            if (!o.scored && Top(o) < playerY - playerRadius) Cleared(o);
            if (Top(o) < -560f) { Destroy(o.rt.gameObject); obs.RemoveAt(i); hinted.Remove(o); }
        }

        UpdateSpinRows();
        if (UpdateLasers(dt)) return;

        sinceSpawn += dist;
        if (sinceSpawn >= nextGap) { sinceSpawn = 0f; SpawnPattern(); }

        Hint();
        Trail(dt);
    }

    // ───────── 충돌 판정 ─────────
    float Top(Ob o)
    {
        switch (o.kind)
        {
            case Kind.Ring: return o.y + o.r + o.thick;
            case Kind.Cross: case Kind.Windmill: case Kind.Orbiter: return o.y + o.armLen + o.thick;
            case Kind.Saw: case Kind.Gem: return o.y + o.r;
            default: return o.y + o.h * 0.5f;
        }
    }

    // 플레이어 위치를 장애물 기준(회전 포함)으로 바꿈
    Vector2 Local(Ob o)
    {
        Vector2 d = new Vector2(playerX - o.x, playerY - o.y);
        float a = -o.rot * Mathf.Deg2Rad;
        return new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a));
    }

    // 위에서 시계 방향 각도의 방향 벡터
    static Vector2 Dir(float cwDeg) { float r = cwDeg * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(r), Mathf.Cos(r)); }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return (p - (a + ab * t)).magnitude;
    }

    int HitColor(Ob o)
    {
        if (o.off) return None;
        float pr = playerRadius * 0.85f;
        switch (o.kind)
        {
            case Kind.Bar: case Kind.Slider: case Kind.Wall:
            {
                float cx = Mathf.Clamp(playerX, o.x - o.w * 0.5f, o.x + o.w * 0.5f);
                float cy = Mathf.Clamp(playerY, o.y - o.h * 0.5f, o.y + o.h * 0.5f);
                if ((new Vector2(cx - playerX, cy - playerY)).magnitude >= pr) return None;
                return o.kind == Kind.Wall ? Deadly : o.color;
            }
            case Kind.Saw: case Kind.Gem:
                return (new Vector2(o.x - playerX, o.y - playerY)).magnitude < o.r + pr ? (o.kind == Kind.Saw ? Deadly : 0) : None;
            case Kind.Ring:
            {
                Vector2 p = Local(o);
                if (Mathf.Abs(p.magnitude - o.r) > o.thick * 0.5f + pr) return None;
                float cw = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
                if (cw < 0f) cw += 360f;
                int k = Mathf.Min(o.segs.Length - 1, (int)(cw / (360f / o.segs.Length)));
                return o.segs[k] == Gap ? None : o.segs[k];
            }
            case Kind.Cross: case Kind.Windmill:
            {
                Vector2 p = Local(o);
                float step = 360f / o.segs.Length;
                for (int k = 0; k < o.segs.Length; k++)
                    if (SegDist(p, Vector2.zero, Dir(k * step) * o.armLen) < o.thick * 0.5f + pr) return o.segs[k];
                return None;
            }
            case Kind.Orbiter:
            {
                Vector2 p = Local(o);
                float step = 360f / o.segs.Length;
                for (int k = 0; k < o.segs.Length; k++)
                    if ((p - Dir(k * step) * o.armLen).magnitude < o.r + pr) return Deadly;
                return None;
            }
        }
        return None;
    }

    void Collide(Ob o, int hit)
    {
        if (o.kind == Kind.Gem)
        {
            o.harmless = true; o.scored = true;
            o.rt.gameObject.SetActive(false);
            ScoreManager.Instance.AddScore(o.points);
            Float("+" + o.points, new Vector2(o.x, o.y + 20f), new Color(0.6f, 0.95f, 1f), o.points > 3 ? 26f : 20f, 0.6f, 40f);
            if (o.points > 3) punch = 1.3f;
            return;
        }
        if (o.kind == Kind.Bar)                                  // 색 전환선: 지나가면 그 색으로 바뀜
        {
            if (!o.matched)
            {
                o.matched = true; o.harmless = true;
                foreach (Ob b in obs) if (b.kind == Kind.Bar && Mathf.Abs(b.y - o.y) < 1f) { b.matched = true; b.harmless = true; }
                colorIdx = o.color; punch = 1.45f;
                Flash(o.core);
                Float("shift", new Vector2(playerX, playerY + 60f), Colors[colorIdx], 18f, 0.6f, 40f);
                UpdateVisuals();
            }
            return;
        }
        if (o.matched) return;                                   // 같은 색으로 들어간 막대는 끝까지 안전
        if (hit >= 0 && hit == colorIdx)
        {
            if (o.kind == Kind.Slider && !o.matched) { o.matched = true; Flash(o.core); punch = 1.15f; }
            return;
        }
        if (shieldOn)
        {
            shieldOn = false; o.harmless = true; combo = 0;
            Dim(o); flashA = 0.25f;
            Float("shield!", new Vector2(playerX, playerY + 70f), new Color(0.5f, 1f, 0.8f), 24f, 0.8f, 50f);
            UpdateVisuals();
            return;
        }
        running = false; down = false; flashA = 0.35f;
        string cause = hit == Deadly ? (o.kind == Kind.Wall ? "wall" : "saw") : "wrong_color";
        Float(cause == "wrong_color" ? "wrong color" : cause, new Vector2(playerX, playerY + 70f), Color.white, 22f, 1.2f, 40f);
        ScoreManager.Instance.GameOver(cause, elapsed);
    }

    void Cleared(Ob o)
    {
        o.scored = true;
        if (o.harmless || o.kind == Kind.Gem || o.kind == Kind.Bar) return;
        if (o.kind == Kind.Wall && o.x > 0f) return;     // 틈 벽은 하나만 셈
        if (o.kind == Kind.Cross && o.x > 0f) return;    // 더블 크로스도 하나만 셈
        bool close = o.minDist < nearMissDist;
        if (o.points <= 0 && !close) return;
        combo++;
        int bonus = (combo >= 20 ? 3 : combo >= 8 ? 2 : 1) * (fever > 0f ? 2 : 1) * (rush > 0f ? 2 : 1);
        int pts = Mathf.Max(o.points, 5) * bonus;
        if (close)
        {
            // 아슬아슬하게 스침: 보너스, 화면 흔들림
            pts += 5 * bonus;
            shake = 0.25f; punch = 1.3f; slowmo = 0.18f;
            Float("close!  +" + pts, new Vector2(playerX + 40f, playerY + 34f), Color.white, 22f, 0.7f, 55f);
        }
        else Float("+" + pts, new Vector2(playerX + 40f, playerY + 24f), Colors[colorIdx], 18f, 0.55f, 45f);
        ScoreManager.Instance.AddScore(pts);
        if (combo % 15 == 0) { fever = feverSeconds; Praise1("fever x2"); shake = 0.35f; }
        else for (int i = 0; i < PraiseAt.Length; i++) if (combo == PraiseAt[i]) Praise1(Praise[i]);
    }

    void Dim(Ob o)
    {
        foreach (Graphic g in o.rt.GetComponentsInChildren<Graphic>()) { Color c = g.color; c.a *= 0.3f; g.color = c; }
    }

    void Clear()
    {
        foreach (Ob o in obs) Destroy(o.rt.gameObject);
        obs.Clear(); hinted.Clear();
        foreach (Laser l in lasers) if (l.line != null) Destroy(l.line.gameObject);
        lasers.Clear(); spinRows.Clear();
    }

    // ───────── 패턴 고르기 ─────────
    // 규칙: 내 색 = 안전, 다른 색과 흰색(톱니)·어두운 벽 = 위험.
    // 모든 장애물에는 내 색이나 빈 곳으로 된 길이 반드시 있음.
    void SpawnPattern()
    {
        float t = elapsed;
        bool moving = t > 12f;
        float gap = Mathf.Lerp(startGap, minGap, Mathf.InverseLerp(startSpeed, maxSpeed, speed));
        gap = Mathf.Max(gap, speed * 0.65f);   // 빨라져도 장애물 사이 최소 0.65초는 확보

        // 색 전환선은 시간으로: 처음 8초 뒤부터 10~14초마다
        if (t >= nextSwitchAt)
        {
            nextSwitchAt = t + Random.Range(10f, 14f);
            lastKind = Kind.Bar;
            Bar(); nextGap = gap * 0.75f;  // 바뀌자마자 새 색으로 반응해야 함
            return;
        }

        // (패턴, 가중치, 나오기 시작하는 시간)
        string[] pats = { "row", "slider", "ring", "gem", "wall", "cross", "windmill", "pincer", "zigzag", "dropper", "pulse", "crosszig",
                          "gears", "triangle", "diamond", "chain",
                          "ringgate", "crossgate", "fork", "spinrow", "shutter", "laser" };
        float[] weight = { 16, 6, 10, 5, 8, 6, 7, 12, 10, 10, 9, 13, 11, 11, 11, 10,
                           14, 13, 10, 13, 12, 11 };
        float[] from = { 0, 0, 3, 0, 6, 9, 16, 8, 14, 18, 22, 12, 7, 10, 16, 20,
                         10, 14, 24, 12, 16, 20 };
        float total = 0f;
        for (int i = 0; i < pats.Length; i++) if (t >= from[i] && pats[i] != lastPat) total += weight[i];
        float r = Random.value * total;
        string pick = "row";
        for (int i = 0; i < pats.Length; i++)
        {
            if (t < from[i] || pats[i] == lastPat) continue;
            if ((r -= weight[i]) < 0f) { pick = pats[i]; break; }
        }
        lastPat = pick;
        lastKind = Kind.Slider;

        switch (pick)
        {
            case "row": ColorRow(moving, -1, 0f); nextGap = gap; break;
            case "slider": Slider(); nextGap = gap; break;
            case "ring": Ring(false); nextGap = gap * 1.4f; break;
            case "pulse": Ring(true); nextGap = gap * 1.5f; break;
            case "gem": Gems(); nextGap = gap * 0.7f; break;
            case "wall": Walls(moving); nextGap = gap; break;
            case "cross": Cross(); nextGap = gap * 1.2f; break;
            case "gears": RingGears(); nextGap = gap * 1.3f; break;
            case "triangle": RingTriangle(); nextGap = gap + RingStep() + 80f; break;
            case "diamond": RingDiamond(); nextGap = gap + RingStep() * 2f + 80f; break;
            case "chain": RingChain(); nextGap = gap + 64f * 2f * 2f + 120f; break;
            case "ringgate": RingGate(); nextGap = gap * 1.4f; break;
            case "crossgate": CrossGate(); nextGap = gap * 1.4f; break;
            case "fork": Fork(); nextGap = gap + ForkStep() * 2f + 60f; nextSwitchAt = elapsed + 12f; break;
            case "spinrow": SpinRowPattern(); nextGap = gap * 1.1f; break;
            case "shutter": Shutter(); nextGap = gap * 1.1f; break;
            case "laser": LaserPattern(); nextGap = gap * 0.9f; break;
            case "crosszig": CrossZigzag(); nextGap = gap + Mathf.Max(210f, speed * 0.6f) * (elapsed > 35f ? 3f : 2f) + 80f; break;
            case "windmill": Windmill(); nextGap = gap * 1.6f; break;
            case "pincer": Pincer(); nextGap = gap * 1.1f; break;
            case "zigzag": Zigzag(); nextGap = gap + Mathf.Max(230f, speed * 0.6f) * 2f; break;
            case "dropper": Dropper(); nextGap = gap * 0.9f; break;
        }
    }

    // 집게: 양쪽 다른 색 막대가 동시에 좁혀졌다 벌어짐. 틈이 열릴 때 통과
    void Pincer()
    {
        float gx = Random.Range(-halfWidth + 110f, halfWidth - 110f);
        float rest = 125f, amp = Mathf.Lerp(22f, 34f, elapsed / 80f);   // 틈: 약 57 ~ 193
        float freq = Mathf.Lerp(0.55f, 0.9f, elapsed / 80f), phase = Random.Range(0f, 6.28f);
        for (int side = 0; side < 2; side++)
        {
            float w = 620f;
            float cx = side == 0 ? gx - rest * 0.5f - w * 0.5f : gx + rest * 0.5f + w * 0.5f;
            Ob o = NewOb(Kind.Slider, cx);
            o.color = Other(); o.w = w; o.h = 22f; o.points = side == 0 ? 15 : 0;
            o.amp = amp; o.freq = freq; o.phase = phase + (side == 0 ? 0f : Mathf.PI);   // 서로 반대로 → 틈이 숨 쉼
            o.core = Arm(o.rt, 90f, w, o.h, o.color, false);
        }
        MakeGem(gx, 0f);
    }

    // 지그재그: 색 블록 줄 3개가 연달아. 내 색 칸이 좌우로 번갈아 바뀜
    void Zigzag()
    {
        int first = Random.value < 0.5f ? 0 : 2;
        float step = Mathf.Max(230f, speed * 0.6f);   // 줄 사이 최소 0.6초
        for (int i = 0; i < 3; i++) ColorRow(false, i == 1 ? 2 - first : first, i * step);
    }

    // 낙하 막대: 위에 ! 경고가 뜨고, 다른 색 막대가 내 쪽으로 두 배 빠르게 떨어짐
    void Dropper()
    {
        float x = Mathf.Clamp(playerX + Random.Range(-50f, 50f), -halfWidth + 80f, halfWidth - 80f);
        Ob o = NewOb(Kind.Slider, x);
        o.color = Other(); o.w = 150f; o.h = 22f; o.points = 15;
        o.fall = 2.1f;
        o.core = Arm(o.rt, 90f, o.w, o.h, o.color, false);
        Float("!", new Vector2(x, 360f), Colors[o.color], 40f, 0.6f, 0f);
    }

    int Other() { return (expected + Random.Range(1, 3)) % 3; }

    float Spin(float min, float max) { return Random.Range(min, max) * (Random.value < 0.5f ? 1f : -1f) * Mathf.Lerp(1f, 2f, elapsed / 90f); }

    // ───────── 장애물 만들기 ─────────
    Ob NewOb(Kind kind, float x)
    {
        Ob o = new Ob { kind = kind, x = x, baseX = x, y = spawnY };
        o.rt = NewRect(kind.ToString(), gateLayer, false);
        o.rt.anchoredPosition = new Vector2(x, o.y);
        obs.Add(o);
        return o;
    }

    const float LineW = 22f;   // 선 두께

    // 빛 색은 채도를 많이 낮춰서 색 구분만 되게 (파스텔 쪽)
    static Color Soft(Color c, float sat)
    {
        float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        Color gray = new Color(lum, lum, lum, c.a);
        Color o = Color.Lerp(gray, c, sat);
        return Color.Lerp(o, Color.white, 0.15f);
    }

    // 네온 라인 (NeonLine 메시 + 가산 셰이더). 직선 하나
    Graphic Arm(RectTransform parent, float cwDeg, float len, float thick, int color, bool fromCenter)
    {
        Vector2 d = Dir(cwDeg);
        Vector2 a = fromCenter ? Vector2.zero : -d * len * 0.5f;
        Vector2 b = fromCenter ? d * len : d * len * 0.5f;
        Color c = LineColor(color);
        return MakeLine(parent, new List<Vector2> { a, b }, new List<Color> { c, c }, false);
    }

    static Color LineColor(int color) { return color >= 0 ? Colors[color] : new Color(0.8f, 0.85f, 1f); }

    NeonLine MakeLine(RectTransform parent, List<Vector2> points, List<Color> colors, bool closed)
    {
        NeonLine l = NeonLine.Create(parent);
        l.SetLine(points, colors, closed);
        return l;
    }

    // 같은 색으로 통과할 때 선이 잠깐 하얗게
    static void Flash(Graphic g)
    {
        NeonLine l = g as NeonLine;
        if (l != null) l.Whiten(0.55f); else if (g != null) g.color = Color.white;
    }

    // 색 전환선: 화면 전체 가는 선. 지나가면 이 색으로 바뀜 (항상 안전)
    void Bar() { Bar(0f); }

    void Bar(float dy)
    {
        Ob o = NewOb(Kind.Bar, 0f);
        o.y += dy;
        o.color = Other();
        expected = o.color;
        o.w = halfWidth * 2f + 40f; o.h = 22f;
        o.core = Arm(o.rt, 90f, o.w, 3f, o.color, false);
        SwitchDots(o, -3, 3);
    }

    void SwitchDots(Ob o, int from, int to)
    {
        for (int i = from; i <= to; i++)
        {
            RectTransform d = NewRect("Dot", o.rt, false);
            d.sizeDelta = new Vector2(7f, 7f); d.anchoredPosition = new Vector2(i * 64f, 0f);
            d.localEulerAngles = new Vector3(0, 0, 45f);
            Image di = d.gameObject.AddComponent<Image>();
            di.color = Colors[o.color]; di.raycastTarget = false;
        }
    }

    // 색 블록 줄: 화면을 3칸으로 나눈 색 막대. 내 색 칸(넓음)으로 가면 통과. 나중엔 줄 전체가 좌우로 흔들림
    void ColorRow(bool moving, int forcedSlot, float dy)
    {
        float full = halfWidth * 2f;
        float ownW = Random.Range(140f, 170f);
        int ownSlot = forcedSlot >= 0 ? forcedSlot : Random.Range(0, 3);
        float restW = (full - ownW) / 2f;
        float amp = moving ? Mathf.Lerp(40f, 80f, elapsed / 80f) : 0f, freq = Mathf.Lerp(0.35f, 0.7f, elapsed / 80f), phase = Random.Range(0f, 6.28f);
        float x = -halfWidth;
        int c1 = Other(), c2 = (c1 == (expected + 1) % 3) ? (expected + 2) % 3 : (expected + 1) % 3;
        int[] others = { c1, c2 };
        int oi = 0;
        Ob first = null;
        float[] edges = new float[4];      // 칸 경계 (first 기준 좌표)
        int[] slotColor = new int[3];
        for (int i = 0; i < 3; i++)
        {
            bool own = i == ownSlot;
            float w = own ? ownW : restW;
            float extraL = (i == 0) ? 80f : 0f, extraR = (i == 2) ? 80f : 0f;   // 흔들려도 가장자리에 빈틈이 안 생기게
            float bw = w + extraL + extraR - 4f;
            float cx = x - extraL + (w + extraL + extraR) * 0.5f;
            Ob o = NewOb(Kind.Slider, cx);
            o.y += dy;
            o.color = own ? expected : others[oi++];
            o.w = bw; o.h = 22f; o.amp = amp; o.freq = freq; o.phase = phase;
            if (!own) o.points = 0;   // 점수는 한 줄에 한 번
            if (first == null) first = o;
            slotColor[i] = o.color;
            edges[i] = x; edges[i + 1] = x + w;
            x += w;
        }
        // 세 칸을 하나의 선으로: 경계에서 색이 부드럽게 넘어감 (판정은 칸별 그대로)
        List<Vector2> pts = new List<Vector2>();
        List<Color> cols = new List<Color>();
        float left = -halfWidth - 80f, right = halfWidth + 80f, blend = 14f;
        for (float px = left; px <= right + 0.1f; px += 6f)
        {
            Color col = LineColor(slotColor[0]);
            for (int b = 1; b < 3; b++)
            {
                float t = Mathf.InverseLerp(edges[b] - blend, edges[b] + blend, px);
                if (t > 0f) col = Color.Lerp(col, LineColor(slotColor[b]), Mathf.SmoothStep(0f, 1f, t));
            }
            pts.Add(new Vector2(px - first.x, 0f));
            cols.Add(col);
        }
        first.core = MakeLine(first.rt, pts, cols, false);
    }

    // 왕복 막대 하나: 다른 색이면 피하고, 내 색이면 그냥 통과
    void Slider()
    {
        Ob o = NewOb(Kind.Slider, 0f);
        o.color = Random.value < 0.75f ? Other() : expected;
        o.w = Random.Range(130f, 160f); o.h = 22f;
        o.amp = halfWidth - o.w * 0.5f - 10f;
        o.freq = Random.Range(0.3f, 0.45f) * Mathf.Lerp(1f, 2f, elapsed / 80f); o.phase = Random.Range(0f, 6.28f);
        o.core = Arm(o.rt, 90f, o.w, o.h, o.color, false);
    }

    // 링: 닫힌 선 하나. 칸이 바뀌는 곳에서 색이 부드럽게 넘어감 (판정은 칸별 그대로)
    void BuildRing(Ob o)
    {
        int n = 120;
        float step = 360f / o.segs.Length, blend = 5f;
        List<Vector2> pts = new List<Vector2>(n);
        List<Color> cols = new List<Color>(n);
        for (int i = 0; i < n; i++)
        {
            float cw = i * 360f / n;
            int k = Mathf.Min(o.segs.Length - 1, (int)(cw / step));
            float into = cw - k * step;                         // 칸 시작에서 얼마나 들어왔나
            Color col = LineColor(o.segs[k]);
            if (into < blend)
            {
                int pk = (k + o.segs.Length - 1) % o.segs.Length;
                col = Color.Lerp(LineColor(o.segs[pk]), col, 0.5f + 0.5f * into / blend);
            }
            else if (step - into < blend)
            {
                int nk = (k + 1) % o.segs.Length;
                col = Color.Lerp(LineColor(o.segs[nk]), col, 0.5f + 0.5f * (step - into) / blend);
            }
            pts.Add(Dir(cw) * o.r);
            cols.Add(col);
        }
        o.core = MakeLine(o.rt, pts, cols, true);
    }

    // 링: 대부분 내 색, 다른 색 원호 1~2개만 천천히 돎. 그 원호만 피해서 지나가면 됨
    // 작은 링 하나 (편대용). otherArcs = 다른 색 원호 개수
    Ob SmallRing(float x, float dy, float r, int otherArcs, float spin)
    {
        Ob o = NewOb(Kind.Ring, x);
        o.y += dy;
        o.r = r; o.thick = 22f; o.points = 10;
        o.segs = new int[8];
        for (int k = 0; k < 8; k++) o.segs[k] = expected;
        int b = Random.Range(0, 8);
        for (int i = 0; i < otherArcs; i++) o.segs[(b + i * 4) % 8] = Other();
        o.rotSpeed = spin; o.rot = Random.Range(0f, 360f);
        BuildRing(o);
        return o;
    }

    float RingStep() { return Mathf.Max(175f, speed * 0.55f); }   // 편대 줄 사이 (최소 0.55초)

    // 다이아몬드:   ㅇ
    //             ㅇ  ㅇ
    //               ㅇ
    // 옆 → 가운데 → 옆으로 누비거나, 내 색 링은 뚫고 지나감
    void RingDiamond()
    {
        float st = RingStep(), r = 54f, sp = Spin(40f, 60f);
        SmallRing(0f, 0f, r, 1, sp);
        SmallRing(-128f, st, r, 1, -sp);
        SmallRing(128f, st, r, 1, -sp);
        SmallRing(0f, st * 2f, r, 1, sp);
    }

    // 삼각형: 가운데 하나 뒤에 양옆 두 개 (또는 거꾸로)
    void RingTriangle()
    {
        float st = RingStep(), r = 58f, sp = Spin(40f, 60f);
        bool flip = Random.value < 0.5f;
        SmallRing(0f, flip ? st : 0f, r, 1, sp);
        SmallRing(-130f, flip ? 0f : st, r, 1, -sp);
        SmallRing(130f, flip ? 0f : st, r, 1, -sp);
    }

    // 톱니바퀴: 두 링이 나란히 반대로 돎. 바깥쪽으로 비켜 가거나 내 색 링을 뚫음
    void RingGears()
    {
        float r = 66f, sp = Spin(45f, 70f);
        SmallRing(-92f, 0f, r, 1, sp);
        SmallRing(92f, 0f, r, 1, -sp);
    }

    // 사슬: 링 세 개가 세로로 붙어 뱀처럼 좌우로 꺾이고, 링 양옆은 흰 벽으로 막힘.
    // 비켜 갈 곳이 없어서 반드시 링 안을 통과해야 함 → 돌아가는 다른 색 원호를 타이밍 맞춰 피해야 함
    void RingChain()
    {
        float r = 64f, st = r * 2f;
        float sp = Spin(45f, 65f);
        float sway = Random.value < 0.5f ? -1f : 1f;
        for (int i = 0; i < 3; i++)
        {
            float x = (i == 1 ? -sway : sway) * 38f;
            float dy = i * st;
            SmallRing(x, dy, r, (i == 1 && elapsed > 30f) ? 2 : 1, i % 2 == 0 ? sp : -sp);
            SideWalls(x, dy, r - 2f);   // 링 양옆 벽 (빈틈 없음)
        }
    }

    // ───────── 새 규칙 ─────────

    // 링 양옆을 화면 끝까지 흰 벽으로 막음 (half = 가운데 열린 반폭)
    void SideWalls(float x, float dy, float half)
    {
        for (int side = 0; side < 2; side++)
        {
            float inner = side == 0 ? x - half : x + half;
            float outer = side == 0 ? -halfWidth - 60f : halfWidth + 60f;
            float w = Mathf.Abs(outer - inner);
            Ob wo = NewOb(Kind.Wall, (inner + outer) * 0.5f);
            wo.y += dy; wo.w = w; wo.h = 22f; wo.points = 0;
            wo.core = Arm(wo.rt, 90f, w, wo.h, -1, false);
        }
    }

    // 1. 링 문: 벽에 링 하나만 뚫려 있음. 가운데 큰 다이아(+10)가 미끼
    void RingGate()
    {
        float x = Random.Range(-100f, 100f), r = 66f;
        SmallRing(x, 0f, r, elapsed > 30f ? 2 : 1, Spin(40f, 60f)).points = 20;
        SideWalls(x, 0f, r - 2f);
        MakeGem(x, 0f, true);
    }

    // 3. 십자가 문: 벽 가운데서 십자가가 돎. 내 색 팔 쪽으로 빠져나가야 함
    void CrossGate()
    {
        float x = Random.Range(-80f, 80f), len = 82f;
        Ob o = NewOb(Kind.Cross, x);
        o.armLen = len; o.thick = 22f; o.points = 20;
        int other = Other();
        o.segs = new[] { expected, other, expected, other };
        o.rotSpeed = Spin(45f, 70f); o.rot = Random.Range(0f, 90f);
        for (int k = 0; k < 4; k++) { Graphic img = Arm(o.rt, k * 90f, len, 22f, o.segs[k], true); if (k == 0) o.core = img; }
        Hub(o.rt);
        SideWalls(x, 0f, len + 2f);
    }

    // 7. 색 고르기 갈림길: 왼쪽/오른쪽 전환선 중 하나를 골라 지나가면, 뒤의 줄에서 고른 색 칸으로 가야 함
    float ForkStep() { return Mathf.Max(270f, speed * 0.75f); }

    void Fork()
    {
        int a = Other();
        int b = 3 - a - expected;                      // 남은 색 (a, b, 지금 색 모두 다름)
        float st = ForkStep();
        for (int side = 0; side < 2; side++)
        {
            Ob o = NewOb(Kind.Bar, (side == 0 ? -1f : 1f) * (halfWidth * 0.5f + 10f));
            o.color = side == 0 ? a : b;
            o.w = halfWidth + 20f; o.h = 22f;
            o.core = Arm(o.rt, 90f, o.w, 3f, o.color, false);
            SwitchDots(o, -1, 1);
        }
        // 고른 색 칸은 반대쪽에 있을 수도 있음. 가운데는 원래 색이라 둘 다 위험
        bool swap = Random.value < 0.5f;
        MakeRow(swap ? new[] { b, expected, a } : new[] { a, expected, b }, st, false);
        Float("choose", new Vector2(0f, 380f), Color.white, 20f, 1f, 0f);
        Bar(st * 2f);                                  // 다시 정해진 색으로 (뒤 장애물 기준)
    }

    // 8. 색이 돌아가는 줄: 내 색 칸이 0.8초마다 옆으로 옮겨 감 → 따라가야 함
    void SpinRowPattern()
    {
        int[] perm = { expected, Other(), 0 };
        perm[2] = 3 - perm[0] - perm[1];
        for (int i = 2; i > 0; i--) { int j = Random.Range(0, i + 1); int t = perm[i]; perm[i] = perm[j]; perm[j] = t; }
        SpinRow sr = new SpinRow { perm = perm, period = Mathf.Lerp(0.9f, 0.65f, elapsed / 90f), t0 = elapsed };
        sr.blocks = MakeRow(perm, 0f, true);
        sr.edges = new[] { -halfWidth, -halfWidth + 160f, halfWidth - 160f, halfWidth };
        sr.line = sr.blocks[0].core as NeonLine;
        spinRows.Add(sr);
    }

    void UpdateSpinRows()
    {
        for (int i = spinRows.Count - 1; i >= 0; i--)
        {
            SpinRow sr = spinRows[i];
            if (sr.blocks[0].rt == null || sr.blocks[0].scored) { spinRows.RemoveAt(i); continue; }
            int st = Mathf.FloorToInt((elapsed - sr.t0) / sr.period);
            if (st == sr.step) continue;
            sr.step = st;
            int[] cols = new int[3];
            for (int k = 0; k < 3; k++) { cols[k] = sr.perm[(k + st) % 3]; sr.blocks[k].color = cols[k]; sr.blocks[k].matched = false; }
            if (sr.line != null)
            {
                List<Vector2> pts; List<Color> cl;
                RowLine(sr.blocks[0].x, sr.edges, cols, out pts, out cl);
                sr.line.SetLine(pts, cl, false);
            }
        }
    }

    // 14. 셔터: 왼쪽 반, 오른쪽 반 막대가 번갈아 켜졌다 꺼짐. 닿는 순간 꺼진 쪽에 있어야 함
    void Shutter()
    {
        int a = Other(), b = 3 - a - expected;
        float freq = Mathf.Lerp(0.8f, 1.1f, elapsed / 90f);
        for (int side = 0; side < 2; side++)
        {
            Ob o = NewOb(Kind.Slider, (side == 0 ? -1f : 1f) * (halfWidth * 0.5f + 20f));
            o.color = side == 0 ? a : b;
            o.w = halfWidth + 40f; o.h = 22f; o.points = side == 0 ? 15 : 0;
            o.blink = freq; o.blinkPhase = side == 0 ? 0f : Mathf.PI;
            o.core = Arm(o.rt, 90f, o.w, o.h, o.color, false);
        }
    }

    // 15. 레이저: 내 위치에 세로 경고선이 깜빡이고, 잠시 후 레이저가 켜짐 → 옆으로 비켜야 함
    void LaserPattern()
    {
        AddLaser(Mathf.Clamp(playerX, -halfWidth + 30f, halfWidth - 30f), 0f);
        if (elapsed > 35f) AddLaser(Mathf.Clamp(playerX + (playerX > 0f ? -150f : 150f), -halfWidth + 30f, halfWidth - 30f), -0.45f);
    }

    void AddLaser(float x, float t)
    {
        NeonLine l = MakeLine(gateLayer, new List<Vector2> { new Vector2(x, -470f), new Vector2(x, 470f) },
                              new List<Color> { new Color(1f, 0.35f, 0.45f), new Color(1f, 0.35f, 0.45f) }, false);
        l.color = new Color(1f, 1f, 1f, 0f);
        lasers.Add(new Laser { x = x, t = t, line = l });
    }

    // 레이저에 맞으면 true
    bool UpdateLasers(float dt)
    {
        for (int i = lasers.Count - 1; i >= 0; i--)
        {
            Laser l = lasers[i];
            l.t += dt;
            if (l.t < 0f) continue;
            if (l.t < LaserWarn)
            {
                // 경고: 점점 빠르게 깜빡임
                float blink = Mathf.Sin(l.t * Mathf.Lerp(12f, 40f, l.t / LaserWarn));
                l.line.color = new Color(1f, 1f, 1f, blink > 0f ? 0.25f : 0.08f);
            }
            else if (l.t < LaserWarn + LaserOn)
            {
                l.line.color = Color.white;
                if (Mathf.Abs(playerX - l.x) < 7f + playerRadius * 0.85f)
                {
                    if (shieldOn) { shieldOn = false; l.t = LaserWarn + LaserOn; UpdateVisuals(); Float("shield!", new Vector2(playerX, playerY + 70f), new Color(0.5f, 1f, 0.8f), 24f, 0.8f, 50f); continue; }
                    running = false; down = false; flashA = 0.35f;
                    Float("laser", new Vector2(playerX, playerY + 70f), Color.white, 22f, 1.2f, 40f);
                    ScoreManager.Instance.GameOver("laser", elapsed);
                    return true;
                }
            }
            else
            {
                Destroy(l.line.gameObject);
                lasers.RemoveAt(i);
            }
        }
        return false;
    }

    // 세 칸 줄 (칸 색 직접 지정). 160 / 가운데 / 160 너비, 하나의 선으로 그림
    Ob[] MakeRow(int[] slot, float dy, bool equal)
    {
        float[] edges = { -halfWidth, -halfWidth + 160f, halfWidth - 160f, halfWidth };
        Ob[] blocks = new Ob[3];
        for (int i = 0; i < 3; i++)
        {
            float extraL = i == 0 ? 80f : 0f, extraR = i == 2 ? 80f : 0f;
            float l = edges[i] - extraL, r = edges[i + 1] + extraR;
            Ob o = NewOb(Kind.Slider, (l + r) * 0.5f);
            o.y += dy; o.color = slot[i];
            o.w = r - l - 4f; o.h = 22f; o.points = i == 0 ? 15 : 0;
            blocks[i] = o;
        }
        List<Vector2> pts; List<Color> cols;
        RowLine(blocks[0].x, edges, slot, out pts, out cols);
        blocks[0].core = MakeLine(blocks[0].rt, pts, cols, false);
        return blocks;
    }

    void RowLine(float firstX, float[] edges, int[] slot, out List<Vector2> pts, out List<Color> cols)
    {
        pts = new List<Vector2>(); cols = new List<Color>();
        float blend = 14f;
        for (float px = -halfWidth - 80f; px <= halfWidth + 80.1f; px += 6f)
        {
            Color col = LineColor(slot[0]);
            for (int b = 1; b < 3; b++)
            {
                float t = Mathf.InverseLerp(edges[b] - blend, edges[b] + blend, px);
                if (t > 0f) col = Color.Lerp(col, LineColor(slot[b]), Mathf.SmoothStep(0f, 1f, t));
            }
            pts.Add(new Vector2(px - firstX, 0f)); cols.Add(col);
        }
    }

    void Ring(bool breathing)
    {
        Ob o = NewOb(Kind.Ring, Random.Range(-40f, 40f));
        o.r = Random.Range(70f, 80f); o.thick = 22f; o.points = 15;
        o.segs = new int[8];
        for (int k = 0; k < 8; k++) o.segs[k] = expected;
        int b = Random.Range(0, 8);
        o.segs[b] = Other();
        if (elapsed > 20f) o.segs[(b + 4) % 8] = Other();   // 나중엔 맞은편에 하나 더 (가운데를 지나면 위험, 옆으로 비켜 지나감)
        o.rotSpeed = Spin(30f, 45f); o.rot = Random.Range(0f, 360f);
        if (breathing)
        {
            // 숨 쉬는 링: 커졌다 작아지며 돎. 다른 색 원호가 두 개 (서로 90도)
            o.segs[(b + 2) % 8] = Other();
            o.r0 = o.r; o.pulse = 0.2f; o.phase = Random.Range(0f, 6.28f);
            o.rotSpeed = Spin(45f, 70f); o.points = 20;
        }
        BuildRing(o);
    }

    // 십자가 하나를 한쪽에 둠: 반대쪽은 넓게 비어 있음. 내 색 팔은 뚫고 지나가도 됨
    void Cross() { Cross(Random.value < 0.5f ? -1f : 1f, 0f); }

    // 십자가 지그재그: 왼쪽 위 → 오른쪽 → 왼쪽 아래 처럼 번갈아 나와서 좌우로 계속 비켜 가야 함
    void CrossZigzag()
    {
        float side = Random.value < 0.5f ? -1f : 1f;
        float step = Mathf.Max(210f, speed * 0.6f);   // 십자가 사이 최소 0.6초
        int n = elapsed > 35f ? 4 : 3;
        for (int i = 0; i < n; i++) Cross(i % 2 == 0 ? side : -side, i * step);
    }

    void Cross(float side, float dy)
    {
        float len = 78f, thick = 22f;
        Ob o = NewOb(Kind.Cross, side * Random.Range(90f, 120f));
        o.y += dy;
        o.armLen = len; o.thick = thick; o.points = 15;
        int other = Other();
        o.segs = new[] { expected, other, expected, other };
        o.rotSpeed = Spin(50f, 80f); o.rot = Random.Range(0f, 90f);
        for (int k = 0; k < 4; k++) { Graphic img = Arm(o.rt, k * 90f, len, thick, o.segs[k], true); if (k == 0) o.core = img; }
        Hub(o.rt);
    }

    // 풍차: 내 색 팔과 다른 색 팔. 천천히 돎. 다른 색 팔이 없는 쪽으로 비켜 감
    void Windmill()
    {
        Ob o = NewOb(Kind.Windmill, 0f);
        o.armLen = 190f; o.thick = 22f; o.points = 15;
        o.segs = new[] { expected, Other() };
        o.rotSpeed = Spin(30f, 45f); o.rot = Random.Range(0f, 180f);
        for (int k = 0; k < 2; k++) { Graphic img = Arm(o.rt, k * 180f, o.armLen, o.thick, o.segs[k], true); if (k == 0) o.core = img; }
        Hub(o.rt);
    }

    // 가운데를 중심으로 톱니 세 개가 돎
    void Orbiter()
    {
        Ob o = NewOb(Kind.Orbiter, Random.Range(-70f, 70f));
        o.armLen = 85f; o.r = 16f; o.thick = 16f;
        o.segs = new[] { 0, 0, 0 };
        o.rotSpeed = Spin(90f, 130f);
        // 희미한 궤도
        RectTransform path = NewRect("Path", o.rt, false);
        path.sizeDelta = Vector2.one * (o.armLen / NeonArt.RingAt * 2f);
        Image pi = path.gameObject.AddComponent<Image>();
        pi.sprite = NeonArt.RingCore; pi.color = new Color(1f, 1f, 1f, 0.12f); pi.raycastTarget = false;
        for (int k = 0; k < 3; k++)
        {
            RectTransform s = NewRect("Saw", o.rt, false);
            s.anchoredPosition = Dir(k * 120f) * o.armLen;
            SawVisual(s, o.r);
        }
        o.core = pi;
    }

    void Saw(bool moving)
    {
        float x = Random.Range(-halfWidth + 60f, halfWidth - 60f);
        if (Mathf.Abs(x - playerX) > 120f && Random.value < 0.5f) x = Mathf.Clamp(playerX, -halfWidth + 60f, halfWidth - 60f);
        Ob o = NewOb(Kind.Saw, x);
        o.r = 34f; o.rotSpeed = -240f;
        if (moving) { o.amp = Mathf.Min(120f, halfWidth - 40f - Mathf.Abs(x)); o.freq = 0.45f; o.phase = Random.Range(0f, 6.28f); }
        o.core = SawVisual(o.rt, o.r);
    }

    Image SawVisual(RectTransform parent, float r)
    {
        RectTransform g = NewRect("Glow", parent, false);
        g.sizeDelta = Vector2.one * r * 3.4f;
        Image gi = g.gameObject.AddComponent<Image>();
        gi.sprite = NeonArt.Glow; gi.color = new Color(1f, 0.95f, 1f, 0.3f); gi.raycastTarget = false;
        RectTransform b = NewRect("Body", parent, false);
        b.sizeDelta = Vector2.one * r * 2.3f;
        Image bi = b.gameObject.AddComponent<Image>();
        bi.sprite = NeonArt.Saw; bi.color = new Color(1f, 0.95f, 0.98f); bi.raycastTarget = false;
        return bi;
    }

    void Hub(RectTransform parent)
    {
        RectTransform h = NewRect("Hub", parent, false);
        h.sizeDelta = new Vector2(16f, 16f);
        Image img = h.gameObject.AddComponent<Image>();
        img.sprite = NeonArt.Disc; img.color = new Color(1f, 1f, 1f, 0.8f); img.raycastTarget = false;
    }

    void Walls(bool moving)
    {
        float gapW = Mathf.Lerp(170f, 120f, elapsed / 60f);
        float gx = Random.Range(-halfWidth + gapW * 0.5f + 20f, halfWidth - gapW * 0.5f - 20f);
        float amp = moving ? Mathf.Min(70f, halfWidth - gapW * 0.5f - 20f - Mathf.Abs(gx)) : 0f;
        float phase = Random.Range(0f, 6.28f);
        for (int side = 0; side < 2; side++)
        {
            float w = 600f;
            Ob o = NewOb(Kind.Wall, side == 0 ? gx - gapW * 0.5f - w * 0.5f : gx + gapW * 0.5f + w * 0.5f);
            o.w = w; o.h = 22f; o.amp = amp; o.freq = 0.4f; o.phase = phase;
            o.core = Arm(o.rt, 90f, w, 3.5f, -1, false);     // 흰 네온 선 (틈만 비어 있음)
        }
        Ob gem = MakeGem(gx, 0f);
        gem.amp = amp; gem.freq = 0.4f; gem.phase = phase;
    }

    void Gems()
    {
        float x = Random.Range(-halfWidth + 50f, halfWidth - 50f);
        float bend = Random.Range(-60f, 60f);
        for (int i = 0; i < 5; i++) MakeGem(Mathf.Clamp(x + bend * i / 4f, -halfWidth + 30f, halfWidth - 30f), i * 38f);
    }

    Ob MakeGem(float x, float dy) { return MakeGem(x, dy, false); }

    // big = 위험한 곳 한가운데 놓인 미끼 다이아 (+10)
    Ob MakeGem(float x, float dy, bool big)
    {
        Ob g = NewOb(Kind.Gem, x);
        g.y += dy; g.r = big ? 13f : 9f; g.points = big ? 10 : 3;
        RectTransform gl = NewRect("Glow", g.rt, false);
        gl.sizeDelta = Vector2.one * (big ? 70f : 46f);
        Image gi = gl.gameObject.AddComponent<Image>();
        gi.sprite = NeonArt.Glow; gi.color = new Color(0.6f, 0.95f, 1f, 0.6f); gi.raycastTarget = false;
        RectTransform b = NewRect("Body", g.rt, false);
        b.sizeDelta = Vector2.one * (big ? 20f : 13f); b.localEulerAngles = new Vector3(0, 0, 45f);
        g.core = b.gameObject.AddComponent<Image>();
        g.core.color = new Color(0.75f, 0.97f, 1f); g.core.raycastTarget = false;
        return g;
    }

    // ───────── 안내 (초반에만, 하나에 한 번, 작고 흐리게) ─────────
    void Hint()
    {
        if (revived || elapsed > tutorialSeconds) return;
        foreach (Ob o in obs)
        {
            if (o.scored || o.harmless || hinted.Contains(o) || o.kind == Kind.Gem) continue;
            float d = o.y - playerY;
            if (d < 140f || d > 320f) continue;
            string msg = null;
            if (o.kind == Kind.Bar) msg = "cross to shift color";
            else if (o.kind == Kind.Ring) msg = "avoid other colors";
            else if (o.kind == Kind.Slider && o.color == expected && o.w < 200f) msg = "go to your color";
            else if (o.kind == Kind.Saw && Mathf.Abs(o.x - playerX) < o.r + playerRadius + 8f) msg = "dodge!";
            else if (o.kind == Kind.Wall && o.x < 0f) msg = "find the gap";
            hinted.Add(o);
            if (msg == null) continue;
            Float(msg, new Vector2(playerX, playerY + 90f), new Color(1f, 1f, 1f, 0.7f), 18f, 0.9f, 25f);
            return;
        }
    }

    // ───────── 효과 ─────────
    void AnimateFx(float udt)
    {
        if (slowmo > 0f)
        {
            slowmo -= udt;
            if (running && Time.timeScale > 0f) Time.timeScale = slowmo > 0f ? 0.35f : 1f;   // 일시정지·게임오버 중엔 건드리지 않음
        }
        if (comboText != null && comboTimer > 0f)
        {
            comboTimer -= udt;
            comboText.alpha = Mathf.Clamp01(comboTimer * 1.5f);
            comboText.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, comboTimer - 1.1f) * 1.5f);
        }
        punch = Mathf.Lerp(punch, 1f, 1f - Mathf.Exp(-14f * udt));
        // 화면 흔들림 (아슬아슬, 피버)
        if (shake > 0f) { shake -= udt; gateLayer.anchoredPosition = Random.insideUnitCircle * 9f * Mathf.Clamp01(shake * 4f); }
        else gateLayer.anchoredPosition = Vector2.zero;
        float pulse = fever > 0f ? 1.15f + 0.1f * Mathf.Sin(Time.unscaledTime * 18f) : 1f;   // 피버 중엔 두근두근
        if (player != null) player.localScale = Vector3.one * punch * pulse;
        if (shieldRing != null && shieldRing.enabled) shieldRing.rectTransform.localEulerAngles += new Vector3(0, 0, 90f * udt);
        if (flashA > 0f) { flashA = Mathf.Max(0f, flashA - udt * 2.2f); flash.color = new Color(1f, 1f, 1f, flashA); }

        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            Floater f = floaters[i];
            f.life -= udt;
            if (f.life <= 0f) { Destroy(f.t.gameObject); floaters.RemoveAt(i); continue; }
            float t = 1f - f.life / f.max;
            f.t.rectTransform.anchoredPosition = f.start + Vector2.up * (f.rise * (1f - (1f - t) * (1f - t)));
            f.t.alpha = (t < 0.15f ? t / 0.15f : 1f) * Mathf.Clamp01(f.life / (f.max * 0.4f));
        }
    }

    void Trail(float dt)
    {
        trailTimer -= dt;
        if (trailTimer <= 0f)
        {
            trailTimer = 0.02f;
            RectTransform rt = NewRect("Trail", gateLayer, false);
            rt.sizeDelta = new Vector2(28f, 28f);
            rt.anchoredPosition = new Vector2(playerX, playerY - 8f);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = NeonArt.Glow; img.raycastTarget = false; img.color = Soft(Colors[colorIdx], 0.5f);
            trail.Add(new Dot { rt = rt, img = img, life = 0.35f });
        }
        float fall = countdown > 0f ? startSpeed * 0.5f : speed * 0.6f;
        for (int i = trail.Count - 1; i >= 0; i--)
        {
            Dot d = trail[i];
            d.life -= dt;
            if (d.life <= 0f) { Destroy(d.rt.gameObject); trail.RemoveAt(i); continue; }
            d.rt.anchoredPosition += Vector2.down * fall * dt;
            float t = d.life / 0.35f;
            Color col = d.img.color; col.a = 0.45f * t; d.img.color = col;
            d.rt.localScale = Vector3.one * (0.4f + 0.6f * t);
        }
    }

    void Praise1(string word)
    {
        if (comboText == null) return;
        comboText.text = word; comboText.color = Color.white; comboTimer = 1.4f;
    }

    void Float(string text, Vector2 pos, Color color, float size, float life, float rise)
    {
        RectTransform rt = NewRect("Float", fxLayer, false);
        rt.sizeDelta = new Vector2(320f, 50f);
        rt.anchoredPosition = pos;
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = color;
        t.fontStyle = FontStyles.Italic; t.characterSpacing = 2f;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false; t.alpha = 0f;
        floaters.Add(new Floater { t = t, life = life, max = life, rise = rise, start = pos });
    }

    // ───────── 조작 ─────────
    public void OnPointerDown(PointerEventData e)
    {
        if (!running) return;
        down = true; moved = false;
        downPos = lastPos = e.position;
        downTime = Time.unscaledTime;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!down || !running) return;
        Vector2 delta = e.position - lastPos;
        lastPos = e.position;
        playerX = Mathf.Clamp(playerX + delta.x / scale * dragSensitivity, -halfWidth + playerRadius + 6f, halfWidth - playerRadius - 6f);
        if ((e.position - downPos).magnitude > Screen.height * 0.015f) moved = true;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!down) return;
        down = false;
        if (!running) return;

    }

    void ChangeColor() { colorIdx = (colorIdx + 1) % Colors.Length; punch = 1.35f; UpdateVisuals(); }

    void UpdateVisuals()
    {
        Color c = Colors[colorIdx];
        if (playerImage != null) { Color sc = Soft(c, 0.5f); playerImage.color = new Color(sc.r, sc.g, sc.b, 0.6f); }
        if (core != null) core.color = Color.white;                // 공 가운데 원은 흰색
        if (shieldRing != null) shieldRing.enabled = shieldOn;
    }
}
