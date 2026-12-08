/// <summary>
/// Represents an application user account.
/// </summary>
public class User
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsVerified { get; set; }

    public User()
    {
    }

    public User(int userId, string name, string email, string passwordHash, bool isVerified)
    {
        UserId = userId;
        Name = name;
        Email = email;
        PasswordHash = passwordHash;
        IsVerified = isVerified;
    }
}
