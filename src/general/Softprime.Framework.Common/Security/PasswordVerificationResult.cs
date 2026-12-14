namespace Softprime.Framework.Common.Security
{
    /// <summary>
    /// Resultado da verificação de uma senha em relação a um hash armazenado.
    /// </summary>
    public enum PasswordVerificationResult
    {
        /// <summary>
        /// A senha informada não corresponde ao hash armazenado ou o hash é inválido.
        /// </summary>
        Failed = 0,

        /// <summary>
        /// A senha informada é válida e o hash armazenado atende aos parâmetros atuais.
        /// </summary>
        Success = 1,

        /// <summary>
        /// A senha informada é válida, porém o hash utiliza formato ou parâmetros legados e deve ser atualizado.
        /// </summary>
        SuccessRehashNeeded = 2
    }
}
