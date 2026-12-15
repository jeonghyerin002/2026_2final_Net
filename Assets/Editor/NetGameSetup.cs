#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tools > COLOR SHIFT Setup
// Login, Lobby, Game 세 씬의 UI 와 오브젝트를 만들고 스크립트, 버튼 On Click, Inspector 값까지 연결함.
// 다시 눌러도 됨 (이 창이 만든 것만 지우고 새로 만듦). 반드시 Assets/Editor 폴더에 넣을 것.
public class NetGameSetup : EditorWindow
{
    string apiKey = "", dbUrl = "";
    Font koreanFont;
    bool demoCooldown = true;

    static readonly string[] Managed = {
        "NG_Canvas", "EventSystem", "AuthManager", "MenuUI", "DummyIAP", "DummyAnalytics", "Shop",
        "DummyAds", "ScoreManager", "ScoreSaver", "AdStats", "SimpleGame"
    };

    static readonly Color BG = new Color(0.09f, 0.1f, 0.14f);
    static readonly Color Red = new Color(1f, 0.08f, 0.36f);
    static readonly Color Blue = new Color(0f, 0.62f, 1f);
    static readonly Color Yellow = new Color(1f, 0.84f, 0f);
    static readonly Color Mint = new Color(0f, 1f, 0.65f);
    static readonly Color Soft = new Color(0.85f, 0.85f, 0.95f);

    [MenuItem("Tools/COLOR SHIFT Setup")]
    static void Open() { GetWindow<NetGameSetup>("COLOR SHIFT Setup"); }

    void OnEnable()
    {
        apiKey = EditorPrefs.GetString("ng_api", "");
        dbUrl = EditorPrefs.GetString("ng_db", "");
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Firebase 웹 API 키와 Realtime Database 주소를 넣고 버튼을 누르면 Login, Lobby, Game 씬이 만들어집니다.", MessageType.Info);
        apiKey = EditorGUILayout.TextField("Web API Key", apiKey);
        dbUrl = EditorGUILayout.TextField("Database URL", dbUrl);
        koreanFont = (Font)EditorGUILayout.ObjectField("한글 TTF (선택)", koreanFont, typeof(Font), false);
        demoCooldown = EditorGUILayout.Toggle("시연용 (전면 간격 10초)", demoCooldown);
        EditorGUILayout.LabelField("  끄면 기획대로 90초");
        EditorGUILayout.Space();
        if (GUILayout.Button("씬 3개 만들기", GUILayout.Height(36))) Build();
    }

    void Build()
    {
        apiKey = apiKey.Trim();
        dbUrl = dbUrl.Trim().TrimEnd('/');
        if (apiKey == "" || dbUrl == "") { EditorUtility.DisplayDialog("COLOR SHIFT", "API 키와 Database URL 을 모두 넣어 주세요.", "확인"); return; }
        if (Resources.Load<TMP_Settings>("TMP Settings") == null)
        {
            EditorUtility.DisplayDialog("COLOR SHIFT", "TextMeshPro 기본 리소스가 없습니다.\nWindow > TextMeshPro > Import TMP Essential Resources 를 먼저 실행하세요.", "확인");
            return;
        }
        EditorPrefs.SetString("ng_api", apiKey);
        EditorPrefs.SetString("ng_db", dbUrl);
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string login = BuildScene("Login", BuildLogin);
        string lobby = BuildScene("Lobby", BuildLobby);
        string game = BuildScene("Game", BuildGame);

        EditorBuildSettings.scenes = new[] {
            new EditorBuildSettingsScene(login, true),
            new EditorBuildSettingsScene(lobby, true),
            new EditorBuildSettingsScene(game, true),
        };

        // Cloudflare 배포용 (9강): Brotli + Decompression Fallback, 세로 9:16
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.defaultWebScreenWidth = 480;
        PlayerSettings.defaultWebScreenHeight = 854;

        EditorSceneManager.OpenScene(login);
        Debug.Log("COLOR SHIFT Setup 완료: Login, Lobby, Game 씬과 Scene List, Web 압축 설정");
        EditorUtility.DisplayDialog("COLOR SHIFT", "완료! Login 씬에서 재생하세요.", "확인");
    }

