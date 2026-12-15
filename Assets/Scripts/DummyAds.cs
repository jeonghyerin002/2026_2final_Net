using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 가짜 광고 네트워크 하나
[Serializable]
public class DummyNetwork
{
    public string name = "Network";
    public float eCPM = 10f;                 // 노출 1000번당 예상 수익 ($)
    [Range(0f, 1f)] public float fillRate = 0.5f; // 요청했을 때 광고가 채워질 확률
}

// 실제 광고 SDK 와 같은 순서(로드 → 준비 → 표시 → 닫힘 콜백)로 동작하는 더미 광고
// 게임 쪽 호출: DummyAds.Instance.ShowInterstitial(Reload);
public class DummyAds : MonoBehaviour
{
    public static DummyAds Instance { get; private set; }

    [Header("메디에이션")]
    public List<DummyNetwork> networks = new List<DummyNetwork>
    {
        new DummyNetwork { name = "Network A", eCPM = 10f, fillRate = 0.5f },
        new DummyNetwork { name = "Network B", eCPM = 9f,  fillRate = 0.6f },
        new DummyNetwork { name = "Network C", eCPM = 7f,  fillRate = 0.8f },
    };
    public bool useBidding = false;   // 꺼짐: 워터폴, 켜짐: 비딩
    public bool noFill = false;       // 켜면 항상 광고 없음 (실습 8)
    public float askSeconds = 0.5f;   // 네트워크 하나에 묻는 시간. 비딩은 동시에 묻으므로 한 번만
    public float retrySeconds = 2f;   // No Fill 뒤 다시 요청할 때까지

    [Header("광고 길이 (초)")]
    public float interstitialSeconds = 3f;
    public float rewardedSeconds = 5f;

    [Header("표시")]
    [Tooltip("비워 두면 기본 폰트. 웹 빌드에서 한글을 쓰려면 한글 TTF 를 넣고 아래 문구를 바꾸세요.")]
    public Font font;
    public string interstitialText = "AD";
    public string rewardedText = "REWARD AD";
    public string finishedText = "AD FINISHED";

    public int Impressions { get; private set; }
    public float Revenue { get; private set; }

    // 미리 받아 둔 광고
    DummyNetwork interAd, rewardAd;
    float interPrice, rewardPrice;
    bool interLoading, rewardLoading;

    // Pick 결과
    int asked;
    float pickedPrice;

    // 표시 상태
    bool showing, closed, canClose;
    float savedTimeScale = 1f;

