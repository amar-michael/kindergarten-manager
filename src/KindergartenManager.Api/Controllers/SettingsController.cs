using System.Globalization;
using KindergartenManager.Api.Contracts;
using KindergartenManager.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Controllers;

/// <summary>
/// The prices and rules that can be changed from the settings page, for each
/// school year: a general value for all kindergartens, and an optional value
/// for each kindergarten. Prices do not change in the middle of a year: a new
/// year gets new values.
/// </summary>
[ApiController]
[Route("api/settings")]
public class SettingsController(AppDbContext db) : ControllerBase
{
    /// <summary>The settings shown on the page, in order, with a label and a unit.</summary>
    private static readonly (string Key, string Label, string Unit)[] Editable =
    [
        ("Billing.BasePrice", "מחיר חודשי", "₪"),
        ("Billing.Deposit", "מקדמה בהרשמה", "₪"),
        ("Billing.AdaptationHourRate", "מחיר שעת הסתגלות", "₪"),
        ("Billing.LateStartDay", "מי שמתחיל אחרי יום זה בחודש משלם לפי שעות הסתגלות", "יום"),
        ("Billing.CampDayPrice", "מחיר יום קייטנה", "₪"),
        ("Billing.LateFineAmount", "קנס איחור באיסוף", "₪"),
        ("Billing.LateFineBlockMinutes", "הקנס לכל כמה דקות איחור (או חלק מהן). 0 = פעם ביום", "דקות"),
        ("Billing.LateFineGraceMinutes", "דקות חסד לפני קנס איחור", "דקות"),
        ("Billing.NoRefundFromMonth", "עזיבה מתחילת חודש זה: תשלום עד סוף השנה (6 = יוני, 0 = בלי הכלל)", "חודש"),
        ("Kindergarten.ChildrenPerStaff", "ילדים לכל אשת צוות קבועה (לפי החוק: 6)", "ילדים"),
        ("Kindergarten.Capacity", "מקסימום ילדים בגן, בלי קשר לצוות (מבנה, רישיון). 0 = בלי גבול כזה", "ילדים"),
        ("Billing.DepositDueDays", "ימים להשלמת הרישום: מקדמה וטופס חתום (המקום שמור עד אז)", "ימים"),
    ];

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SettingItem>>> Get(int schoolYearId, int? kindergartenId)
    {
        if (!await db.SchoolYears.AnyAsync(y => y.Id == schoolYearId))
        {
            return NotFound();
        }

        var keys = Editable.Select(e => e.Key).ToList();
        var rows = await db.Settings.AsNoTracking()
            .Where(s => s.SchoolYearId == schoolYearId && keys.Contains(s.SettingKey)
                        && (s.KindergartenId == null || s.KindergartenId == kindergartenId))
            .ToListAsync();

        decimal? Value(string key, bool own) => rows
            .Where(r => r.SettingKey == key && r.KindergartenId.HasValue == own)
            .Select(r => (decimal?)decimal.Parse(r.SettingValue, CultureInfo.InvariantCulture))
            .FirstOrDefault();

        return Editable.Select(e =>
        {
            decimal? general = Value(e.Key, own: false);
            decimal? own = kindergartenId is null ? null : Value(e.Key, own: true);
            return new SettingItem(e.Key, e.Label, e.Unit, general, own, own ?? general);
        }).ToList();
    }

    [HttpPut("{key}")]
    public async Task<IActionResult> Save(string key, SaveSettingRequest request)
    {
        if (!Editable.Any(e => e.Key == key))
        {
            return NotFound();
        }

        if (!await db.SchoolYears.AnyAsync(y => y.Id == request.SchoolYearId))
        {
            return ValidationProblem(detail: "שנת הלימודים לא קיימת.");
        }

        if (request.KindergartenId is int id && !await db.Kindergartens.AnyAsync(k => k.Id == id))
        {
            return ValidationProblem(detail: "הגן לא קיים.");
        }

        var row = await db.Settings.FirstOrDefaultAsync(s =>
            s.SchoolYearId == request.SchoolYearId && s.SettingKey == key && s.KindergartenId == request.KindergartenId);

        if (request.Value is null)
        {
            if (request.KindergartenId is null)
            {
                return ValidationProblem(detail: "חייב להיות ערך כללי.");
            }

            // Back to the general value: the kindergarten's own value is removed.
            if (row is not null)
            {
                db.Settings.Remove(row);
                await db.SaveChangesAsync();
            }

            return NoContent();
        }

        if (request.Value < 0)
        {
            return ValidationProblem(detail: "הערך לא יכול להיות שלילי.");
        }

        string value = request.Value.Value.ToString(CultureInfo.InvariantCulture);
        if (row is null)
        {
            db.Settings.Add(new Setting
            {
                SchoolYearId = request.SchoolYearId,
                KindergartenId = request.KindergartenId,
                SettingKey = key,
                SettingValue = value,
                Description = Editable.First(e => e.Key == key).Label,
            });
        }
        else
        {
            row.SettingValue = value;
        }

        await db.SaveChangesAsync();
        return NoContent();
    }
}
