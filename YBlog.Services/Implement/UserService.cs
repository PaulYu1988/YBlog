using Microsoft.EntityFrameworkCore;
using YBlog.Models.Database;
using YBlog.Models.Enums;
using YBlog.Models.Queries;
using YBlog.Models.Requests;
using YBlog.Services.Extensions;

namespace YBlog.Services.Implement
{
    public class UserService : IUserService
    {
        protected YBlogContext _context;
        public UserService(YBlogContext context)
        {
            _context = context;
        }
        public async Task<bool> RegisterAsync(User user, UserCredential userCredential)
        {
            var result = false;
            _context.Users.Add(user);
            result = await _context.SaveChangesAsync() > 0;
            if (result)
            {
                userCredential.UserId = user.Id;
                userCredential.Password = PasswordHasher.Hash(userCredential.Password);
                _context.UserCredentials.Add(userCredential);
                result = await _context.SaveChangesAsync() > 0;
            }
            return result;
        }

        public async Task<List<User>> GetAsync(UserPagedQuery query)
        {
            var queryable = _context.Users.AsQueryable();
            if (!string.IsNullOrWhiteSpace(query.Nickname))
            {
                queryable = queryable.Where(x => x.Nickname.Contains(query.Nickname));
            }
            if (query.Type.HasValue)
            {
                queryable = queryable.Where(x => x.Type == query.Type);
            }
            if (query.Status.HasValue)
            {
                queryable = queryable.Where(x => x.Status == query.Status);
            }
            var items = await queryable.OrderByDescending(x => x.Id).ToPagedListAsync(query);
            return items;
        }

        public Task<User?> GetByIdAsync(int id)
        {
            return _context.Users.FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<bool> IsUsernameExistAsync(string username)
        {
            var item = await _context.UserCredentials.FirstOrDefaultAsync(x => x.Username == username);
            return item != null ? true : false;
        }

        public async Task<UserCredential?> LoginAsync(LoginRequest request, string token)
        {
            var userCredential = await _context.UserCredentials.FirstOrDefaultAsync(x => x.Username == request.Username);
            if (userCredential == null || !PasswordHasher.Verify(userCredential.Password, request.Password ?? string.Empty, out var needsRehash))
            {
                return null;
            }
            var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == userCredential.UserId);
            if (user == null)
            {
                return null;
            }
            // 禁用用户不做任何写入（不重算密码哈希、不签发 token），交由调用方返回禁用提示
            if (user.Status == (int)EnumUserStatuses.Disabled)
            {
                return userCredential;
            }
            if (needsRehash)
            {
                userCredential.Password = PasswordHasher.Hash(request.Password ?? string.Empty);
            }
            if (request.StayLogin)
            {
                userCredential.Token = token;
                userCredential.TokenExpirationTime = DateTime.Now.AddDays(30);
            }
            else
            {
                userCredential.Token = string.Empty;
                userCredential.TokenExpirationTime = DateTime.Now;
            }
            await _context.SaveChangesAsync();
            return userCredential;
        }

        public async Task<bool> UpdateAsync(UserRequest request)
        {
            var result = false;
            if (request.Id.HasValue)
            {
                var curr = await _context.Users.FirstOrDefaultAsync(x => x.Id == request.Id);
                if (curr != null)
                {
                    curr.Introduction = request.Introduction;
                    curr.Avatar = request.Avatar;
                    curr.Email = request.Email;
                    curr.Mobile = request.Mobile;
                    curr.Job = request.Job;
                    curr.Nickname = request.Nickname ?? curr.Id.ToString();
                    if (request.Type.HasValue)
                    {
                        curr.Type = request.Type.Value;
                    }
                    if (request.Status.HasValue)
                    {
                        curr.Status = request.Status.Value;
                    }
                    curr.LastModifiedAt = DateTime.Now;
                    result = (await _context.SaveChangesAsync()) > 0;
                }
            }
            return result;
        }

        public async Task<UserCredential?> GetUserCredentialByUserId(int id)
        {
            return await _context.UserCredentials.FirstOrDefaultAsync(x => x.UserId == id);
        }

        public async Task<bool> ChangePasswordAsync(int id, string password)
        {
            var result = false;
            var curr = await _context.UserCredentials.FirstOrDefaultAsync(x => x.UserId == id);
            if (curr != null)
            {
                curr.Password = PasswordHasher.Hash(password);
                curr.LastModifiedAt = DateTime.Now;
                result = (await _context.SaveChangesAsync()) > 0;
            }
            return result;
        }

        public async Task<bool> RevokeTokenAsync(int userId)
        {
            var curr = await _context.UserCredentials.FirstOrDefaultAsync(x => x.UserId == userId);
            if (curr == null)
            {
                return false;
            }
            curr.Token = string.Empty;
            curr.TokenExpirationTime = DateTime.Now;
            curr.LastModifiedAt = DateTime.Now;
            return (await _context.SaveChangesAsync()) > 0;
        }

        public async Task<User?> UpdateLastLoginedAtAsync(int id)
        {
            var curr = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (curr != null)
            {
                curr.LastLoginedAt = DateTime.Now;
                await _context.SaveChangesAsync();
            }
            return curr;
        }

        public async Task<bool> IsNicknameExistAsync(string nickname, int id)
        {
            var item = await _context.Users.FirstOrDefaultAsync(x => x.Id != id && x.Nickname == nickname);
            return item != null ? true : false;
        }

        public async Task<List<UserCredential>> GetUserCredentialsByUserIds(int[] ids)
        {
            return await _context.UserCredentials.Where(x => ids.Contains(x.UserId)).ToListAsync();
        }
    }
}
