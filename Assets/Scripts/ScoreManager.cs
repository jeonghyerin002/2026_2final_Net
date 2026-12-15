using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// COLOR SHIFT 의 점수와 판 흐름 (Game 씬)
//  10강 : 최고 점수 서버 저장 (ScoreSaver)
//  11강 : 전면 광고 (첫 판 제외, 3판마다, 최소 90초 간격), 보상형 광고 이어하기 (한 판 1회),
//         광고가 없으면 버튼 숨김, 광고 횟수 기록 (AdStats)
//  13강 : 광고 제거 상품이면 전면 광고 끔, 이어하기 티켓으로 광고 없이 이어하기
//  14강 : game_start, game_over(점수, 생존 시간, 사망 원인), ad_show, ad_reward, ad_skip, coin_spend
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("연결")]
    public ColorShiftGame game;
    public TMP_Text scoreText;
    public TMP_Text resultText;
    public GameObject resultPanel;
    public GameObject continueAdButton;      // 이어하기 (광고)
    public GameObject continueTicketButton;  // 이어하기 (티켓)
    public TMP_Text continueTicketText;
    public GameObject pausePanel;
    public string menuSceneName = "Lobby";

    [Header("전면 광고")]
    public int adEveryNPlays = 3;
    public float adCooldown = 90f;           // 발표 시연 때는 Inspector 에서 10 정도로

    public int score;

    static int playCount;
    static float lastAdTime = -999f;
    bool isGameOver, continued, busy, leaving, paused, logged;
    string lastCause = "";
    float lastTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { playCount = 0; lastAdTime = -999f; }

    void Awake() { Instance = this; }

    void Start()
    {
        Time.timeScale = 1f;
        if (resultPanel != null) resultPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        HideContinue();
        UpdateScoreText();
        DummyAnalytics.Log("game_start");
    }

    float pop = 1f;

    void Update()
    {
        // 점수가 오를 때 살짝 커졌다가 돌아옴
        pop = Mathf.Lerp(pop, 1f, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        if (scoreText != null) scoreText.rectTransform.localScale = Vector3.one * pop;
        if (!isGameOver) return;
        bool can = !continued && !busy && !leaving;
        if (continueAdButton != null)
        {
            bool show = can && DummyAds.Instance != null && DummyAds.Instance.IsRewardedReady(); // 광고가 없으면 숨김
            if (continueAdButton.activeSelf != show) continueAdButton.SetActive(show);
        }
        if (continueTicketButton != null)
        {
            bool show = can && DummyIAP.IsReady && DummyIAP.Coins >= 1;
            if (continueTicketButton.activeSelf != show) continueTicketButton.SetActive(show);
            if (show && continueTicketText != null) continueTicketText.text = "continue  \u00b7  ticket " + DummyIAP.Coins;
        }
    }

    public void AddScore(int amount)
    {
        if (isGameOver) return;
        score += amount;
        pop = 1.2f;
        UpdateScoreText();
    }

    // ColorShiftGame 이 충돌했을 때 부름
    public void GameOver(string cause, float survivedSeconds)
    {
        isGameOver = true;
        lastCause = cause; lastTime = survivedSeconds;
        Time.timeScale = 0f;

        int best = PlayerPrefs.GetInt("best", 0);
        if (score > best)
        {
            best = score;
            PlayerPrefs.SetInt("best", best); PlayerPrefs.Save();
            if (ScoreSaver.Instance != null) ScoreSaver.Instance.Save(best);
        }
        if (resultText != null) resultText.text = "<size=32%><i><alpha=#99>game over</i></size>\n<alpha=#FF>" + score + "\n<size=28%><alpha=#88>best  " + best + "</size>";
        if (resultPanel != null) resultPanel.SetActive(true);
        if (scoreText != null) scoreText.gameObject.SetActive(false);   // 결과 화면 뒤로 겹쳐 보이지 않게
    }

    // 판이 정말 끝날 때 game_over 를 한 번만 기록 (이어하기를 하면 그 판은 계속되는 것)
    void LogGameOver(string causeIfPlaying)
    {
        if (logged) return;
        logged = true;
        string cause = isGameOver ? lastCause : causeIfPlaying;
        float t = isGameOver ? lastTime : (game != null ? game.Elapsed : 0f);
        DummyAnalytics.Log("game_over", "score", score, "survive_sec", Mathf.RoundToInt(t), "cause", cause);
    }

    // ───────── 다시하기 + 전면 광고 ─────────
    public void Restart()
    {
        if (leaving || busy) return;
        leaving = true;
        LogGameOver("restart");
        HideContinue();

        playCount++;
        bool noAds = DummyIAP.IsOwned("no_ads");
        bool enoughPlays = playCount >= 2 && playCount % adEveryNPlays == 0;  // 첫 판 제외, 3판마다
        bool enoughTime = Time.realtimeSinceStartup - lastAdTime > adCooldown;
        bool ready = DummyAds.Instance != null && DummyAds.Instance.IsInterstitialReady();
        Debug.Log(playCount + "번째 다시하기 (광고제거 " + noAds + ", 판수 " + enoughPlays + ", 시간 " + enoughTime + ", 준비 " + ready + ")");

        if (!noAds && enoughPlays && enoughTime && ready)
        {
            lastAdTime = Time.realtimeSinceStartup;
            DummyAnalytics.Log("ad_show", "kind", "interstitial");
            if (AdStats.Instance != null) AdStats.Instance.Count("interstitial");
            DummyAds.Instance.ShowInterstitial(Reload);
        }
        else Reload();
    }

    void Reload()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void GoToMenu()
    {
        if (leaving || busy) return;
        leaving = true;
        LogGameOver("quit");
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneName);
    }

    // ───────── 이어하기 (보상형 광고) ─────────
    public void ContinueWithAd()
    {
        if (continued || busy || leaving || DummyAds.Instance == null || !DummyAds.Instance.IsRewardedReady()) return;
        busy = true;
        HideContinue();
        DummyAnalytics.Log("ad_show", "kind", "rewarded");
        DummyAds.Instance.ShowRewarded(OnRewardClosed);
    }

    void OnRewardClosed(bool earned)
    {
        if (earned) DummyAnalytics.Log("ad_reward", "reward", "continue");
        else DummyAnalytics.Log("ad_skip", "kind", "rewarded");        // 이탈
        if (this == null) return;
        busy = false;
        if (!earned) return;                              // 중간에 닫으면 보상 없음, 버튼은 다시 보임
        if (AdStats.Instance != null) AdStats.Instance.Count("rewarded");
        DoContinue();
    }

    // ───────── 이어하기 (티켓, 광고 없이) ─────────
    public void ContinueWithTicket()
    {
        if (continued || busy || leaving) return;
        busy = true;
        HideContinue();
        DummyIAP.Spend(1, OnTicketSpent);
    }

    void OnTicketSpent(bool ok)
    {
        if (this == null) return;
        busy = false;
        if (!ok) return;
        DummyAnalytics.Log("coin_spend", "amount", 1, "where", "continue");
        DoContinue();
    }

    void DoContinue()
    {
        continued = true;                                 // 한 판에 한 번
        isGameOver = false;
        HideContinue();
        if (resultPanel != null) resultPanel.SetActive(false);
        if (scoreText != null) scoreText.gameObject.SetActive(true);
        Time.timeScale = 1f;
        if (game != null) game.Revive();
    }

    // ───────── 일시정지 ─────────
    public void TogglePause()
    {
        if (isGameOver || leaving || busy) return;
        paused = !paused;
        Time.timeScale = paused ? 0f : 1f;
        if (pausePanel != null) pausePanel.SetActive(paused);
    }

    void HideContinue()
    {
        if (continueAdButton != null) continueAdButton.SetActive(false);
        if (continueTicketButton != null) continueTicketButton.SetActive(false);
    }

    void UpdateScoreText() { if (scoreText != null) scoreText.text = score.ToString(); }
}
