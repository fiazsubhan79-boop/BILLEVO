using System.ComponentModel.DataAnnotations;

public class SendOtpRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    public string Purpose { get; set; } = "AccountVerification";
}

public class VerifyOtpRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Code { get; set; } = string.Empty;

    public string Purpose { get; set; } = "AccountVerification";
}
