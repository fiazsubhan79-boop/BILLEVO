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

    [HttpGet("by-email")]
    public async Task<IActionResult> GetByEmail([FromQuery] string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return BadRequest(new { ok = false, error = "Email is required." });
        }

        try
        {
            var user = await _authentication.GetUserByEmailAsync(email.Trim());
            if (user == null)
            {
                return NotFound(new { ok = false, error = "User not found." });
            }

            return Ok(new
            {
                ok = true,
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
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
    }

    public class EnsureUserPayload
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Password { get; set; }
    }

    [HttpPost("ensure-user")]
    public async Task<IActionResult> EnsureUser([FromBody] EnsureUserPayload request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { ok = false, error = "Email is required." });
        }

        try
        {
            string email = request.Email.Trim();
            var existing = await _authentication.GetUserByEmailAsync(email);
            if (existing != null)
            {
                return Ok(new
                {
                    ok = true,
                    user = new
                    {
                        userId = existing.UserId,
                        name = existing.Name,
                        email = existing.Email,
                        isVerified = existing.IsVerified
                    }
                });
            }

            string name = string.IsNullOrWhiteSpace(request.Name) ? email.Split('@')[0] : request.Name.Trim();
            string password = string.IsNullOrWhiteSpace(request.Password) ? Guid.NewGuid().ToString("N") : request.Password;

            var dbConn = _authentication.DbConnection;
            await using var connection = dbConn.CreateConnection();
            await connection.OpenAsync();

            const string insertQuery = @"
                INSERT INTO Users (name, email, password_hash, is_verified)
                VALUES (@Name, @Email, @PasswordHash, 1);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            int userId;
            await using (var cmd = new Microsoft.Data.SqlClient.SqlCommand(insertQuery, connection))
            {
                cmd.Parameters.AddWithValue("@Name", name);
                cmd.Parameters.AddWithValue("@Email", email);
                cmd.Parameters.AddWithValue("@PasswordHash", _authentication.HashPassword(password));
                userId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            }

            return Ok(new
            {
                ok = true,
                user = new
                {
                    userId,
                    name,
                    email,
                    isVerified = true
                }
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AUTH][ENSURE-USER ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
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
