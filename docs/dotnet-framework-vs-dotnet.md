<div dir="rtl">

# ‏.NET Framework מול ‏.NET

הפרויקט בנוי על ‏.NET 10. מערכות ותיקות רבות בנויות על ‏.NET Framework. המסמך מסכם את ההבדלים, ומה הם אומרים כשעובדים על מערכת קיימת או מעבירים אותה.

## בקצרה

| | ‏.NET Framework | ‏.NET (בעבר ‏.NET Core) |
|---|---|---|
| גרסאות | 1.0 עד 4.8.1 | ‏.NET Core 1.0 עד 3.1, ואז ‏.NET 5, 6, 7, 8, 9, 10 |
| מערכות הפעלה | Windows בלבד | Windows, Linux, macOS |
| מצב | נתמך כחלק מ-Windows, בלי יכולות חדשות | הגרסה המפותחת. גרסה חדשה בכל נובמבר |
| התקנה | חלק מ-Windows, אחת לכל המחשב | כמה גרסאות זו לצד זו, או ארוזה יחד עם האפליקציה |
| שרת אינטרנט | ASP.NET (‏System.Web), רץ בתוך IIS | ASP.NET Core, עם שרת מובנה (Kestrel). IIS אפשרי, לא חובה |
| גישה לנתונים | Entity Framework 6, ‏ADO.NET | Entity Framework Core, ‏ADO.NET |
| הגדרות | ‏`web.config` ו-`app.config` (XML) | ‏`appsettings.json`, משתני סביבה, ומקורות נוספים |
| קובץ פרויקט | ארוך, עם רשימת כל הקבצים | קצר (SDK-style). כל קובץ בתיקייה נכלל אוטומטית |
| גרסת C# | עד C# 7.3 באופן רשמי | הגרסה האחרונה. ‏.NET 10 עובדת עם C# 14 |

## מה זהה

- **השפה.** ‏C# כמעט זהה, חוץ מיכולות חדשות כמו `record` ו-`DateOnly`.
- **הספרייה הבסיסית:** אוספים, LINQ, ‏`async`/`await`, עבודה עם קבצים.
- **ADO.NET:** ‏`SqlConnection` ו-`SqlCommand` עובדים כמעט אותו דבר.

## מה שונה בפועל, דוגמאות מהפרויקט

**הפעלת האפליקציה.** ב-.NET Framework יש `Global.asax` ו-`web.config`. כאן יש קובץ אחד, `Program.cs`, שמגדיר את השירותים ואת סדר הטיפול בבקשה:

```csharp
builder.Services.AddDbContext<AppDbContext>(...);   // שירותים
app.MapControllers();                                // סדר הטיפול בבקשה
```

**הזרקת תלויות (Dependency Injection) מובנית.** ‏`ChildrenController` מקבל את `AppDbContext` ואת `SettingsReader` בבנאי, ו-ASP.NET Core יוצר אותם. ב-.NET Framework זה דורש ספרייה חיצונית.

**הגדרות לפי סביבה.** מחרוזת החיבור למסד הנתונים נקראת מ-`appsettings.Development.json` במחשב של המפתח, וממשתנה סביבה בהרצה ב-Linux (`scripts/run-api-wsl.sh`). הקוד לא משתנה.

**ריצה על Linux.** השרת רץ ב-Ubuntu (WSL), ומתחבר ל-SQL Server ב-Windows. ב-.NET Framework זה לא אפשרי.

## העברה ממערכת ‏.NET Framework

1. **מיפוי:** אילו ספריות בשימוש, והאם יש להן גרסה ל-.NET. ‏`System.Web` ו-WebForms לא קיימים ב-.NET.
2. **ספריות משותפות קודם:** קוד בלי תלות בשרת עובר כמעט כמו שהוא, כמו `KindergartenManager.Domain` כאן.
3. **שרת:** מעבר מ-ASP.NET MVC או Web API ל-ASP.NET Core. הבקרים (Controllers) דומים, וההגדרות וה-middleware שונים.
4. **הגדרות:** מ-`web.config` ל-`appsettings.json`.
5. **גישה לנתונים:** EF6 ממשיך לעבוד, או מעבר ל-EF Core. השאילתות דומות, וחלק מההתנהגויות שונות.
6. **בדיקות** לפני ואחרי, על אותם נתונים.

הכלי של Microsoft לכך הוא .NET Upgrade Assistant.

</div>
