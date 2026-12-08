using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Handles sending and verifying 6-digit email OTP codes.
/// </summary>
public class EmailVerification
{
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
        return Random.Shared.Next(100000, 1000000).ToString();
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
