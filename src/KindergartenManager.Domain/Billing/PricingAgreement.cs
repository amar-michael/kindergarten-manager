namespace KindergartenManager.Domain.Billing;

public enum DiscountType
{
    None,
    Fixed,
    Percent,
}

/// <summary>The monthly price agreed for one child.</summary>
public sealed record PricingAgreement(
    decimal BasePrice,
    DiscountType DiscountType = DiscountType.None,
    decimal DiscountValue = 0m,
    decimal? AugustAmountOverride = null)
{
    /// <summary>The base price after the discount. Never below zero.</summary>
    public decimal MonthlyPrice
    {
        get
        {
            decimal price = DiscountType switch
            {
                DiscountType.Fixed => BasePrice - DiscountValue,
                DiscountType.Percent => BasePrice * (100m - DiscountValue) / 100m,
                _ => BasePrice,
            };
            return Math.Max(0m, Math.Round(price, 2, MidpointRounding.AwayFromZero));
        }
    }
}
