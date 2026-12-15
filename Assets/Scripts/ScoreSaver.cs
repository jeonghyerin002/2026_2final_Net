using UnityEngine;
using UnityEngine.Networking;
using System.Collections;

// 게임 씬에 두는 오브젝트. 씬을 다시 불러도 저장 요청이 끊기지 않도록 DontDestroyOnLoad
public class ScoreSaver : MonoBehaviour
{
    public string dbUrl;                  // Realtime Database 주소. 끝에 / 없이
    public static ScoreSaver Instance;
    bool busy;                            // 저장 요청이 진행 중인가
    int pending;                          // 저장 중에 들어온 더 높은 점수 (예: 보상형 2배)

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        dbUrl = dbUrl.Trim().TrimEnd('/'); // 끝의 / 때문에 //scores 가 되는 실수 방지
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    public void Save(int score)
    {
        if (AuthManager.Uid == "") { Debug.Log("로그인 전이라 서버에 저장하지 않음"); return; }
        if (busy) { pending = Mathf.Max(pending, score); return; } // 끝나면 이어서 저장
        busy = true;
        StartCoroutine(Put(score));
    }

    string Url() { return dbUrl + "/scores/" + AuthManager.Uid + ".json?auth=" + AuthManager.IdToken; }

    IEnumerator Put(int score)
    {
        bool refreshed = false;
        while (true)
        {
            // 1. 서버에 있는 내 기록을 먼저 읽음. 없으면 "null"
            using (UnityWebRequest get = UnityWebRequest.Get(Url()))
            {
                yield return get.SendWebRequest();
                if (get.responseCode == 401 && !refreshed) { refreshed = true; yield return AuthManager.RefreshIdToken(); continue; }
                if (get.result != UnityWebRequest.Result.Success) { Debug.LogWarning("score read failed " + get.error); break; }

                string old = get.downloadHandler.text;
                int best = old.StartsWith("{") ? JsonUtility.FromJson<ScoreData>(old).score : 0;
                if (score <= best) { Debug.Log("서버 기록 " + best + " 이 더 높거나 같아 저장하지 않음"); break; }
            }

            // 2. 더 높을 때만 덮어씀 (PUT 은 통째로 교체)
            string body = JsonUtility.ToJson(new ScoreData { name = AuthManager.Name, score = score });
            using (UnityWebRequest req = UnityWebRequest.Put(Url(), body))
            {
                req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();
                if (req.responseCode == 401 && !refreshed) { refreshed = true; yield return AuthManager.RefreshIdToken(); continue; }
                Debug.Log(req.result == UnityWebRequest.Result.Success ? "saved " + score : "save failed " + req.error);
            }
            break;
        }
        busy = false; // 실패해도 게임은 계속. 다음 게임오버 때 다시 시도
        if (pending > score) { int next = pending; pending = 0; Save(next); }
        else pending = 0;
    }
}

[System.Serializable] public class ScoreData { public string name; public int score; }
