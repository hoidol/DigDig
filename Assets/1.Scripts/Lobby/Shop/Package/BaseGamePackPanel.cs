// (2026-11-27) 프리미엄 게임팩 칸 (버튼 key = PremiumGamePack): 강제 광고 제거 + 게임 속도 + (2026-12-24) 모든 용사 영구 (HeroPass.KEYS). 한 번만, 사면 숨김
public class BaseGamePackPanel : PackageProductPanel
{
    protected override string PurchasedMessageKey => "Purchase_BaseGamePack";
}
