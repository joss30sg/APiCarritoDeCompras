using System;

namespace ShoppingCartApi.Domain.Exceptions
{
    // 401 en el login. El mismo mensaje si el usuario no existe o si la contraseña es incorrecta,
    // para no revelar qué usuarios están registrados.
    public class InvalidCredentialsException : Exception
    {
        public InvalidCredentialsException() : base("Invalid credentials")
        {
        }
    }
}
