// (2026-11-27) 프리미엄 게임 팩 칸 (버튼 key = PremiumGamePack, 2026-12-18 BaseGamePack에서 바뀜): 강제 광고 제거 + 게임 속도 + 용사 패스 30일 (HeroPass.IsBundleActive). 한 번만, 사면 숨김
public class BaseGamePackPanel : PackageProductPanel
{
    protected override string PurchasedMessageKey => "Purchase_BaseGamePack";
}