    // 화면
    GameObject overlay, closeButton;
    Text label;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject); // 씬을 다시 불러도 미리 받은 광고가 남도록
        BuildOverlay();
    }

    void Start()
    {
        if (Instance != this) return;
        LoadInterstitial();
        LoadRewarded();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ───────── 로드 ─────────

    public void LoadInterstitial()
    {
        if (interLoading || interAd != null) return;
        StartCoroutine(Load(false));
    }

    public void LoadRewarded()
    {
        if (rewardLoading || rewardAd != null) return;
        StartCoroutine(Load(true));
    }

    public bool IsInterstitialReady() { return interAd != null && !showing; }
    public bool IsRewardedReady() { return rewardAd != null && !showing; }

    IEnumerator Load(bool rewarded)
    {
        string kind = rewarded ? "Rewarded" : "Interstitial";
        if (rewarded) rewardLoading = true; else interLoading = true;

        DummyNetwork ad = null;
        while (ad == null)
        {
            Debug.Log(kind + " 로드 요청 (" + (useBidding ? "비딩" : "워터폴") + ")");
            ad = Pick(true);
            float wait = useBidding ? askSeconds : askSeconds * asked;
            yield return new WaitForSecondsRealtime(wait); // timeScale 이 0 이어도 진행

            if (ad == null)
            {
                Debug.Log(kind + " load failed (no fill). " + retrySeconds + "초 뒤 다시 시도");
                yield return new WaitForSecondsRealtime(retrySeconds);
            }
        }

        if (rewarded) { rewardAd = ad; rewardPrice = pickedPrice; rewardLoading = false; }
        else { interAd = ad; interPrice = pickedPrice; interLoading = false; }
        Debug.Log(kind + " loaded: " + ad.name);
    }

    // 워터폴: 위에서부터 묻고 처음 채운 곳에서 멈춤
    // 비딩: 전부 묻고 가장 비싼 곳
    DummyNetwork Pick(bool log)
    {
        DummyNetwork winner = null; asked = 0; pickedPrice = 0f;
        foreach (DummyNetwork n in networks)
        {
            asked++;
            bool filled = !noFill && UnityEngine.Random.value < n.fillRate;
            float price = n.eCPM * UnityEngine.Random.Range(0.5f, 1.5f); // 같은 네트워크도 요청마다 값이 다름
            if (log) Debug.Log("    " + n.name + (filled ? " : $" + price.ToString("F1") : " : 광고 없음"));
            if (!filled) continue;
            if (price > pickedPrice || !useBidding) { winner = n; pickedPrice = price; }
            if (!useBidding) break;
        }
        return winner;
    }

    // ───────── 표시 ─────────

    // 광고가 없으면 바로 onClosed 를 불러 게임이 멈추지 않게 함
    public void ShowInterstitial(Action onClosed)
    {
        if (!IsInterstitialReady())
        {
            Debug.Log("Interstitial 표시 실패: 준비된 광고 없음 → 광고 없이 진행");
            LoadInterstitial();
            onClosed?.Invoke();
            return;
        }
        DummyNetwork ad = interAd; float price = interPrice; interAd = null;
        StartCoroutine(Play(ad, price, interstitialSeconds, false, earned => onClosed?.Invoke()));
    }

    public void ShowRewarded(Action<bool> onClosed)
    {
        if (!IsRewardedReady())
        {
            Debug.Log("Rewarded 표시 실패: 준비된 광고 없음");
            LoadRewarded();
            onClosed?.Invoke(false);
            return;
        }
        DummyNetwork ad = rewardAd; float price = rewardPrice; rewardAd = null;
        StartCoroutine(Play(ad, price, rewardedSeconds, true, onClosed));
    }

    IEnumerator Play(DummyNetwork ad, float price, float seconds, bool rewarded, Action<bool> onClosed)
    {
        if (EventSystem.current == null)
            Debug.LogWarning("씬에 EventSystem 이 없어 광고의 X 버튼을 누를 수 없습니다.");

        Impressions++; Revenue += price / 1000f;
        Debug.Log("노출 " + Impressions + "회, 누적 예상 수익 $" + Revenue.ToString("F4"));

        Pause(true);
        showing = true; closed = false; canClose = rewarded; // 보상형은 중간에 닫을 수 있음 (보상 없음)
        overlay.SetActive(true);

        while (seconds > 0f && !closed)
        {
            label.text = (rewarded ? rewardedText : interstitialText) + "\n" + Mathf.CeilToInt(seconds) + "\n\n" + ad.name;
            closeButton.SetActive(canClose);
            seconds -= Time.unscaledDeltaTime;
            yield return null;
        }

        bool earned = !closed; // 끝까지 봤는가
        label.text = finishedText + "\n\n" + ad.name;
        canClose = true; closeButton.SetActive(true);
        while (!closed) yield return null; // X 를 기다림

        overlay.SetActive(false);
        showing = false;
        Pause(false);

        if (rewarded) LoadRewarded(); else LoadInterstitial(); // 다음 광고를 미리 받음
        onClosed?.Invoke(earned);
    }

    void Pause(bool on)
    {
        if (on)
        {
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }
        else
        {
            Time.timeScale = savedTimeScale;
            AudioListener.pause = false;
        }
    }

    // ───────── 광고 화면 (런타임 생성) ─────────

    void BuildOverlay()
    {
        Font f = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        overlay = new GameObject("DummyAdOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // 게임 UI 보다 위
        CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(480, 854);
        scaler.matchWidthOrHeight = 0.5f;

        // 남색 배경: 화면 전체를 덮고 뒤쪽 버튼 클릭을 막음
        RectTransform bg = NewRect("Background", overlay.transform);
        Stretch(bg);
        bg.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.11f, 0.18f, 1f);

        RectTransform lt = NewRect("Label", bg);
        Stretch(lt);
        label = lt.gameObject.AddComponent<Text>();
        label.font = f; label.fontSize = 40; label.color = Color.white;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;

        RectTransform cb = NewRect("CloseButton", bg);
        cb.anchorMin = cb.anchorMax = cb.pivot = new Vector2(1f, 1f);
        cb.sizeDelta = new Vector2(70f, 70f);
        cb.anchoredPosition = new Vector2(-15f, -15f);
        cb.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.24f, 0.32f, 1f);
        Button btn = cb.gameObject.AddComponent<Button>();
        btn.onClick.AddListener(() => { if (canClose) closed = true; });

        RectTransform xt = NewRect("X", cb);
        Stretch(xt);
        Text x = xt.gameObject.AddComponent<Text>();
        x.font = f; x.fontSize = 40; x.color = Color.white; x.text = "X";
        x.alignment = TextAnchor.MiddleCenter; x.raycastTarget = false;
        closeButton = cb.gameObject;

        overlay.SetActive(false);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    // ───────── 실습 10, 11 용: 컴포넌트 이름 우클릭 → 100회 시뮬레이션 ─────────

    [ContextMenu("100회 시뮬레이션")]
    void Simulate100()
    {
        int filled = 0; float sumPrice = 0f, sumWait = 0f;
        for (int i = 0; i < 100; i++)
        {
            DummyNetwork ad = Pick(false);
            sumWait += useBidding ? askSeconds : askSeconds * asked;
            if (ad != null) { filled++; sumPrice += pickedPrice; }
        }
        float avg = filled > 0 ? sumPrice / filled : 0f;
        Debug.Log("[" + (useBidding ? "비딩" : "워터폴") + "] 100회 요청: 채움 " + filled + "회, 평균 eCPM $" + avg.ToString("F2")
                  + ", 예상 수익 $" + (sumPrice / 1000f).ToString("F4") + ", 평균 대기 " + (sumWait / 100f).ToString("F2") + "초");
    }
}