    // ───────── Login ─────────
    // Rider 처럼: 로고 + 아래 "tap to start". 화면 아무 데나 누르면 게스트 시작
    void BuildLogin(Transform canvas)
    {
        Panel(canvas, "Background", BG).gameObject.AddComponent<NeonBackdrop>();
        Logo(canvas, 0, 150, 72);
        TMP_Text status = Label(canvas, "StatusText", "", 0, -330, 420, 60, 14);
        status.color = new Color(1, 1, 1, 0.5f);

        AuthManager auth = new GameObject("AuthManager").AddComponent<AuthManager>();
        auth.apiKey = apiKey;
        auth.statusText = status;
        auth.menuSceneName = "Lobby";
        auth.guestPrefix = "guest ";

        TapArea(canvas, "TapToStart", auth.GuestLogin);
        Pulse(Label(canvas, "TapText", "tap to start", 0, -220, 400, 50, 22));
    }

    // ───────── Lobby ─────────
    // 위: 작은 정보 / 가운데: 로고, best, tap to play / 아래: 얇은 상점 버튼, 로그아웃, 배너
    void BuildLobby(Transform canvas)
    {
        Panel(canvas, "Background", BG).gameObject.AddComponent<NeonBackdrop>();

        MenuUI menu = new GameObject("MenuUI").AddComponent<MenuUI>();
        DummyIAP iap = new GameObject("DummyIAP").AddComponent<DummyIAP>();
        iap.dbUrl = dbUrl;
        iap.guiFont = koreanFont;
        iap.products = new[] {
            new DummyProduct { id = "no_ads", title = "no ads", price = "3,900 KRW", type = ProductType.NonConsumable, coins = 0 },
            new DummyProduct { id = "ticket_5", title = "tickets x5", price = "1,200 KRW", type = ProductType.Consumable, coins = 5 },
        };
        new GameObject("DummyAnalytics").AddComponent<DummyAnalytics>().dbUrl = dbUrl;
        Shop shop = new GameObject("Shop").AddComponent<Shop>();

        // 가운데를 누르면 플레이 (상점 버튼보다 먼저 만들어 아래에 깔림)
        RectTransform play = Rect(canvas, "PlayArea", 0, 60, 480, 420);
        Image pa = play.gameObject.AddComponent<Image>(); pa.color = new Color(0, 0, 0, 0);
        UnityEventTools.AddPersistentListener(play.gameObject.AddComponent<Button>().onClick, menu.StartGame);

        TMP_Text uid = Label(canvas, "UidText", "", -115, 395, 220, 30, 14);
        uid.alignment = TextAlignmentOptions.Left; uid.color = new Color(1, 1, 1, 0.45f);
        TMP_Text tickets = Label(canvas, "TicketText", "", 115, 395, 220, 30, 14);
        tickets.alignment = TextAlignmentOptions.Right; tickets.color = new Color(0.6f, 0.95f, 1f, 0.8f);

        Logo(canvas, 0, 200, 64);
        TMP_Text best = Label(canvas, "BestText", "best  0", 0, 75, 300, 36, 18);
        best.color = new Color(1, 1, 1, 0.6f);
        Pulse(Label(canvas, "TapText", "tap to play", 0, -40, 400, 50, 24));

        var nBtn = Btn(canvas, "NoAdsButton", "-", -112, -190, 200, 42, shop.BuyNoAds, Red);
        var tBtn = Btn(canvas, "TicketButton", "-", 112, -190, 200, 42, shop.BuyTickets, Blue);
        TMP_Text status = Label(canvas, "StatusText", "", 0, -240, 420, 30, 14);
        status.color = new Color(1, 1, 1, 0.55f);
        var lo = TextBtn(canvas, "LogoutButton", "logout", 0, -290, 120, 34, menu.Logout, 14);
        lo.Item2.color = new Color(1, 1, 1, 0.4f);

        menu.uidText = uid;
        menu.bestText = best;
        menu.gameSceneName = "Game";
        shop.ticketText = tickets;
        shop.statusText = status;
        shop.ticketButton = tBtn.Item1; shop.ticketButtonText = tBtn.Item2;
        shop.noAdsButton = nBtn.Item1; shop.noAdsButtonText = nBtn.Item2;

        // 하단 배너 광고 (더미). 광고 제거를 사면 사라짐
        GameObject banner = new GameObject("BannerAd", typeof(RectTransform));
        banner.transform.SetParent(canvas, false);
        RectTransform brt = (RectTransform)banner.transform;
        brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(1f, 0f); brt.pivot = new Vector2(0.5f, 0f);
        brt.sizeDelta = new Vector2(0f, 56f); brt.anchoredPosition = Vector2.zero;
        banner.AddComponent<Image>().color = new Color(0.92f, 0.92f, 0.95f, 0.9f);
        TMP_Text bt = Label(brt, "Text", "ad  ·  dummy banner", 0, 0, 440, 50, 14);
        bt.color = new Color(0.25f, 0.27f, 0.33f);
        menu.bannerAd = banner;
    }

