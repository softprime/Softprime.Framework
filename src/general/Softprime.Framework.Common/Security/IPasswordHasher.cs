namespace Softprime.Framework.Common.Security
{
    /// <summary>
    /// Contrato para geração e verificação segura de hashes de senha com suporte a rehash transparente.
    /// </summary>
    public interface IPasswordHasher
    {
        /// <summary>
        /// Gera um hash seguro para a senha em claro informada.
        /// </summary>
        /// <param name="password">Senha em claro a ser protegida.</param>
        /// <returns>Representação serializada contendo algoritmo, parâmetros, salt e hash.</returns>
        string HashPassword(string password);

        /// <summary>
        /// Verifica se a senha em claro informada corresponde ao hash armazenado.
        /// </summary>
        /// <param name="hashedPassword">Hash armazenado.</param>
        /// <param name="providedPassword">Senha em claro informada para verificação.</param>
        /// <returns>Resultado indicando falha, sucesso ou necessidade de rehash.</returns>
        PasswordVerificationResult VerifyHashedPassword(string hashedPassword, string providedPassword);
    }
}
