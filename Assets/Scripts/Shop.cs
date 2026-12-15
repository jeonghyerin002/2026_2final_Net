using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Lobby 씬 상점 (13강): 광고 제거 ₩3,900, 이어하기 티켓 x5 ₩1,200
// DummyIAP 의 Coins 를 '이어하기 티켓 수' 로 씀
public class Shop : MonoBehaviour
{
    public TMP_Text ticketText, statusText;
    public TMP_Text ticketButtonText, noAdsButtonText;
    public Button ticketButton, noAdsButton;

    void Start()
    {
        SetButtons(false);
        DummyIAP.OnChanged = Refresh;                      // 대기 결제가 나중에 끝나도 화면 갱신
        if (AuthManager.Uid == "") { statusText.text = "login first"; return; }
        statusText.text = "";
        DummyIAP.Init(AuthManager.Uid, AuthManager.IdToken, OnReady);
    }

    void OnDestroy() { DummyIAP.OnChanged = null; }
    void OnReady() { if (this == null) return; SetButtons(true); statusText.text = ""; Refresh(); }
    void SetButtons(bool on) { ticketButton.interactable = on; noAdsButton.interactable = on; }

    void Refresh()
    {
        if (this == null) return;
        DummyProduct t = DummyIAP.GetProduct("ticket_5"), n = DummyIAP.GetProduct("no_ads");
        ticketText.text = "tickets  " + DummyIAP.Coins;
        if (t != null) ticketButtonText.text = t.title + "  \u00b7  " + t.price;
        if (n != null) noAdsButtonText.text = DummyIAP.IsOwned("no_ads") ? n.title + "  \u00b7  owned" : n.title + "  \u00b7  " + n.price;
    }

    public void BuyTickets() { DummyIAP.Buy("ticket_5", OnResult); }
    public void BuyNoAds() { DummyIAP.Buy("no_ads", OnResult); }

    void OnResult(PurchaseResult result)
    {
        DummyProduct p = DummyIAP.GetProduct(result.productId);
        DummyAnalytics.Log("purchase", "product", result.productId, "state", result.state.ToString(), "price", p != null ? p.price : "");
        if (this == null) return;
        if (result.state == PurchaseState.Success) statusText.text = "purchase complete";
        else if (result.state == PurchaseState.Pending) statusText.text = "payment pending...";
        else if (result.state == PurchaseState.AlreadyOwned) statusText.text = "already owned";
        else if (result.state == PurchaseState.Cancelled) statusText.text = "cancelled";
        else statusText.text = "purchase failed: " + result.message;
        Refresh();
    }
}
