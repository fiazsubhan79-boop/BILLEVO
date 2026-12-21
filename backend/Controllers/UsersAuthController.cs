using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/auth")]
public class UsersAuthController : ControllerBase
{
    private readonly Authentication _authentication;

    public UsersAuthController(Authentication authentication)
    {
        _authentication = authentication;
    }

    [HttpPost("signup")]
    public async Task<IActionResult> SignUp([FromBody] SignupRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { ok = false, error = "Name, email, and password are required." });
        }

        try
        {
            var (success, message, userId) = await _authentication.SignUpAsync(
                request.Name,
                request.Email,
                request.Password);

            if (!success)
            {
                return BadRequest(new { ok = false, error = message });
            }

            return Ok(new { ok = true, message, userId });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AUTH][SIGNUP ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { ok = false, error = "Email and password are required." });
        }

        try
        {
            var (success, message, user) = await _authentication.LoginAsync(
                request.Email,
                request.Password);

            if (!success || user == null)
            {
                return BadRequest(new { ok = false, error = message });
            }

            return Ok(new
            {
                ok = true,
                message,
                user = new
                {
                    userId = user.UserId,
                    name = user.Name,
                    email = user.Email,
                    isVerified = user.IsVerified
                }
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AUTH][LOGIN ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
    }
}
