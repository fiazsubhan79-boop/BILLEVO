using System.ComponentModel.DataAnnotations;

// DTO (Data Transfer Object): carries Name, Email, and Password when a new user signs up
public class SignupRequest
{
    // [Required] = name cannot be empty; [StringLength] = matches Users.name NVARCHAR(100) in SQL
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
    public string Name { get; set; } = "";

    // [EmailAddress] = checks that the input looks like a valid email (e.g., user@gmail.com)
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email.")]
    public string Email { get; set; } = "";

    // [MinLength(4)] = ensures the password is at least 4 characters long
    [Required(ErrorMessage = "Password is required.")]
    [MinLength(4, ErrorMessage = "Password must be at least 4 characters.")]
    public string Password { get; set; } = "";

    // Empty constructor: ASP.NET uses this automatically to build the object from JSON
    public SignupRequest()
    {
    }

    // Parameterized constructor: lets us create SignupRequest(name, email, password) in code
    public SignupRequest(string name, string email, string password)
    {
        Name = name;
        Email = email;
        Password = password;
    }
}
