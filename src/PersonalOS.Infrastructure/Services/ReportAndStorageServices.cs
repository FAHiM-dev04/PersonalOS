using System.Globalization;
using ClosedXML.Excel;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.Services;
using PersonalOS.Infrastructure.Persistence;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PersonalOS.Infrastructure.Services;

public sealed class ReportExportService : IReportExportService
{
    private readonly FinanceService _financeService;
    private readonly AcademicService _academicService;
    private readonly StudyService _studyService;

    static ReportExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public ReportExportService(
        FinanceService financeService,
        AcademicService academicService,
        StudyService studyService)
    {
        _financeService = financeService;
        _academicService = academicService;
        _studyService = studyService;
    }

    public async Task<string> ExportFinancialReportPdfAsync(int year, int month, string outputPath, CancellationToken ct = default)
    {
        var overview = await _financeService.GetOverviewAsync(year, month, ct);
        var fromDate = new DateOnly(year, month, 1);
        var toDate = fromDate.AddMonths(1).AddDays(-1);
        var (txs, _) = await _financeService.GetTransactionsPagedAsync(1, 200, fromDate, toDate, ct: ct);
        var monthLabel = new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        var pdfCurrency = overview.CurrencySymbol == "৳" ? "BDT " : overview.CurrencySymbol;

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Text($"PersonalOS · Financial Statement ({monthLabel})")
                        .FontSize(18).Bold().FontColor("#172554");
                    col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(14);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(c =>
                        {
                            c.Item().Text("Monthly Income").FontSize(9).FontColor(Colors.Grey.Darken1);
                            c.Item().Text($"{pdfCurrency}{overview.MonthIncome:N2}").FontSize(14).Bold().FontColor("#16A34A");
                        });
                        row.Spacing(8);
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(c =>
                        {
                            c.Item().Text("Monthly Expense").FontSize(9).FontColor(Colors.Grey.Darken1);
                            c.Item().Text($"{pdfCurrency}{overview.MonthExpenses:N2}").FontSize(14).Bold().FontColor("#DC2626");
                        });
                        row.Spacing(8);
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(c =>
                        {
                            c.Item().Text("Current Lifetime Balance").FontSize(9).FontColor(Colors.Grey.Darken1);
                            c.Item().Text($"{pdfCurrency}{overview.TotalLifetimeBalance:N2}").FontSize(14).Bold().FontColor("#2563EB");
                        });
                    });

                    col.Item().Text("Category Breakdown").FontSize(13).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(3);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background("#F1F5F9").Padding(6).Text("Category").Bold();
                            h.Cell().Background("#F1F5F9").Padding(6).AlignRight().Text("Amount").Bold();
                            h.Cell().Background("#F1F5F9").Padding(6).AlignRight().Text("Share").Bold();
                        });

                        foreach (var cat in overview.ExpenseByCategory)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).Text(cat.CategoryName);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).AlignRight().Text($"{pdfCurrency}{cat.Amount:N2}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).AlignRight().Text($"{cat.Percentage:N1}%");
                        }
                    });

                    col.Item().Text("Transactions").FontSize(13).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(3);
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(2);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Date").Bold();
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Category").Bold();
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Description").Bold();
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Type").Bold();
                            h.Cell().Background("#F1F5F9").Padding(5).AlignRight().Text("Amount").Bold();
                        });

                        foreach (var tx in txs)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(tx.TransactionDateLocal.ToString("yyyy-MM-dd"));
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(tx.CategoryName);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(tx.Description);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(tx.Type.ToString());
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).AlignRight().Text($"{pdfCurrency}{tx.Amount:N2}");
                        }
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("PersonalOS Offline Report · Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf(outputPath);

        return outputPath;
    }

    public async Task<string> ExportFinancialReportExcelAsync(int year, int month, string outputPath, CancellationToken ct = default)
    {
        var overview = await _financeService.GetOverviewAsync(year, month, ct);
        var fromDate = new DateOnly(year, month, 1);
        var toDate = fromDate.AddMonths(1).AddDays(-1);
        var (txs, _) = await _financeService.GetTransactionsPagedAsync(1, 200, fromDate, toDate, ct: ct);

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        using var workbook = new XLWorkbook();

        var summaryWs = workbook.Worksheets.Add("Summary");
        summaryWs.Cell(1, 1).Value = "PersonalOS Financial Summary";
        summaryWs.Cell(1, 1).Style.Font.Bold = true;
        summaryWs.Cell(1, 1).Style.Font.FontSize = 14;
        summaryWs.Cell(3, 1).Value = "Month";
        summaryWs.Cell(3, 2).Value = $"{year}-{month:D2}";
        summaryWs.Cell(4, 1).Value = "Monthly Income";
        summaryWs.Cell(4, 2).Value = overview.MonthIncome;
        summaryWs.Cell(5, 1).Value = "Monthly Expenses";
        summaryWs.Cell(5, 2).Value = overview.MonthExpenses;
        summaryWs.Cell(6, 1).Value = "Monthly Net";
        summaryWs.Cell(6, 2).Value = overview.MonthNetSavings;
        summaryWs.Cell(7, 1).Value = "Lifetime Balance";
        summaryWs.Cell(7, 2).Value = overview.TotalLifetimeBalance;
        summaryWs.Columns().AdjustToContents();

        var txWs = workbook.Worksheets.Add("Transactions");
        txWs.Cell(1, 1).Value = "Date";
        txWs.Cell(1, 2).Value = "Type";
        txWs.Cell(1, 3).Value = "Category";
        txWs.Cell(1, 4).Value = "Description";
        txWs.Cell(1, 5).Value = "Payment Method";
        txWs.Cell(1, 6).Value = "Amount";
        txWs.Row(1).Style.Font.Bold = true;

        int row = 2;
        foreach (var tx in txs)
        {
            txWs.Cell(row, 1).Value = tx.TransactionDateLocal;
            txWs.Cell(row, 2).Value = tx.Type.ToString();
            txWs.Cell(row, 3).Value = tx.CategoryName;
            txWs.Cell(row, 4).Value = tx.Description;
            txWs.Cell(row, 5).Value = tx.PaymentMethod.ToString();
            txWs.Cell(row, 6).Value = tx.Amount;
            row++;
        }
        txWs.Columns().AdjustToContents();

        var budgetWs = workbook.Worksheets.Add("Budgets");
        budgetWs.Cell(1, 1).Value = "Category";
        budgetWs.Cell(1, 2).Value = "Limit";
        budgetWs.Cell(1, 3).Value = "Spent";
        budgetWs.Cell(1, 4).Value = "Remaining";
        budgetWs.Cell(1, 5).Value = "Usage %";
        budgetWs.Row(1).Style.Font.Bold = true;

        row = 2;
        foreach (var b in overview.Budgets)
        {
            budgetWs.Cell(row, 1).Value = b.CategoryName;
            budgetWs.Cell(row, 2).Value = b.LimitAmount;
            budgetWs.Cell(row, 3).Value = b.SpentAmount;
            budgetWs.Cell(row, 4).Value = b.RemainingAmount;
            budgetWs.Cell(row, 5).Value = b.UsagePercent;
            row++;
        }
        budgetWs.Columns().AdjustToContents();

        workbook.SaveAs(outputPath);
        return outputPath;
    }

    public async Task<string> ExportAcademicStudyReportPdfAsync(string outputPath, CancellationToken ct = default)
    {
        var courses = await _academicService.GetCoursesAsync(includeArchived: false, ct: ct);
        var assignments = await _academicService.GetAssignmentsAsync(includeArchived: false, ct: ct);
        var analytics = await _studyService.GetAnalyticsAsync(ct);

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Text("PersonalOS · Academic & Study Analytics Report")
                        .FontSize(18).Bold().FontColor("#172554");
                    col.Item().Text($"Generated {DateTime.Now:yyyy-MM-dd HH:mm}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(14);
                    col.Item().Text($"Study Summary: Today {analytics.TodayMinutes} min · This Week {analytics.WeeklyMinutes} min · Streak {analytics.CurrentStreakDays} day(s) · Avg Session {analytics.AverageSessionMinutes:N1} min")
                        .FontSize(11).SemiBold();

                    col.Item().Text("Courses Progress").FontSize(13).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(3);
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(1.5f);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background("#F1F5F9").Padding(6).Text("Code").Bold();
                            h.Cell().Background("#F1F5F9").Padding(6).Text("Course").Bold();
                            h.Cell().Background("#F1F5F9").Padding(6).AlignRight().Text("Progress").Bold();
                            h.Cell().Background("#F1F5F9").Padding(6).AlignRight().Text("Study Hours").Bold();
                        });

                        foreach (var c in courses)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).Text(c.Code);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).Text(c.Name);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).AlignRight().Text($"{c.ProgressPercent}%");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).AlignRight().Text($"{c.TotalStudyHours:N1}h");
                        }
                    });

                    col.Item().Text("Active & Recent Assignments").FontSize(13).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(3);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1.5f);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Course").Bold();
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Title").Bold();
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Due").Bold();
                            h.Cell().Background("#F1F5F9").Padding(5).Text("Status").Bold();
                        });

                        foreach (var a in assignments.Take(35))
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(a.CourseCode);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(a.Title);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(a.DueDateLocal.ToString("yyyy-MM-dd"));
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(a.EffectiveStatus.ToString());
                        }
                    });
                });
            });
        }).GeneratePdf(outputPath);

        return outputPath;
    }
}

public sealed class FileStorageService : IFileStorageService
{
    public string GetAttachmentsDirectory(string subfolder)
    {
        var path = Path.Combine(AppDataPaths.AttachmentsDirectory, subfolder);
        Directory.CreateDirectory(path);
        return path;
    }

    public async Task<string> CopyAttachmentAsync(string sourceFilePath, string subfolder, CancellationToken ct = default)
    {
        if (!File.Exists(sourceFilePath))
            throw new FileNotFoundException("Attachment source file not found.", sourceFilePath);

        var dir = GetAttachmentsDirectory(subfolder);
        var ext = Path.GetExtension(sourceFilePath);
        var safeName = $"{Path.GetFileNameWithoutExtension(sourceFilePath)}_{Guid.NewGuid().ToString("N")[..8]}{ext}";
        var dest = Path.Combine(dir, safeName);

        await using var src = File.OpenRead(sourceFilePath);
        await using var dst = File.Create(dest);
        await src.CopyToAsync(dst, ct);
        return dest;
    }
}
