using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.DTOs;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Entities.Finance;
using PersonalOS.Domain.Enums;
using SkiaSharp;

namespace PersonalOS.Desktop.ViewModels;

public partial class FinanceViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;

    [ObservableProperty] private int _selectedTabIndex; // 0=Overview, 1=Transactions, 2=Budgets, 3=Savings & Categories
    [ObservableProperty] private int _selectedYear = DateTime.Now.Year;
    [ObservableProperty] private int _selectedMonth = DateTime.Now.Month;
    [ObservableProperty] private string _currencySymbol = "৳";

    [ObservableProperty] private decimal _lifetimeBalance;
    [ObservableProperty] private decimal _monthIncome;
    [ObservableProperty] private decimal _monthExpenses;
    [ObservableProperty] private decimal _monthNetSavings;
    [ObservableProperty] private decimal _totalSavingsAccumulated;

    // LiveCharts2 series
    [ObservableProperty] private ISeries[] _monthlyTrendSeries = [];
    [ObservableProperty] private Axis[] _monthlyTrendXAxes = [];
    [ObservableProperty] private ISeries[] _categoryPieSeries = [];

    // Paged transactions
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalTransactionCount;
    [ObservableProperty] private string _transactionSearch = string.Empty;
    [ObservableProperty] private string _transactionTypeFilter = "All"; // All, Income, Expense

    // Transaction Modal
    [ObservableProperty] private bool _isTransactionModalOpen;
    [ObservableProperty] private Guid? _editTransactionId;
    [ObservableProperty] private TransactionType _txType = TransactionType.Expense;
    [ObservableProperty] private decimal _txAmount;
    [ObservableProperty] private Guid? _txCategoryId;
    [ObservableProperty] private DateTime _txDate = DateTime.Now;
    [ObservableProperty] private PaymentMethod _txPaymentMethod = PaymentMethod.Cash;
    [ObservableProperty] private string _txDescription = string.Empty;
    [ObservableProperty] private string _txNotes = string.Empty;
    [ObservableProperty] private string _txReceiptPath = string.Empty;
    [ObservableProperty] private Guid? _txSavingsGoalId;

    // Budget Modal
    [ObservableProperty] private bool _isBudgetModalOpen;
    [ObservableProperty] private Guid? _budgetCategoryId;
    [ObservableProperty] private decimal _budgetLimitAmount;
    [ObservableProperty] private int _budgetAlertThreshold = 80;

    // Savings Goal Modal
    [ObservableProperty] private bool _isSavingsModalOpen;
    [ObservableProperty] private Guid? _editSavingsGoalId;
    [ObservableProperty] private string _goalTitle = string.Empty;
    [ObservableProperty] private decimal _goalTargetAmount;
    [ObservableProperty] private DateTime? _goalTargetDate = DateTime.Today.AddMonths(6);
    [ObservableProperty] private string _goalColorHex = "#A8C7FA";
    [ObservableProperty] private string _goalNotes = string.Empty;
    [ObservableProperty] private decimal _goalContributionAmount = 1000m;

    // Category editor
    [ObservableProperty] private bool _isCategoryModalOpen;
    [ObservableProperty] private Guid? _editCategoryId;
    [ObservableProperty] private string _categoryName = string.Empty;
    [ObservableProperty] private TransactionType _categoryType = TransactionType.Expense;
    [ObservableProperty] private string _categoryColorHex = "#E6927E";

    public ObservableCollection<CategoryBreakdownDto> ExpenseByCategory { get; } = [];
    public ObservableCollection<TransactionDto> Transactions { get; } = [];
    public ObservableCollection<BudgetStatusDto> Budgets { get; } = [];
    public ObservableCollection<SavingsGoalDto> SavingsGoals { get; } = [];
    public ObservableCollection<TransactionCategory> AllCategories { get; } = [];
    public ObservableCollection<TransactionCategory> FilteredModalCategories { get; } = [];
    public ObservableCollection<TransactionCategory> ExpenseCategories { get; } = [];

    public IReadOnlyList<PaymentMethod> PaymentMethods { get; } = Enum.GetValues<PaymentMethod>();
    public IReadOnlyList<TransactionType> TransactionTypes { get; } = Enum.GetValues<TransactionType>();

    public FinanceViewModel(IServiceScopeFactory scopeFactory, ILogger<FinanceViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
    }

    public void SetSection(AppRoute route)
    {
        SelectedTabIndex = route switch
        {
            AppRoute.FinanceOverview => 0,
            AppRoute.FinanceTransactions => 1,
            AppRoute.FinanceBudgets => 2,
            AppRoute.FinanceSavings => 3,
            _ => 0
        };
    }

    partial void OnTxTypeChanged(TransactionType value) => RefreshFilteredModalCategories();

    public override Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();

            var overview = await svc.GetOverviewAsync(SelectedYear, SelectedMonth);
            CurrencySymbol = overview.CurrencySymbol;
            LifetimeBalance = overview.TotalLifetimeBalance;
            MonthIncome = overview.MonthIncome;
            MonthExpenses = overview.MonthExpenses;
            MonthNetSavings = overview.MonthNetSavings;
            TotalSavingsAccumulated = overview.TotalSavingsGoalsAccumulated;

            ExpenseByCategory.Clear();
            foreach (var c in overview.ExpenseByCategory) ExpenseByCategory.Add(c);

            Budgets.Clear();
            foreach (var b in overview.Budgets) Budgets.Add(b);

            SavingsGoals.Clear();
            foreach (var g in overview.SavingsGoals) SavingsGoals.Add(g);

            var cats = await svc.GetCategoriesAsync();
            AllCategories.Clear();
            ExpenseCategories.Clear();
            foreach (var cat in cats)
            {
                AllCategories.Add(cat);
                if (cat.Type == TransactionType.Expense) ExpenseCategories.Add(cat);
            }
            RefreshFilteredModalCategories();

            BuildCharts(overview);
            await LoadTransactionsPageInternalAsync(svc);
        });
    }

    private void BuildCharts(FinanceOverviewDto overview)
    {
        var labels = overview.MonthlyTrend.Select(m => m.Label).ToArray();
        var incomeVals = overview.MonthlyTrend.Select(m => (double)m.Income).ToArray();
        var expenseVals = overview.MonthlyTrend.Select(m => (double)m.Expense).ToArray();

        MonthlyTrendSeries =
        [
            new ColumnSeries<double>
            {
                Name = "Income",
                Values = incomeVals,
                Fill = new SolidColorPaint(SKColor.Parse("#97D8C8")),
                Rx = 6,
                Ry = 6
            },
            new ColumnSeries<double>
            {
                Name = "Expense",
                Values = expenseVals,
                Fill = new SolidColorPaint(SKColor.Parse("#E6927E")),
                Rx = 6,
                Ry = 6
            }
        ];

        MonthlyTrendXAxes =
        [
            new Axis
            {
                Labels = labels,
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#949AA6"))
            }
        ];

        CategoryPieSeries = overview.ExpenseByCategory
            .Select(c => (ISeries)new PieSeries<double>
            {
                Name = c.CategoryName,
                Values = [(double)c.Amount],
                InnerRadius = 46,
                Fill = new SolidColorPaint(SKColor.TryParse(c.ColorHex, out var col) ? col : SKColor.Parse("#E6927E"))
            })
            .ToArray();
    }

    private async Task LoadTransactionsPageInternalAsync(FinanceService svc)
    {
        TransactionType? typeFilter = TransactionTypeFilter switch
        {
            "Income" => TransactionType.Income,
            "Expense" => TransactionType.Expense,
            _ => null
        };

        var (items, totalCount) = await svc.GetTransactionsPagedAsync(
            CurrentPage,
            25,
            type: typeFilter,
            search: TransactionSearch);

        TotalTransactionCount = totalCount;
        TotalPages = Math.Max(1, (int)Math.Ceiling(totalCount / 25.0));
        Transactions.Clear();
        foreach (var tx in items) Transactions.Add(tx);
    }

    [RelayCommand]
    private async Task PreviousMonthAsync()
    {
        var dt = new DateOnly(SelectedYear, SelectedMonth, 1).AddMonths(-1);
        SelectedYear = dt.Year;
        SelectedMonth = dt.Month;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task NextMonthAsync()
    {
        var dt = new DateOnly(SelectedYear, SelectedMonth, 1).AddMonths(1);
        SelectedYear = dt.Year;
        SelectedMonth = dt.Month;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task FilterTransactionsAsync(string mode)
    {
        TransactionTypeFilter = mode;
        CurrentPage = 1;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task PreviousPageAsync()
    {
        if (CurrentPage <= 1) return;
        CurrentPage--;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (CurrentPage >= TotalPages) return;
        CurrentPage++;
        await LoadAsync();
    }

    private void RefreshFilteredModalCategories()
    {
        FilteredModalCategories.Clear();
        foreach (var c in AllCategories.Where(x => x.Type == TxType))
        {
            FilteredModalCategories.Add(c);
        }
        if (TxCategoryId is null || FilteredModalCategories.All(c => c.Id != TxCategoryId))
        {
            TxCategoryId = FilteredModalCategories.FirstOrDefault()?.Id;
        }
    }

    [RelayCommand]
    private void OpenNewTransaction(string? typeHint)
    {
        EditTransactionId = null;
        TxType = string.Equals(typeHint, "Income", StringComparison.OrdinalIgnoreCase)
            ? TransactionType.Income
            : TransactionType.Expense;
        TxAmount = 0m;
        TxDate = DateTime.Now;
        TxPaymentMethod = PaymentMethod.Cash;
        TxDescription = string.Empty;
        TxNotes = string.Empty;
        TxReceiptPath = string.Empty;
        TxSavingsGoalId = null;
        RefreshFilteredModalCategories();
        IsTransactionModalOpen = true;
    }

    [RelayCommand]
    private void OpenEditTransaction(TransactionDto dto)
    {
        EditTransactionId = dto.Id;
        TxType = dto.Type;
        TxAmount = dto.Amount;
        TxCategoryId = dto.CategoryId;
        TxDate = dto.TransactionDateLocal;
        TxPaymentMethod = dto.PaymentMethod;
        TxDescription = dto.Description;
        TxNotes = dto.Notes ?? string.Empty;
        TxReceiptPath = dto.ReceiptPath ?? string.Empty;
        TxSavingsGoalId = dto.SavingsGoalId;
        RefreshFilteredModalCategories();
        IsTransactionModalOpen = true;
    }

    [RelayCommand]
    private async Task BrowseReceiptAsync()
    {
        var dlg = new OpenFileDialog { Title = "Attach Receipt" };
        if (dlg.ShowDialog() == true)
        {
            using var scope = _scopeFactory.CreateScope();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
            TxReceiptPath = await storage.CopyAttachmentAsync(dlg.FileName, "Receipts");
        }
    }

    [RelayCommand]
    private async Task SaveTransactionAsync()
    {
        if (!TxCategoryId.HasValue)
        {
            ErrorMessage = "Please select a category.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();
            await svc.SaveTransactionAsync(new SaveTransactionRequest(
                EditTransactionId,
                TxType,
                TxAmount,
                TxCategoryId.Value,
                TxDate,
                TxPaymentMethod,
                TxDescription,
                TxNotes,
                TxReceiptPath,
                TxSavingsGoalId));
            IsTransactionModalOpen = false;
        }, "Transaction recorded.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteTransactionAsync(TransactionDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();
            await svc.DeleteTransactionAsync(dto.Id);
        }, "Transaction deleted.");
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenNewBudget()
    {
        BudgetCategoryId = ExpenseCategories.FirstOrDefault()?.Id;
        BudgetLimitAmount = 5000m;
        BudgetAlertThreshold = 80;
        IsBudgetModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveBudgetAsync()
    {
        if (!BudgetCategoryId.HasValue)
        {
            ErrorMessage = "Select an expense category.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();
            await svc.SaveBudgetAsync(new SaveBudgetRequest(
                null, BudgetCategoryId.Value, SelectedYear, SelectedMonth, BudgetLimitAmount, BudgetAlertThreshold));
            IsBudgetModalOpen = false;
        }, "Budget saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteBudgetAsync(BudgetStatusDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();
            await svc.DeleteBudgetAsync(dto.Id);
        }, "Budget removed.");
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenNewSavingsGoal()
    {
        EditSavingsGoalId = null;
        GoalTitle = string.Empty;
        GoalTargetAmount = 50000m;
        GoalTargetDate = DateTime.Today.AddMonths(6);
        GoalColorHex = "#A8C7FA";
        GoalNotes = string.Empty;
        IsSavingsModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveSavingsGoalAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();
            await svc.SaveSavingsGoalAsync(new SaveSavingsGoalRequest(
                EditSavingsGoalId,
                GoalTitle,
                GoalTargetAmount,
                GoalTargetDate.HasValue ? DateOnly.FromDateTime(GoalTargetDate.Value) : null,
                GoalColorHex,
                GoalNotes));
            IsSavingsModalOpen = false;
        }, "Savings goal saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DepositSavingsGoalAsync(SavingsGoalDto dto)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();
            await svc.ContributeToSavingsGoalAsync(dto.Id, GoalContributionAmount, isWithdraw: false, null);
        }, $"Deposited {CurrencySymbol}{GoalContributionAmount:N0} to {dto.Title}.");
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenNewCategory()
    {
        EditCategoryId = null;
        CategoryName = string.Empty;
        CategoryType = TransactionType.Expense;
        CategoryColorHex = "#E6927E";
        IsCategoryModalOpen = true;
    }

    [RelayCommand]
    private void OpenEditCategory(TransactionCategory cat)
    {
        EditCategoryId = cat.Id;
        CategoryName = cat.Name;
        CategoryType = cat.Type;
        CategoryColorHex = cat.ColorHex;
        IsCategoryModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveCategoryAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<FinanceService>();
            await svc.SaveCategoryAsync(EditCategoryId, CategoryName, CategoryType, CategoryColorHex, "TagOutline");
            IsCategoryModalOpen = false;
        }, "Category saved (historical transactions preserved).");
        await LoadAsync();
    }

    [RelayCommand]
    private void CloseModals()
    {
        IsTransactionModalOpen = false;
        IsBudgetModalOpen = false;
        IsSavingsModalOpen = false;
        IsCategoryModalOpen = false;
    }
}
