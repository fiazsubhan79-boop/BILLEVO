using System;
using System.Security.Cryptography;
using System.Text;

// Static helper class: we can call PasswordHelper.HashPassword(...) without creating an object
public static class PasswordHelper
{
    // Converts a plain password into a 64-character SHA-256 hash so we never store plain passwords
    public static string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Password cannot be empty.");
        }

        // Turn the string into bytes, then compute its one-way SHA-256 hash
        byte[] bytes = Encoding.UTF8.GetBytes(password);
        byte[] hash = SHA256.HashData(bytes);

        // Convert the hash bytes into a readable lowercase hex string
        return Convert.ToHexString(hash).ToLower();
    }

    // Compares the entered password against the saved hash from the database
    public static bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
        {
            return false;
        }

        // Hash the entered password the same way and check if both hashes match
        string enteredHash = HashPassword(password);
        return enteredHash == storedHash.Trim().ToLower();
    }
}
