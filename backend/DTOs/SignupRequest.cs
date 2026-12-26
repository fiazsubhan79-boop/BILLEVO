using System.ComponentModel.DataAnnotations;

// Encapsulation: Signup DTO
public class SignupRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(4, ErrorMessage = "Password must be at least 4 characters.")]
    public string Password { get; set; } = "";

    // Polymorphism: constructor overloading
    public SignupRequest()
    {
    }

    public SignupRequest(string name, string email, string password)
    {
        Name = name;
        Email = email;
        Password = password;
    }
}
