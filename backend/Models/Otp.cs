using System;

/// <summary>
/// Model class representing a row from the OTP table in the database.
/// </summary>
public class Otp
{
    // Primary key from the OTP table (otp_id)
    public int OtpId { get; set; }

    // Foreign key linking this OTP to a user in the Users table (user_id)
    public int UserId { get; set; }

    // The 6-digit code sent to the user's email (verification_code)
    public string VerificationCode { get; set; } = string.Empty;

    // Date and time after which this code can no longer be used (expiry_time)
    public DateTime ExpiryTime { get; set; }

    // Tracks whether the OTP has already been used (used_status)
    public bool UsedStatus { get; set; }

    // Why the OTP was generated, e.g. AccountVerification or PasswordReset (purpose)
    public string Purpose { get; set; } = "AccountVerification";

    // Default constructor: creates an empty Otp object
    public Otp()
    {
    }

    // Parameterized constructor: creates an Otp object with all fields set
    public Otp(
        int otpId,
        int userId,
        string verificationCode,
        DateTime expiryTime,
        bool usedStatus = false,
        string purpose = "AccountVerification")
    {
        OtpId = otpId;
        UserId = userId;
        VerificationCode = verificationCode;
        ExpiryTime = expiryTime;
        UsedStatus = usedStatus;
        Purpose = purpose;
    }

    // Helper method: returns true if the current time has passed ExpiryTime
    public bool IsExpired()
    {
        return DateTime.Now > ExpiryTime;
    }

    // Helper method: an OTP is valid only if it has not been used and is not expired
    public bool IsValid()
    {
        return !UsedStatus && !IsExpired();
    }
}