    // ───────── Game ─────────
    void BuildGame(Transform canvas)
    {
        Panel(canvas, "Background", BG).gameObject.AddComponent<NeonBackdrop>();

        RectTransform gateLayer = Stretch(canvas, "GateLayer");

        Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        RectTransform player = Rect(canvas, "Player", 0, -250, 120, 120);
        Image pImg = player.gameObject.AddComponent<Image>();
        pImg.sprite = knob; pImg.color = Red; pImg.raycastTarget = false;
        RectTransform ring = Rect(player, "ShieldRing", 0, 0, 90, 90);
        Image rImg = ring.gameObject.AddComponent<Image>();
        rImg.sprite = knob; rImg.color = new Color(0.5f, 1f, 0.8f, 0.9f); rImg.raycastTarget = false; rImg.enabled = false;

        RectTransform input = Stretch(canvas, "InputArea");
        Image inImg = input.gameObject.AddComponent<Image>();
        inImg.color = new Color(0, 0, 0, 0);
        ColorShiftGame game = input.gameObject.AddComponent<ColorShiftGame>();

        // HUD: 가운데 위 큰 숫자, 왼쪽 위 작은 일시정지 (Rider 처럼)
        TMP_Text score = Label(canvas, "ScoreText", "0", 0, 330, 300, 80, 56);
        TMP_Text combo = Label(canvas, "ComboText", "", 0, -110, 440, 70, 34);
        combo.fontStyle = FontStyles.Italic;
        combo.rectTransform.localEulerAngles = new Vector3(0, 0, 7f);
        TMP_Text hint = Label(canvas, "HintText", "", 0, 40, 300, 160, 96);

        ScoreManager sm = new GameObject("ScoreManager").AddComponent<ScoreManager>();
        var pb = TextBtn(canvas, "PauseButton", "II", -200, 392, 56, 50, sm.TogglePause, 20);
        pb.Item2.color = new Color(1, 1, 1, 0.6f);

        // 일시정지
        RectTransform pause = Panel(canvas, "PausePanel", new Color(0.01f, 0.01f, 0.03f, 0.88f));
        TMP_Text pt = Label(pause, "PausedText", "paused", 0, 120, 400, 60, 36);
        pt.fontStyle = FontStyles.Italic;
        Btn(pause, "ResumeButton", "resume", 0, 10, 200, 46, sm.TogglePause, Color.white);
        TextBtn(pause, "PauseMenuButton", "menu", 0, -60, 120, 36, sm.GoToMenu, 15).Item2.color = new Color(1, 1, 1, 0.45f);

        // 결과: 점수 크게, 이어하기 두 개는 얇은 테두리, restart 는 글자만
        RectTransform result = Panel(canvas, "ResultPanel", new Color(0.01f, 0.01f, 0.03f, 0.88f));
        TMP_Text resultText = Label(result, "ResultText", "", 0, 210, 420, 200, 84);
        var adBtn = Btn(result, "ContinueAdButton", "continue  ·  watch ad", 0, 50, 260, 44, sm.ContinueWithAd, Mint);
        var tkBtn = Btn(result, "ContinueTicketButton", "continue  ·  ticket", 0, -8, 260, 44, sm.ContinueWithTicket, Blue);
        TextBtn(result, "RestartButton", "restart", 0, -110, 260, 60, sm.Restart, 30);
        TextBtn(result, "MenuButton", "menu", 0, -180, 120, 36, sm.GoToMenu, 15).Item2.color = new Color(1, 1, 1, 0.45f);

        game.gateLayer = gateLayer;
        game.player = player;
        game.playerImage = pImg;
        game.shieldRing = rImg;
        game.comboText = combo;
        game.hintText = hint;

        sm.game = game;
        sm.scoreText = score;
        sm.resultText = resultText;
        sm.resultPanel = result.gameObject;
        sm.continueAdButton = adBtn.Item1.gameObject;
        sm.continueTicketButton = tkBtn.Item1.gameObject;
        sm.continueTicketText = tkBtn.Item2;
        sm.pausePanel = pause.gameObject;
        sm.menuSceneName = "Lobby";
        sm.adEveryNPlays = 3;
        sm.adCooldown = demoCooldown ? 10f : 90f;

        new GameObject("DummyAds").AddComponent<DummyAds>().font = koreanFont;
        new GameObject("ScoreSaver").AddComponent<ScoreSaver>().dbUrl = dbUrl;
        new GameObject("AdStats").AddComponent<AdStats>().dbUrl = dbUrl;
    }

