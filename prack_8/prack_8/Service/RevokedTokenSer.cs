using Microsoft.EntityFrameworkCore;

namespace prack_8.Service
{
    public class RevokedTokenSer
    {
        private readonly ApiJwtRefreshTaskDatebaseContext _context;

        public RevokedTokenSer(ApiJwtRefreshTaskDatebaseContext context)
        {
            _context = context;
        }

        public void RevokeToken(string jti, DateTime expAt)
        {
            var revokeToken = new RevokedToken
            {
                Jti = jti,
                ExpiresAt = expAt
            };

            _context.Add(revokeToken);
            _context.SaveChanges();
        }

        public bool IsRevokedToken(string jti)
        {
            _context.RevokedTokens.Where(r => r.ExpiresAt < DateTime.UtcNow).ExecuteDelete();

            return _context.RevokedTokens.Any(r => r.Jti == jti);
        }

    }
}

