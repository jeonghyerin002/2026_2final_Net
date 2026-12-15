using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

// Login 씬에만 두는 오브젝트 (10강). Uid, IdToken, Name, Logout 은 static 이라 다른 씬에서도 씀
public class AuthManager : MonoBehaviour
{
    public string apiKey;                 // 웹 API 키 (AIza 로 시작)
    public TMP_Text statusText;           // Login 씬의 상태 글자
    public string menuSceneName = "Lobby";
    public string guestPrefix = "Guest ";

    public const string LoginSceneName = "Login";
    public static string Uid = "", IdToken = "", Name = "";
    static string ApiKey = "";
    bool busy;

    const string SignUpUrl = "https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=";
    const string RefreshUrl = "https://securetoken.googleapis.com/v1/token?key=";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Uid = ""; IdToken = ""; Name = ""; ApiKey = ""; }

    void Awake() { ApiKey = apiKey.Trim(); }

    public void GuestLogin() // 게스트 로그인 버튼
    {
        if (busy) return;
        if (ApiKey == "") { SetStatus("API key is empty"); return; }
        busy = true;
        SetStatus("Logging in...");
        StartCoroutine(SignIn());
    }

    public static void Logout() // refreshToken 은 남김 → 다시 누르면 같은 손님
    {
        Uid = ""; IdToken = ""; Name = "";
        Time.timeScale = 1f;
        SceneManager.LoadScene(LoginSceneName);
    }

    IEnumerator SignIn()
    {
        string saved = PlayerPrefs.GetString("refreshToken", "");
        using (UnityWebRequest req = saved == ""
            ? UnityWebRequest.Post(SignUpUrl + ApiKey, "{\"returnSecureToken\":true}", "application/json")
            : UnityWebRequest.Post(RefreshUrl + ApiKey, "grant_type=refresh_token&refresh_token=" + saved, "application/x-www-form-urlencoded"))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                PlayerPrefs.DeleteKey("refreshToken"); PlayerPrefs.Save(); // 한 번 더 누르면 새 손님
                SetStatus("Login failed. Tap again\n" + req.error);
                Debug.LogWarning("login failed " + req.error + "\n" + req.downloadHandler.text);
                busy = false;
                yield break;
            }
            AuthResponse r = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
            Uid = saved == "" ? r.localId : r.user_id;
            IdToken = saved == "" ? r.idToken : r.id_token;
            PlayerPrefs.SetString("refreshToken", saved == "" ? r.refreshToken : r.refresh_token);
            PlayerPrefs.Save();
        }
        Name = guestPrefix + Uid.Substring(0, 6);
        Debug.Log("login ok: " + Name);
        SceneManager.LoadScene(menuSceneName);
    }

    // idToken 은 1시간 유효. 저장이 401 을 받으면 ScoreSaver, AdStats 가 부름
    public static IEnumerator RefreshIdToken()
    {
        string saved = PlayerPrefs.GetString("refreshToken", "");
        if (saved == "" || ApiKey == "") yield break;
        using (UnityWebRequest req = UnityWebRequest.Post(RefreshUrl + ApiKey,
                   "grant_type=refresh_token&refresh_token=" + saved, "application/x-www-form-urlencoded"))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Debug.LogWarning("token refresh failed " + req.error); yield break; }
            AuthResponse r = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
            IdToken = r.id_token;
            PlayerPrefs.SetString("refreshToken", r.refresh_token); PlayerPrefs.Save();
            Debug.Log("token refreshed");
        }
    }

    void SetStatus(string s) { if (statusText != null) statusText.text = s; }
}

[System.Serializable]
public class AuthResponse { public string idToken, localId, refreshToken, id_token, user_id, refresh_token; }
