using System.ComponentModel.DataAnnotations;

// DTO (Data Transfer Object): only carries Email and Password from frontend to backend
public class LoginRequest
{
    // [Required] = field cannot be empty; [EmailAddress] = must be a valid email format
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; set; } = "";

    // Empty constructor: ASP.NET uses this automatically to create the object from JSON
    public LoginRequest()
    {
    }

    // Parameterized constructor: lets us create LoginRequest(email, password) in code
    public LoginRequest(string email, string password)
    {
        Email = email;
        Password = password;
    }
}
