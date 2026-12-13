using ShoppingCartApi.Domain.Entities;
using ShoppingCartApi.Domain.Interfaces;
using System.Collections.Generic;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Threading.Tasks;

namespace ShoppingCartApi.Infrastructure.Repositories
{
    public class InMemoryUserRepository : IUserRepository
    {
        private readonly Dictionary<int, User> _users = new Dictionary<int, User>();
        private int _nextId = 1;

        public InMemoryUserRepository(IConfiguration? configuration = null, ILogger<InMemoryUserRepository>? logger = null, IHostEnvironment? environment = null)
        {
            // Usuarios iniciales. Las contraseñas vienen de configuración (Seed__AdminPassword, Seed__TestUserPassword);
            // si no se definen, se generan aleatorias. En desarrollo se muestran una vez en el log;
            // en producción no, porque los registros se guardan y otras personas pueden leerlos.
            var showGenerated = environment?.IsProduction() != true;
            var adminPassword = ResolvePassword(configuration?["Seed:AdminPassword"], "admin", "Seed__AdminPassword", logger, showGenerated);
            var testPassword = ResolvePassword(configuration?["Seed:TestUserPassword"], "testuser", "Seed__TestUserPassword", logger, showGenerated);

            var adminUser = new User
            {
                Id = _nextId++,
                Username = "admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword)
            };
            _users.Add(adminUser.Id, adminUser);

            // Test user
            var testUser = new User
            {
                Id = _nextId++,
                Username = "testuser",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(testPassword)
            };
            _users.Add(testUser.Id, testUser);
        }

        private static string ResolvePassword(string? configured, string username, string settingName, ILogger? logger, bool showGenerated)
        {
            if (!string.IsNullOrWhiteSpace(configured))
                return configured;

            var generated = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
            if (!showGenerated)
            {
                logger?.LogWarning("{Setting} no está definido: el usuario '{User}' tiene una contraseña aleatoria que no se muestra. Defínela para poder usarlo.", settingName, username);
                return generated;
            }
            if (logger != null)
                logger.LogWarning("{Setting} no está definido. Contraseña generada para '{User}': {Password}", settingName, username, generated);
            else
                Console.WriteLine($"{settingName} no está definido. Contraseña generada para '{username}': {generated}");
            return generated;
        }

        public async Task<User?> GetByUsernameAsync(string username)
        {
            var user = _users.Values.FirstOrDefault(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
            return await Task.FromResult(user);
        }

        public async Task AddUserAsync(User user)
        {
            user.Id = _nextId++;
            _users.Add(user.Id, user);
            await Task.CompletedTask;
        }

        public async Task UpdateUserAsync(User user)
        {
            if (_users.ContainsKey(user.Id))
            {
                _users[user.Id] = user;
            }
            await Task.CompletedTask;
        }
    }
}
