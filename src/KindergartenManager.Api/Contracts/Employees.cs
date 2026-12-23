using KindergartenManager.Domain.Travel;

namespace KindergartenManager.Api.Contracts;

public record EmployeeSummary(int Id, string FirstName, string LastName, IReadOnlyList<string> Kindergartens);

public record TravelWeekInfo(DateOnly WeekStart, int Days, bool UsedWeeklyPass, decimal Amount);

/// <summary>The travel reimbursement and how it was calculated, for the accountant.</summary>
public record TravelReport(int EmployeeId, int KindergartenId, DateOnly Month, int DaysWorked,
    decimal DailyFare, decimal WeeklyFare, decimal MonthlyFare, decimal DailyCap,
    IReadOnlyList<TravelWeekInfo> Weeks, decimal WeeksTotal, TravelMethod Method, bool WasCapped,
    decimal Amount);
