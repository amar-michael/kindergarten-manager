namespace KindergartenManager.Domain.Billing;

public enum ChargeLineType
{
    Monthly,
    FirstPayment,
    Deposit,
    August,
    Camp,
    ExtendedDay,
    LateFine,
    Extra,
    Credit,
}

/// <summary>One line of a monthly charge. Credits have a negative unit price.</summary>
public sealed record ChargeLine(ChargeLineType Type, string Description, decimal Quantity, decimal UnitPrice)
{
    public decimal Amount => Math.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);
}
