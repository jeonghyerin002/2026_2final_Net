using UnityEngine;
using UnityEngine.Networking;
using System.Collections;

// 광고를 몇 번 보여 줬는지 세어 서버에 올림. 광고 직후 씬이 바뀌어도 요청이 끊기지 않도록 DontDestroyOnLoad
public class AdStats : MonoBehaviour
{
    public string dbUrl;                  // ScoreSaver 와 같은 주소. 끝에 / 없이
    public static AdStats Instance;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        dbUrl = dbUrl.Trim().TrimEnd('/');
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    public void Count(string kind) // "interstitial" 또는 "rewarded"
    {
        int n = PlayerPrefs.GetInt("ad_" + kind, 0) + 1; // 기기에 누적
        PlayerPrefs.SetInt("ad_" + kind, n); PlayerPrefs.Save();
        if (AuthManager.Uid != "") StartCoroutine(Put(kind, n));
    }

    IEnumerator Put(string kind, int n)
    {
        bool refreshed = false;
        while (true)
        {
            string url = dbUrl + "/adstats/" + AuthManager.Uid + "/" + kind + ".json?auth=" + AuthManager.IdToken;
            using (UnityWebRequest req = UnityWebRequest.Put(url, n.ToString())) // 본문은 숫자 하나
            {
                req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();
                if (req.responseCode == 401 && !refreshed) { refreshed = true; yield return AuthManager.RefreshIdToken(); continue; }
                Debug.Log(req.result == UnityWebRequest.Result.Success ? "adstats " + kind + " = " + n : "adstats failed " + req.error);
            }
            break;
        }
    }
}
