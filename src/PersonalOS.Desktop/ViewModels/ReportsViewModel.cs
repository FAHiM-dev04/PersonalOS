using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using PersonalOS.Application.Abstractions.Services;

namespace PersonalOS.Desktop.ViewModels;

public partial class ReportsViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;

    [ObservableProperty] private int _reportYear = DateTime.Now.Year;
    [ObservableProperty] private int _reportMonth = DateTime.Now.Month;
    [ObservableProperty] private string? _lastGeneratedPath;

    public ReportsViewModel(IServiceScopeFactory scopeFactory, ILogger<ReportsViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
    }

    [RelayCommand]
    private async Task ExportFinancialPdfAsync()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"PersonalOS_Financial_{ReportYear}_{ReportMonth:D2}.pdf"
        };
        if (dlg.ShowDialog() != true) return;

        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var exporter = scope.ServiceProvider.GetRequiredService<IReportExportService>();
            LastGeneratedPath = await exporter.ExportFinancialReportPdfAsync(ReportYear, ReportMonth, dlg.FileName);
        }, "Financial PDF report exported.");
    }

    [RelayCommand]
    private async Task ExportFinancialExcelAsync()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = $"PersonalOS_Financial_{ReportYear}_{ReportMonth:D2}.xlsx"
        };
        if (dlg.ShowDialog() != true) return;

        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var exporter = scope.ServiceProvider.GetRequiredService<IReportExportService>();
            LastGeneratedPath = await exporter.ExportFinancialReportExcelAsync(ReportYear, ReportMonth, dlg.FileName);
        }, "Financial Excel workbook exported.");
    }

    [RelayCommand]
    private async Task ExportAcademicPdfAsync()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"PersonalOS_Academic_Study_{DateTime.Now:yyyyMMdd}.pdf"
        };
        if (dlg.ShowDialog() != true) return;

        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var exporter = scope.ServiceProvider.GetRequiredService<IReportExportService>();
            LastGeneratedPath = await exporter.ExportAcademicStudyReportPdfAsync(dlg.FileName);
        }, "Academic & Study PDF report exported.");
    }

    [RelayCommand]
    private void OpenLastExportedFile()
    {
        if (LastGeneratedPath is { Length: > 0 } path && File.Exists(path))
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }
}
