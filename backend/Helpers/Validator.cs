using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;

/// <summary>
/// Provides centralized input validation and normalization helpers across BILLEVO.
/// </summary>
public class Validator
{
    private static readonly Dictionary<string, string> AllowedBillingCycles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Weekly"] = "Weekly",
        ["Monthly"] = "Monthly",
        ["Quarterly"] = "Quarterly",
        ["Yearly"] = "Yearly"
    };

    private static readonly Dictionary<string, string> AllowedSubscriptionStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Active"] = "Active",
        ["Inactive"] = "Inactive",
        ["Paused"] = "Paused",
        ["Cancelled"] = "Cancelled"
    };

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        string trimmed = email.Trim();
        try
        {
            var address = new MailAddress(trimmed);
            return string.Equals(address.Address, trimmed, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsValidPassword(string? password, int minLength = 4)
    {
        return !string.IsNullOrWhiteSpace(password) && password.Length >= minLength;
    }

    public static bool IsValidOtpCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        string trimmed = code.Trim();
        return trimmed.Length == 6 && trimmed.All(char.IsAsciiDigit);
    }

    public static bool IsPositiveAmount(decimal amount)
    {
        return amount > 0m;
    }

    public static bool IsValidBillingCycle(string? billingCycle)
    {
        return !string.IsNullOrWhiteSpace(billingCycle) &&
               AllowedBillingCycles.ContainsKey(billingCycle.Trim());
    }

    public static string NormalizeBillingCycle(string? billingCycle)
    {
        if (string.IsNullOrWhiteSpace(billingCycle))
        {
            return "Monthly";
        }

        return AllowedBillingCycles.TryGetValue(billingCycle.Trim(), out string? normalized)
            ? normalized
            : billingCycle.Trim();
    }

    public static bool IsValidSubscriptionStatus(string? status)
    {
        return !string.IsNullOrWhiteSpace(status) &&
               AllowedSubscriptionStatuses.ContainsKey(status.Trim());
    }

    public static string NormalizeSubscriptionStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return "Active";
        }

        return AllowedSubscriptionStatuses.TryGetValue(status.Trim(), out string? normalized)
            ? normalized
            : status.Trim();
    }

    public static (bool IsValid, string ErrorMessage) ValidateSubscriptionRequest(SubscriptionRequest? request)
    {
        if (request == null)
        {
            return (false, "Subscription request payload is required.");
        }

        if (request.UserId <= 0)
        {
            return (false, "A valid user ID is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return (false, "Subscription name is required.");
        }

        if (request.Name.Trim().Length > 100)
        {
            return (false, "Subscription name cannot exceed 100 characters.");
        }

        if (!IsPositiveAmount(request.Amount))
        {
            return (false, "Subscription amount must be greater than zero.");
        }

        if (!IsValidBillingCycle(request.BillingCycle))
        {
            return (false, "Billing cycle must be Weekly, Monthly, Quarterly, or Yearly.");
        }

        if (request.DueDate == default)
        {
            return (false, "A valid due date is required.");
        }

        string resolvedStatus = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status;
        if (!IsValidSubscriptionStatus(resolvedStatus))
        {
            return (false, "Status must be Active, Inactive, Paused, or Cancelled.");
        }

        return (true, string.Empty);
    }

    public static (bool IsValid, string ErrorMessage) ValidateResetPasswordRequest(ResetPasswordRequest? request)
    {
        if (request == null)
        {
            return (false, "Reset password request payload is required.");
        }

        if (!IsValidEmail(request.Email))
        {
            return (false, "Please provide a valid email address.");
        }

        if (!IsValidOtpCode(request.OtpCode))
        {
            return (false, "Please provide a valid 6-digit verification code.");
        }

        if (!IsValidPassword(request.NewPassword))
        {
            return (false, "New password must be at least 4 characters long.");
        }

        if (!string.IsNullOrEmpty(request.ConfirmPassword) && request.NewPassword != request.ConfirmPassword)
        {
            return (false, "New password and confirmation password do not match.");
        }

        return (true, string.Empty);
    }
}
