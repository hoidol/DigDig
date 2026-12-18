// 강제 광고 제거 칸 (버튼 key = NoForcedAds, 2026-12-18 RemoveAd에서 바뀜): 구매하면 강제 광고(전면) 없음. 프리미엄 게임 팩으로 이미 광고가 제거됐으면 숨김
public class RemoveAdPackagePanel : PackageProductPanel
{
    protected override string PurchasedMessageKey => "Purchase_RemoveAd";
    public override bool IsPurchased => UserDataManager.Instance.isAdRemoved;
}
