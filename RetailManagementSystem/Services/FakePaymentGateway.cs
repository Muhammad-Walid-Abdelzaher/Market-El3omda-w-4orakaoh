using System.Security.Cryptography;

namespace RetailManagementSystem.Services;

public record CardDetails(string Number, string Holder, int ExpiryMonth, int ExpiryYear, string Cvv);
public record PaymentResult(bool Approved, string? Reference, string? Last4, string Message);

/// <summary>
/// SIMULATED card payment gateway (no real money, no external call). It validates the card like a real
/// gateway would and approves or declines it. Card numbers are never stored or logged; only the last 4 digits.
/// Test cards:
///   4242 4242 4242 4242 -> approved
///   4000 0000 0000 0002 -> declined (card declined)
///   4000 0000 0000 9995 -> declined (insufficient funds)
///   any other Luhn-valid Visa (starts with 4) -> approved
/// </summary>
public class FakePaymentGateway
{
    public PaymentResult Charge(CardDetails card, double amount)
    {
        var digits = new string((card.Number ?? "").Where(char.IsDigit).ToArray());
        if (amount <= 0) return Decline("Invalid amount.");
        if (digits.Length is < 13 or > 19 || !Luhn(digits)) return Decline("The card number is not valid.");
        if (!digits.StartsWith('4')) return Decline("Only Visa cards are accepted.");
        if (string.IsNullOrWhiteSpace(card.Holder)) return Decline("Enter the name on the card.");
        if (card.ExpiryMonth is < 1 or > 12) return Decline("The expiry month is not valid.");
        var year = card.ExpiryYear < 100 ? 2000 + card.ExpiryYear : card.ExpiryYear;
        var lastValidDay = new DateTime(year, card.ExpiryMonth, 1).AddMonths(1);
        if (lastValidDay <= DateTime.Today) return Decline("The card has expired.");
        if (card.Cvv is null || card.Cvv.Length != 3 || !card.Cvv.All(char.IsDigit)) return Decline("The CVV must be 3 digits.");

        var last4 = digits[^4..];
        return digits switch
        {
            "4000000000000002" => new PaymentResult(false, null, last4, "Your card was declined by the bank."),
            "4000000000009995" => new PaymentResult(false, null, last4, "Insufficient funds on this card."),
            _ => new PaymentResult(true, "SIM-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(5)), last4, "Payment approved.")
        };
    }

    /// <summary>Simulated refund of an approved payment (e.g. the order could not be placed or was cancelled).</summary>
    public void Refund(string reference) { /* simulation: nothing to call */ }

    private static PaymentResult Decline(string why) => new(false, null, null, why);

    private static bool Luhn(string digits)
    {
        var sum = 0; var alt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (alt) { d *= 2; if (d > 9) d -= 9; }
            sum += d; alt = !alt;
        }
        return sum % 10 == 0;
    }
}
