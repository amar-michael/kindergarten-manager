using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KindergartenManager.Api.Services;

/// <summary>
/// Makes the PDF files: a registration form (the contract) and the holiday calendar of a year.
/// Uses QuestPDF (free for small businesses: the Community license) and the Heebo font,
/// which is kept with the program (Resources/Fonts).
/// </summary>
public class PdfDocuments
{
    private const string Font = "Heebo";
    private const string Gold = "#A8873A";
    private static readonly CultureInfo Hebrew = new("he-IL");
    private static readonly string[] DayLetters = ["א", "ב", "ג", "ד", "ה", "ו", "ש"];

    static PdfDocuments()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        string folder = Path.Combine(AppContext.BaseDirectory, "Resources", "Fonts");
        foreach (string file in Directory.GetFiles(folder, "*.ttf"))
        {
            using var stream = File.OpenRead(file);
            QuestPDF.Drawing.FontManager.RegisterFontFromStream(stream);
        }
    }

    // ---- The registration form ----

    /// <summary>One side's signature at the bottom of the form.</summary>
    public record Signature(string Role, string? Name, string? NationalId, byte[]? Image, DateTime? SignedAt);

    /// <param name="Note">A line above the text, e.g. "updated by the current details, not signed".</param>
    /// <param name="Footer">A line at the bottom of each page, e.g. when and how it was signed.</param>
    public record FormDocument(string Title, string Content, string? Color, string? Note, string? Footer,
        Signature Parent, Signature Operator);

    public byte[] Form(FormDocument d)
    {
        string color = d.Color ?? Gold;
        return Document.Create(doc => doc.Page(page =>
        {
            Setup(page);
            page.Header().Column(col =>
            {
                col.Item().Text(d.Title).FontSize(15).Bold().FontColor(color);
                col.Item().PaddingTop(4).LineHorizontal(1.2f).LineColor(color);
                if (d.Note is not null)
                {
                    col.Item().PaddingTop(6).Background("#FFF4D6").Padding(6).Text(d.Note).FontSize(9.5f).FontColor("#7a5f1f");
                }
            });

            page.Content().PaddingTop(10).Column(col =>
            {
                col.Spacing(2);
                foreach (string raw in d.Content.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0)
                    {
                        col.Item().Height(5);
                    }
                    else if (line.StartsWith('#'))
                    {
                        col.Item().PaddingTop(8).Text(line.TrimStart('#').Trim()).FontSize(12).Bold().FontColor(color);
                    }
                    else
                    {
                        col.Item().Text(line).FontSize(10.5f).LineHeight(1.35f);
                    }
                }

                col.Item().PaddingTop(24).Row(row =>
                {
                    row.Spacing(24);
                    row.RelativeItem().Element(c => SignatureBox(c, d.Parent, color));
                    row.RelativeItem().Element(c => SignatureBox(c, d.Operator, color));
                });
            });

            page.Footer().Element(c => Footer(c, d.Footer));
        })).GeneratePdf();
    }

    private static void SignatureBox(IContainer container, Signature s, string color)
    {
        container.Border(0.8f).BorderColor("#D9C9A0").Padding(10).Column(col =>
        {
            col.Item().Text(s.Role).Bold().FontColor(color);
            col.Item().Height(60).AlignMiddle().AlignCenter().Element(c =>
            {
                if (s.Image is byte[] png)
                {
                    c.Image(png).FitArea();
                }
                else
                {
                    c.AlignBottom().LineHorizontal(0.6f).LineColor(Colors.Grey.Medium);
                }
            });
            col.Item().PaddingTop(4).Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(9));
                t.Line($"שם: {s.Name ?? "________________"}");
                if (s.NationalId is not null)
                {
                    t.Line($"ת״ז: {s.NationalId}");
                }

                t.Span($"תאריך: {(s.SignedAt is DateTime at ? at.ToString("dd/MM/yyyy") : "____________")}");
            });
        });
    }

    // ---- The holiday calendar ----

    public record CalendarItem(string Kind, string Title, DateOnly From, DateOnly To, string? Notes);

    /// <param name="WorkDays">The days the kindergarten is open (0 = Sunday); the others are shown grey.</param>
    public record CalendarDocument(string KindergartenName, string? Color, string YearName, int StartYear,
        IReadOnlyList<CalendarItem> Items, IReadOnlySet<int> WorkDays);

    public static readonly IReadOnlyDictionary<string, (string Name, string Background, string Text)> Kinds =
        new Dictionary<string, (string, string, string)>
        {
            ["Holiday"] = ("חופשה, הגן סגור", "#F2C6C2", "#8A2E25"),
            ["Camp"] = ("קייטנה", "#F5E1A4", "#7A5F1F"),
            ["Special"] = ("יום מיוחד", "#CFE0F2", "#24527A"),
        };

    public byte[] Calendar(CalendarDocument d)
    {
        string color = d.Color ?? Gold;
        var byDay = new Dictionary<DateOnly, string>();
        // On a date with more than one: a holiday (closed) wins, then a camp day, then a special day.
        foreach (var item in d.Items.OrderBy(i => i.Kind switch { "Special" => 0, "Camp" => 1, _ => 2 }))
        {
            for (var day = item.From; day <= item.To; day = day.AddDays(1))
            {
                byDay[day] = item.Kind;
            }
        }

        return Document.Create(doc => doc.Page(page =>
        {
            Setup(page);
            page.Margin(1.3f, Unit.Centimetre);
            page.Header().Column(col =>
            {
                col.Item().AlignCenter().Text("לוח חופשות").FontSize(20).Bold().FontColor(color);
                col.Item().AlignCenter().Text($"{d.KindergartenName} · שנת הלימודים {d.YearName}").FontSize(12).FontColor("#555");
                col.Item().PaddingTop(6).Row(row =>
                {
                    row.RelativeItem().AlignMiddle().LineHorizontal(0.8f).LineColor(color);
                    row.AutoItem().PaddingHorizontal(8).AlignMiddle().Row(r => { r.Spacing(4); foreach (float size in new[] { 4f, 7f, 4f }) r.AutoItem().AlignMiddle().Width(size).Height(size).Rotate(45).Background(color); });
                    row.RelativeItem().AlignMiddle().LineHorizontal(0.8f).LineColor(color);
                });
                col.Item().PaddingTop(6).AlignCenter().Row(row =>
                {
                    row.Spacing(14);
                    foreach (var (_, k) in Kinds)
                    {
                        row.AutoItem().Row(r =>
                        {
                            r.AutoItem().Width(11).Height(11).Background(k.Background);
                            r.AutoItem().PaddingRight(4).Text(k.Name).FontSize(9);
                        });
                    }

                    row.AutoItem().Row(r =>
                    {
                        r.AutoItem().Width(11).Height(11).Background("#EEEEEE");
                        r.AutoItem().PaddingRight(4).Text("הגן לא פועל").FontSize(9);
                    });
                });
            });

            page.Content().PaddingTop(10).Column(col =>
            {
                // Twelve months, September to August, three in a row.
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                    for (int i = 0; i < 12; i++)
                    {
                        var month = new DateOnly(d.StartYear, 9, 1).AddMonths(i);
                        table.Cell().Padding(5).Element(c => Month(c, month, byDay, d.WorkDays, color));
                    }
                });

                if (d.Items.Count > 0)
                {
                    col.Item().PaddingTop(12).Text("פירוט").FontSize(13).Bold().FontColor(color);
                    col.Item().PaddingTop(4).Table(table =>
                    {
                        table.ColumnsDefinition(c => { c.ConstantColumn(150); c.RelativeColumn(); c.ConstantColumn(95); });
                        foreach (var item in d.Items.OrderBy(i => i.From))
                        {
                            var k = Kinds.GetValueOrDefault(item.Kind, Kinds["Special"]);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E6DCC3").PaddingVertical(4).Text(DateRange(item.From, item.To)).FontSize(9.5f);
                            table.Cell().BorderBottom(0.5f).BorderColor("#E6DCC3").PaddingVertical(4).Text(t =>
                            {
                                t.Span(item.Title).FontSize(10).SemiBold();
                                if (!string.IsNullOrWhiteSpace(item.Notes))
                                {
                                    t.Span($"  ·  {item.Notes}").FontSize(9).FontColor("#666");
                                }
                            });
                            table.Cell().BorderBottom(0.5f).BorderColor("#E6DCC3").PaddingVertical(3).AlignMiddle()
                                .Background(k.Background).PaddingHorizontal(4).Text(k.Name).FontSize(8.5f).FontColor(k.Text);
                        }
                    });
                }
            });

            page.Footer().Element(c => Footer(c, null));
        })).GeneratePdf();
    }

    private static void Month(IContainer container, DateOnly month, Dictionary<DateOnly, string> byDay, IReadOnlySet<int> workDays, string color)
    {
        container.Border(0.6f).BorderColor("#E6DCC3").Padding(4).Column(col =>
        {
            col.Item().AlignCenter().Text(month.ToString("MMMM yyyy", Hebrew)).FontSize(10).Bold().FontColor(color);
            col.Item().PaddingTop(2).Table(table =>
            {
                table.ColumnsDefinition(c => { for (int i = 0; i < 7; i++) c.RelativeColumn(); });
                foreach (string letter in DayLetters)
                {
                    table.Cell().AlignCenter().Text(letter).FontSize(7.5f).FontColor("#888");
                }

                int blank = (int)month.DayOfWeek;
                for (int i = 0; i < blank; i++)
                {
                    table.Cell().Height(13);
                }

                int days = DateTime.DaysInMonth(month.Year, month.Month);
                for (int n = 1; n <= days; n++)
                {
                    var day = new DateOnly(month.Year, month.Month, n);
                    string background = "#FFFFFF", text = "#333333";
                    if (byDay.TryGetValue(day, out string? kind) && Kinds.TryGetValue(kind, out var k))
                    {
                        (background, text) = (k.Background, k.Text);
                    }
                    else if (!workDays.Contains((int)day.DayOfWeek))
                    {
                        (background, text) = ("#EEEEEE", "#999999");
                    }

                    table.Cell().Padding(0.6f).Background(background).Height(12.5f).AlignCenter().AlignMiddle()
                        .Text(n.ToString(CultureInfo.InvariantCulture)).FontSize(7.5f).FontColor(text);
                }
            });
        });
    }

    /// <summary>"יום ד׳ 01/10/2027", or a range of two such dates.</summary>
    public static string DateRange(DateOnly from, DateOnly to)
    {
        string One(DateOnly d) => $"{DayLetters[(int)d.DayOfWeek]}׳ {d:dd/MM/yyyy}";
        return from == to ? One(from) : $"{One(from)} – {One(to)}";
    }

    // ---- Shared ----

    private static void Setup(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.Margin(1.8f, Unit.Centimetre);
        page.ContentFromRightToLeft();
        page.DefaultTextStyle(x => x.FontFamily(Font).FontSize(10.5f).FontColor("#2B2B2B"));
    }

    private static void Footer(IContainer container, string? text)
    {
        container.PaddingTop(6).Column(col =>
        {
            col.Item().LineHorizontal(0.5f).LineColor("#E6DCC3");
            col.Item().PaddingTop(3).Row(row =>
            {
                row.RelativeItem().Text(text ?? "").FontSize(8).FontColor("#888");
                row.AutoItem().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(8).FontColor("#888"));
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        });
    }
}