    // ───────── 공통 ─────────

    string BuildScene(string name, Action<Transform> build)
    {
        string path = FindScene(name);
        Scene scene;
        if (path == null)
        {
            Directory.CreateDirectory("Assets/Scenes");
            path = "Assets/Scenes/" + name + ".unity";
            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }
        else scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

        foreach (GameObject root in scene.GetRootGameObjects())
            if (Array.IndexOf(Managed, root.name) >= 0) DestroyImmediate(root);

        Transform canvas = MakeCanvas();
        MakeEventSystem();
        build(canvas);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, path);
        return path;
    }

    static string FindScene(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(p) == name) return p;
        }
        return null;
    }

    static Transform MakeCanvas()
    {
        GameObject go = new GameObject("NG_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(480, 854);
        s.matchWidthOrHeight = 0.5f;
        return go.transform;
    }

    static void MakeEventSystem()
    {
        GameObject go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        Type t = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        if (t != null) { go.AddComponent(t); return; }
#endif
        go.AddComponent<StandaloneInputModule>();
    }

    static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static RectTransform Stretch(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    static RectTransform Panel(Transform parent, string name, Color color)
    {
        RectTransform rt = Stretch(parent, name);
        rt.gameObject.AddComponent<Image>().color = color;
        return rt;
    }

    static TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, float size)
    {
        RectTransform rt = Rect(parent, name, x, y, w, h);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.Normal;          // 굵게 하지 않음
        t.characterSpacing = 2f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static void Pulse(TMP_Text t) { t.gameObject.AddComponent<UiPulse>(); }

    // 로고: 소문자 기울임 두 줄
    static void Logo(Transform parent, float x, float y, float size)
    {
        TMP_Text t = Label(parent, "Logo", "color\nshift", x, y, 440, size * 2.2f, size);
        t.fontStyle = FontStyles.Italic;
        t.lineSpacing = -28f;
        t.characterSpacing = 0f;
    }

    // 화면 전체를 덮는 투명 버튼
    static void TapArea(Transform parent, string name, UnityAction onClick)
    {
        RectTransform rt = Stretch(parent, name);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0, 0, 0, 0);
        UnityEventTools.AddPersistentListener(rt.gameObject.AddComponent<Button>().onClick, onClick);
    }

    // 얇은 둥근 테두리 버튼 (Rider 풍)
    static Tuple<Button, TMP_Text> Btn(Transform parent, string name, string label, float x, float y, float w, float h, UnityAction onClick, Color color)
    {
        var r = TextBtn(parent, name, label, x, y, w, h, onClick, 15);
        r.Item1.gameObject.AddComponent<NeonGlow>().color = new Color(color.r, color.g, color.b, 0.85f);
        r.Item2.color = Color.Lerp(color, Color.white, 0.1f);
        r.Item2.enableAutoSizing = true; r.Item2.fontSizeMin = 10; r.Item2.fontSizeMax = 15;
        r.Item2.margin = new Vector4(14, 0, 14, 0);
        return r;
    }

    // 글자만 있는 버튼 (누르는 영역은 투명)
    static Tuple<Button, TMP_Text> TextBtn(Transform parent, string name, string label, float x, float y, float w, float h, UnityAction onClick, float size)
    {
        RectTransform rt = Rect(parent, name, x, y, w, h);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0, 0, 0, 0);
        Button b = rt.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        if (onClick != null) UnityEventTools.AddPersistentListener(b.onClick, onClick);

        RectTransform lt = Stretch(rt, "Text (TMP)");
        TextMeshProUGUI t = lt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = label;
        t.fontSize = size;
        t.fontStyle = FontStyles.Normal;
        t.characterSpacing = 3f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return Tuple.Create(b, (TMP_Text)t);
    }
}
#endif
