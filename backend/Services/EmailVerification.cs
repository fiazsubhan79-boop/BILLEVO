using System;
using System.Collections.Concurrent;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Handles sending and verifying 6-digit email OTP codes.
/// </summary>
public class EmailVerification
{
    private sealed class PendingOtpEntry
    {
        public string Code { get; set; } = string.Empty;
        public string Purpose { get; set; } = "AccountVerification";
        public DateTimeOffset ExpiresAt { get; set; }
        public bool Used { get; set; }
        public int FailedAttempts { get; set; }
    }

    private static readonly ConcurrentDictionary<string, PendingOtpEntry> ActiveOtps = new();
    private const int MaxFailedAttempts = 5;

    public DatabaseConnection DbConnection { get; set; }
    public EmailSender MailSender { get; set; }

    public EmailVerification()
    {
        DbConnection = new DatabaseConnection();
        MailSender = new EmailSender();
    }

    public EmailVerification(DatabaseConnection dbConnection, EmailSender mailSender)
    {
        DbConnection = dbConnection;
        MailSender = mailSender;
    }

    public string GenerateOtpCode()
    {
        return RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
    }

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        try
        {
            var addr = new MailAddress(email.Trim());
            return string.Equals(addr.Address, email.Trim(), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static string BuildStoreKey(string email, string purpose)
    {
        string normalizedEmail = email.Trim().ToLowerInvariant();
        string normalizedPurpose = string.IsNullOrWhiteSpace(purpose)
            ? "AccountVerification"
            : purpose.Trim();
        return $"{normalizedEmail}::{normalizedPurpose}";
    }

    public async Task<(bool Success, string Message)> SendOtpToEmailAsync(string email, string purpose = "AccountVerification")
    {
        if (!IsValidEmail(email))
        {
            return (false, "Please provide a valid email address.");
        }

        string cleanEmail = email.Trim();
        string resolvedPurpose = string.IsNullOrWhiteSpace(purpose) ? "AccountVerification" : purpose.Trim();
        string code = GenerateOtpCode();
        DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddMinutes(10);

        string subject = resolvedPurpose switch
        {
            "PasswordReset" => "BILLEVO - Password Reset Code",
            "LoginVerification" => "BILLEVO - Login Verification Code",
            _ => "BILLEVO - Email Verification Code"
        };

        string body =
            $"Your BILLEVO 6-digit verification code is: {code}\n\n" +
            "This code will expire in 10 minutes.\n" +
            "If you did not request this code, please ignore this email.";

        await MailSender.SendEmailAsync(cleanEmail, subject, body);

        string key = BuildStoreKey(cleanEmail, resolvedPurpose);
        ActiveOtps[key] = new PendingOtpEntry
        {
            Code = code,
            Purpose = resolvedPurpose,
            ExpiresAt = expiresAt,
            Used = false,
            FailedAttempts = 0
        };

        // Best-effort persistence to SQL Server when database and user record exist
        try
        {
            int? userId = await TryGetUserIdByEmailAsync(cleanEmail);
            if (userId.HasValue)
            {
                await SaveOtpToDatabaseAsync(userId.Value, code, DateTime.Now.AddMinutes(10), resolvedPurpose);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[OTP][DB-Fallback] Skipping SQL persistence: {ex.Message}");
        }

        return (true, $"Verification code sent to {cleanEmail}.");
    }

    public async Task<(bool Success, string Message)> VerifyOtpByEmailAsync(string email, string code, string purpose = "AccountVerification")
    {
        if (!IsValidEmail(email))
        {
            return (false, "Invalid email address.");
        }

        string cleanCode = (code ?? string.Empty).Trim();
        if (cleanCode.Length != 6 || !cleanCode.All(char.IsAsciiDigit))
        {
            return (false, "Please enter a valid 6-digit verification code.");
        }

        string cleanEmail = email.Trim();
        string resolvedPurpose = string.IsNullOrWhiteSpace(purpose) ? "AccountVerification" : purpose.Trim();
        string key = BuildStoreKey(cleanEmail, resolvedPurpose);

        if (ActiveOtps.TryGetValue(key, out PendingOtpEntry? entry))
        {
            if (entry.Used)
            {
                return (false, "This verification code has already been used. Please request a new one.");
            }

            if (DateTimeOffset.UtcNow > entry.ExpiresAt)
            {
                ActiveOtps.TryRemove(key, out _);
                return (false, "Verification code has expired. Please request a new code.");
            }

            if (!CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(entry.Code),
                    System.Text.Encoding.UTF8.GetBytes(cleanCode)))
            {
                entry.FailedAttempts++;
                if (entry.FailedAttempts >= MaxFailedAttempts)
                {
                    ActiveOtps.TryRemove(key, out _);
                    return (false, "Too many incorrect attempts. Please request a new verification code.");
                }

                return (false, "Invalid verification code. Please check your Gmail and try again.");
            }

            entry.Used = true;
            ActiveOtps.TryRemove(key, out _);

            // Best-effort SQL sync
            try
            {
                int? userId = await TryGetUserIdByEmailAsync(cleanEmail);
                if (userId.HasValue)
                {
                    await VerifyCodeAsync(userId.Value, cleanCode, resolvedPurpose);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OTP][DB-Sync] Skipping SQL sync: {ex.Message}");
            }

            return (true, "Email verified successfully.");
        }

        // Fall back to SQL Server OTP table if server restarted or OTP was created directly via DB
        try
        {
            int? userId = await TryGetUserIdByEmailAsync(cleanEmail);
            if (userId.HasValue && await VerifyCodeAsync(userId.Value, cleanCode, resolvedPurpose))
            {
                return (true, "Email verified successfully.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[OTP][DB-Check] SQL verification unavailable: {ex.Message}");
        }

        return (false, "No active verification code found or the code is invalid. Please request a new code.");
    }

    private SqlConnection CreateFastConnection()
    {
        var builder = new SqlConnectionStringBuilder(DbConnection.ConnectionString)
        {
            ConnectTimeout = 2
        };
        return new SqlConnection(builder.ConnectionString);
    }

    private async Task<int?> TryGetUserIdByEmailAsync(string email)
    {
        await using var connection = CreateFastConnection();
        await connection.OpenAsync();

        const string query = "SELECT TOP 1 user_id FROM Users WHERE email = @Email;";
        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@Email", email);

        object? result = await cmd.ExecuteScalarAsync();
        if (result == null || result == DBNull.Value)
        {
            return null;
        }

        return Convert.ToInt32(result);
    }

    private async Task SaveOtpToDatabaseAsync(int userId, string code, DateTime expiryTime, string purpose)
    {
        await using var connection = CreateFastConnection();
        await connection.OpenAsync();

        const string query = @"
            INSERT INTO OTP (user_id, verification_code, expiry_time, used_status, purpose)
            VALUES (@UserId, @Code, @ExpiryTime, 0, @Purpose);";

        await using var command = new SqlCommand(query, connection);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Code", code);
        command.Parameters.AddWithValue("@ExpiryTime", expiryTime);
        command.Parameters.AddWithValue("@Purpose", purpose);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<string> SendVerificationCodeAsync(int userId, string toEmail, string purpose = "AccountVerification")
    {
        string code = GenerateOtpCode();
        DateTime expiryTime = DateTime.Now.AddMinutes(10);

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            INSERT INTO OTP (user_id, verification_code, expiry_time, used_status, purpose)
            VALUES (@UserId, @Code, @ExpiryTime, 0, @Purpose);";

        await using var command = new SqlCommand(query, connection);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Code", code);
        command.Parameters.AddWithValue("@ExpiryTime", expiryTime);
        command.Parameters.AddWithValue("@Purpose", purpose);
        await command.ExecuteNonQueryAsync();

        string subject = purpose == "PasswordReset"
            ? "BILLEVO - Password Reset Code"
            : "BILLEVO - Email Verification Code";

        string body = $"Your 6-digit verification code is: {code}\nThis code will expire in 10 minutes.";
        await MailSender.SendEmailAsync(toEmail, subject, body);

        return code;
    }

    public async Task<bool> VerifyCodeAsync(int userId, string code, string purpose = "AccountVerification")
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string selectQuery = @"
            SELECT TOP 1 otp_id
            FROM OTP
            WHERE user_id = @UserId
              AND verification_code = @Code
              AND purpose = @Purpose
              AND used_status = 0
              AND expiry_time >= @Now
            ORDER BY otp_id DESC;";

        int? otpId = null;
        await using (var selectCommand = new SqlCommand(selectQuery, connection))
        {
            selectCommand.Parameters.AddWithValue("@UserId", userId);
            selectCommand.Parameters.AddWithValue("@Code", code);
            selectCommand.Parameters.AddWithValue("@Purpose", purpose);
            selectCommand.Parameters.AddWithValue("@Now", DateTime.Now);

            object? result = await selectCommand.ExecuteScalarAsync();
            if (result != null && result != DBNull.Value)
            {
                otpId = Convert.ToInt32(result);
            }
        }

        if (otpId == null)
        {
            return false;
        }

        const string markUsedQuery = "UPDATE OTP SET used_status = 1 WHERE otp_id = @OtpId;";
        await using (var updateOtpCommand = new SqlCommand(markUsedQuery, connection))
        {
            updateOtpCommand.Parameters.AddWithValue("@OtpId", otpId.Value);
            await updateOtpCommand.ExecuteNonQueryAsync();
        }

        if (purpose == "AccountVerification")
        {
            const string verifyUserQuery = "UPDATE Users SET is_verified = 1 WHERE user_id = @UserId;";
            await using var updateUserCommand = new SqlCommand(verifyUserQuery, connection);
            updateUserCommand.Parameters.AddWithValue("@UserId", userId);
            await updateUserCommand.ExecuteNonQueryAsync();
        }

        return true;
    }
}
