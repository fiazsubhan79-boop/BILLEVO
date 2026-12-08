using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Handles user sign-up, login, and forgot-password workflows.
/// </summary>
public class Authentication
{
    public DatabaseConnection DbConnection { get; set; }
    public EmailVerification Verification { get; set; }

    public Authentication()
    {
        DbConnection = new DatabaseConnection();
        Verification = new EmailVerification(DbConnection, new EmailSender());
    }

    public Authentication(DatabaseConnection dbConnection, EmailVerification verification)
    {
        DbConnection = dbConnection;
        Verification = verification;
    }

    public string HashPassword(string password)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes);
    }

    public async Task<(bool Success, string Message, int UserId)> SignUpAsync(string name, string email, string password)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return (false, "Name, email, and password are required.", 0);
        }

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string checkQuery = "SELECT COUNT(1) FROM Users WHERE email = @Email;";
        await using (var checkCmd = new SqlCommand(checkQuery, connection))
        {
            checkCmd.Parameters.AddWithValue("@Email", email.Trim());
            int existingCount = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
            if (existingCount > 0)
            {
                return (false, "An account with this email already exists.", 0);
            }
        }

        const string insertQuery = @"
            INSERT INTO Users (name, email, password_hash, is_verified)
            OUTPUT INSERTED.user_id
            VALUES (@Name, @Email, @PasswordHash, 0);";

        int userId;
        await using (var insertCmd = new SqlCommand(insertQuery, connection))
        {
            insertCmd.Parameters.AddWithValue("@Name", name.Trim());
            insertCmd.Parameters.AddWithValue("@Email", email.Trim());
            insertCmd.Parameters.AddWithValue("@PasswordHash", HashPassword(password));
            userId = Convert.ToInt32(await insertCmd.ExecuteScalarAsync());
        }

        await Verification.SendVerificationCodeAsync(userId, email.Trim(), "AccountVerification");
        return (true, "Account created. Verification code sent to your email.", userId);
    }

    public async Task<(bool Success, string Message, User? User)> LoginAsync(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return (false, "Email and password are required.", null);
        }

        User? user = await GetUserByEmailAsync(email.Trim());
        if (user == null)
        {
            return (false, "Invalid email or password.", null);
        }

        if (user.PasswordHash != HashPassword(password))
        {
            return (false, "Invalid email or password.", null);
        }

        if (!user.IsVerified)
        {
            return (false, "Account is not verified. Please verify your email first.", null);
        }

        return (true, "Login successful.", user);
    }

    public async Task<(bool Success, string Message)> ForgotPasswordAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return (false, "Email is required.");
        }

        User? user = await GetUserByEmailAsync(email.Trim());
        if (user == null)
        {
            return (false, "No account found with that email.");
        }

        await Verification.SendVerificationCodeAsync(user.UserId, user.Email, "PasswordReset");
        return (true, "Password reset verification code sent to your email.");
    }

    public async Task<(bool Success, string Message)> ResetPasswordAsync(string email, string otpCode, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(otpCode) || string.IsNullOrWhiteSpace(newPassword))
        {
            return (false, "Email, verification code, and new password are required.");
        }

        User? user = await GetUserByEmailAsync(email.Trim());
        if (user == null)
        {
            return (false, "No account found with that email.");
        }

        bool isCodeValid = await Verification.VerifyCodeAsync(user.UserId, otpCode.Trim(), "PasswordReset");
        if (!isCodeValid)
        {
            return (false, "Invalid or expired verification code.");
        }

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string updateQuery = "UPDATE Users SET password_hash = @PasswordHash WHERE user_id = @UserId;";
        await using var cmd = new SqlCommand(updateQuery, connection);
        cmd.Parameters.AddWithValue("@PasswordHash", HashPassword(newPassword));
        cmd.Parameters.AddWithValue("@UserId", user.UserId);
        await cmd.ExecuteNonQueryAsync();

        return (true, "Password reset successfully.");
    }

    public async Task<User?> GetUserByEmailAsync(string email)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT user_id, name, email, password_hash, is_verified
            FROM Users
            WHERE email = @Email;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@Email", email);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new User
        {
            UserId = reader.GetInt32(0),
            Name = reader.GetString(1),
            Email = reader.GetString(2),
            PasswordHash = reader.GetString(3),
            IsVerified = reader.GetBoolean(4)
        };
    }
}
