using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using prack_8;
using prack_8.Models;

namespace prack_8.Service
{
    public class RefreshTokenSer
    {
        private readonly JwtTokenSer _jwtToken;

        private readonly ApiJwtRefreshTaskDatebaseContext _context;
        public RefreshTokenSer(ApiJwtRefreshTaskDatebaseContext context, JwtTokenSer jwtToken) 
        {
            _context = context;
            _jwtToken = jwtToken;
        }

        public string GenerateRefreshToken()
        {
            var bytesRefreshToken = RandomNumberGenerator.GetBytes(32);
            return Convert.ToBase64String(bytesRefreshToken);
        }

        public string GenerateHashRefreshToken(string refreshToken)
        {
           var bytesRefreshToken = Encoding.UTF8.GetBytes(refreshToken);
           var hashToken = SHA256.HashData(bytesRefreshToken);
           return Convert.ToHexString(hashToken);
        }


        public TokenDuo? RotateRefreshToken(string refreshToken)
        {
            var hashToken = GenerateHashRefreshToken(refreshToken);

            var refToken = _context.RefreshTokens.FirstOrDefault(r => r.TokenHash == hashToken);
            if (refToken == null)
            {
                return null;
            }

            if (refToken.ExpiresAt <= DateTime.UtcNow)
            {
                return null;
            }

            var refTokenUser = _context.Users.Find(refToken.UserId);

            if (refTokenUser == null)
            {
                return null;
            }

            using var transaction = _context.Database.BeginTransaction();

            var deleteRefreshToken = _context.RefreshTokens.Where(r => r.Id == refToken.Id && r.ExpiresAt > DateTime.UtcNow).ExecuteDelete();

            if (deleteRefreshToken != 1)
            {
                return null;
            }

            string newRefreshToken = GenerateRefreshToken();
            string newRefreshTokenHash = GenerateHashRefreshToken(newRefreshToken);

            var createNewRefeshToken = new RefreshToken
            {
                UserId = refTokenUser.Id,
                TokenHash = newRefreshTokenHash,
                ExpiresAt = DateTime.UtcNow.AddDays(7)
            };

            _context.RefreshTokens.Add(createNewRefeshToken);
            _context.SaveChanges();

            string newJwtToken = _jwtToken.GenerateJwtToken(refTokenUser);

            transaction.Commit();

            return new TokenDuo(newJwtToken, newRefreshToken);
        }
    }
}
