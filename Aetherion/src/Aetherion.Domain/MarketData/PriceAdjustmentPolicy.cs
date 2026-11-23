namespace Aetherion.Domain.MarketData;

public enum PriceAdjustmentPolicy
{
    Unknown = 0,
    Raw = 1,
    SplitAdjusted = 2,
    DividendAdjusted = 3,
    TotalReturnAdjusted = 4,
    ProviderDefined = 5,
}