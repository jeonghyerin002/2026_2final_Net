using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Lobby 씬 (메인 메뉴): 손님 이름, BEST SCORE, PLAY, 로그아웃, 하단 배너 광고 + 데이터 추적 초기화
public class MenuUI : MonoBehaviour
{
    public TMP_Text uidText;
    public TMP_Text bestText;
    public GameObject bannerAd;            // 하단 배너. 광고 제거를 사면 숨김
    public string gameSceneName = "Game";

    void Start()
    {
        if (bestText != null) bestText.text = "best  " + PlayerPrefs.GetInt("best", 0);
        if (AuthManager.Uid == "") { uidText.text = "Not logged in (play from Login scene)"; return; }
        uidText.text = AuthManager.Name;
        DummyAnalytics.Init(AuthManager.Uid, AuthManager.IdToken); // 같은 사용자면 세션을 이어 감
    }

    void Update()
    {
        // 구매 복원이 끝난 뒤나 광고 제거를 산 직후에도 바로 반영되도록 매 프레임 확인
        if (bannerAd != null)
        {
            bool show = !DummyIAP.IsOwned("no_ads");
            if (bannerAd.activeSelf != show) bannerAd.SetActive(show);
        }
    }

    public void StartGame() { Time.timeScale = 1f; SceneManager.LoadScene(gameSceneName); } // PLAY
    public void Logout() { AuthManager.Logout(); }                                         // LOGOUT
}
