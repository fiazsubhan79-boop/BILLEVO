using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/otp")]
public class AuthController : ControllerBase
{
    private readonly EmailVerification _emailVerification;

    public AuthController(EmailVerification emailVerification)
    {
        _emailVerification = emailVerification;
    }

    [HttpPost("send")]
    public async Task<IActionResult> SendOtp([FromBody] SendOtpRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { ok = false, error = "Email address is required." });
        }

        try
        {
            var (success, message) = await _emailVerification.SendOtpToEmailAsync(
                request.Email,
                string.IsNullOrWhiteSpace(request.Purpose) ? "AccountVerification" : request.Purpose);

            if (!success)
            {
                return BadRequest(new { ok = false, error = message });
            }

            return Ok(new { ok = true, message });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[OTP][SEND ERROR] {ex.Message}");
            return StatusCode(500, new
            {
                ok = false,
                error = $"Failed to send OTP email via Gmail SMTP: {ex.Message}"
            });
        }
    }

    [HttpPost("verify")]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new { ok = false, error = "Email and 6-digit code are required." });
        }

        var (success, message) = await _emailVerification.VerifyOtpByEmailAsync(
            request.Email,
            request.Code,
            string.IsNullOrWhiteSpace(request.Purpose) ? "AccountVerification" : request.Purpose);

        if (!success)
        {
            return BadRequest(new { ok = false, error = message });
        }

        return Ok(new { ok = true, message });
    }
}
