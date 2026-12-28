using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MembershipManager.Data;
using MembershipManager.Services;

namespace MembershipManager.ViewModels;

public partial class PaymentViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly int _memberId;
    private bool _periodTouched;
    private bool _amountTouched;

    public PaymentViewModel(AppServices services, int memberId)
    {
        _services = services;
        _memberId = memberId;
        MethodOptions = Enum.GetValues<PaymentMethod>()
            .Select(m => new OptionItem<PaymentMethod>(m, MembershipLabels.MethodName(m)))
            .ToList();
        SelectedMethod = MethodOptions[0];
        var member = services.Members.Get(memberId)
            ?? throw new InvalidOperationException("That member was not found.");
        MemberLabel = $"{member.LocalMemberNumber} — {member.FullName} ({MembershipLabels.TypeName(member.Type)})";
        PaymentDate = DateTime.Today;
        ApplyQuote();
    }

    public string MemberLabel { get; }
    public IReadOnlyList<OptionItem<PaymentMethod>> MethodOptions { get; }
    public bool Saved { get; private set; }
    public event EventHandler? CloseRequested;

    [ObservableProperty] private DateTime paymentDate;
    [ObservableProperty] private DateTime periodStart;
    [ObservableProperty] private DateTime periodEnd;
    [ObservableProperty] private string amount = "0.00";
    [ObservableProperty] private string recommendedAmount = string.Empty;
    [ObservableProperty] private string summary = string.Empty;
    [ObservableProperty] private OptionItem<PaymentMethod> selectedMethod = null!;
    [ObservableProperty] private string notes = string.Empty;
    [ObservableProperty] private string errorMessage = string.Empty;

    partial void OnPaymentDateChanged(DateTime value)
    {
        if (!_periodTouched)
        {
            ApplyQuote();
        }
    }

    [RelayCommand]
    private void MarkPeriodEdited() => _periodTouched = true;

    [RelayCommand]
    private void MarkAmountEdited() => _amountTouched = true;

    [RelayCommand]
    private void ResetQuote()
    {
        _periodTouched = false;
        _amountTouched = false;
        ApplyQuote();
    }

    [RelayCommand]
    private void Save()
    {
        ErrorMessage = string.Empty;
        try
        {
            if (!decimal.TryParse(Amount, out var parsed))
            {
                throw new InvalidOperationException("Enter a valid payment amount.");
            }

            _services.Payments.Record(
                _memberId,
                PaymentDate,
                parsed,
                SelectedMethod.Value,
                PeriodStart,
                PeriodEnd,
                Notes,
                _services.CurrentUser?.DisplayName);
            Saved = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void ApplyQuote()
    {
        var quote = _services.Payments.QuoteFor(_memberId, PaymentDate);
        PeriodStart = quote.PeriodStart;
        PeriodEnd = quote.PeriodEnd;
        Summary = quote.Summary;
        RecommendedAmount = $"Recommended amount: {quote.Amount:C}";
        if (!_amountTouched)
        {
            Amount = quote.Amount.ToString("0.00");
        }
    }
}
