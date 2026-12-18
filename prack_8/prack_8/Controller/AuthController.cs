using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using prack_8.Models;
using prack_8;
using Microsoft.EntityFrameworkCore;
using RegisterRequest = prack_8.Models.RegisterRequest;
using prack_8.Service;


namespace prack_8.Controller
{
    [ApiController]
    [Route("api/v1/auth")]
    public class AuthController : ControllerBase
    {
        private readonly ApiJwtRefreshTaskDatebaseContext _context;
        private readonly IPasswordHasher<User> _hasher;

        private readonly RefreshTokenSer _refreshTokenSer;

        private readonly JwtTokenSer _jwtTokenSer;
        private readonly RevokedTokenSer _revokedTokenSer;



        public AuthController(ApiJwtRefreshTaskDatebaseContext context, IPasswordHasher<User> hasher, RefreshTokenSer refreshTokenSer, JwtTokenSer jwtToken, RevokedTokenSer revokedTokenSer)
        {
            _context = context;
            _hasher = hasher;
            _refreshTokenSer = refreshTokenSer;
            _jwtTokenSer = jwtToken;
            _revokedTokenSer = revokedTokenSer;
        }


        [HttpPost("register")]
        public IActionResult Register([FromBody] RegisterRequest request)
        {
            if (_context.Users.Any(u => u.Login == request.Login))
            {
                return Conflict("Логин уже существует");
            }

            var user = new User { 
                Login = request.Login,
                Role = "User"
            };
            user.PasswordHash = _hasher.HashPassword(user, request.Password);

            _context.Add(user);
            _context.SaveChanges();
            return Ok("Пользователь зарегистрирован");
        }


        [HttpPost("login")]
        public IActionResult Login([FromBody] RegisterRequest request)
        {
            var user = _context.Users.FirstOrDefault(u => u.Login == request.Login);

            if (user == null)
            {
                return Unauthorized("Неверная пара логин/пароль");
            }


            var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                return Unauthorized("Неверная пара логин/пароль");
            }

            string refToken = _refreshTokenSer.GenerateRefreshToken();
            string refTokenHash = _refreshTokenSer.GenerateHashRefreshToken(refToken);
            var newRefToken = new RefreshToken
            {
                UserId = user.Id,
                TokenHash = refTokenHash,
                ExpiresAt = DateTime.UtcNow.AddDays(7)
            };
            _context.Add(newRefToken);
            _context.SaveChanges();


            var token = _jwtTokenSer.GenerateJwtToken(user);
            return Ok(new
            {
                access_token = token,
                refresh_token = refToken
            });
        }

        [HttpPost("refresh")]
        public IActionResult Refresh([FromBody] RefreshRequest refreshRequest)
        {
            var tokenDuo = _refreshTokenSer.RotateRefreshToken(refreshRequest.refresh_token);

            if (tokenDuo == null)
            {
                return Unauthorized();
            }

            string token = tokenDuo.access_token;
            string refToken = tokenDuo.refresh_token;

            return Ok(new
            {
                access_token = token,
                refresh_token = refToken
            });
        }


        [HttpPost("logout")]
        [Authorize]
        public IActionResult Logout([FromBody] RefreshRequest refreshRequest)
        {
            var login = User.Identity?.Name;
            var user = _context.Users.FirstOrDefault(u => u.Login == login);

            var jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            var exp = User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;

            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(jti) || !long.TryParse(exp, out long expSeconds))
            {
                return Unauthorized();
            }

            var refreshHash = _refreshTokenSer.GenerateHashRefreshToken(refreshRequest.refresh_token);
            
            var refToken = _context.RefreshTokens.FirstOrDefault(r => r.TokenHash == refreshHash);

            if (refToken  == null || refToken.ExpiresAt < DateTime.UtcNow)
            {
                return Unauthorized();
            }

            if (refToken.UserId != user.Id)
            {
                return Forbid();
            }

            using var transaction = _context.Database.BeginTransaction();

            var deleteRefreshToken = _context.RefreshTokens.Where(r => r.Id == refToken.Id && r.ExpiresAt > DateTime.UtcNow).ExecuteDelete();

            if (deleteRefreshToken != 1)
            {
                return Unauthorized();
            }

            var expAt = DateTimeOffset.FromUnixTimeSeconds(expSeconds).UtcDateTime;

            _revokedTokenSer.RevokeToken(jti, expAt);
            transaction.Commit();
            return NoContent();
        }
    }
}
