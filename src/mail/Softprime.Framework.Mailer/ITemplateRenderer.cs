using System.Threading.Tasks;

namespace Softprime.Framework.Mailer
{
    /// <summary>
    /// Define um contrato para renderização de templates de e-mail.
    /// </summary>
    public interface ITemplateRenderer
    {
        /// <summary>
        /// Renderiza um template identificado pela chave informada utilizando o modelo fornecido.
        /// </summary>
        /// <typeparam name="T">Tipo do modelo de dados passado ao template.</typeparam>
        /// <param name="templateKey">Chave ou identificador do template a ser renderizado.</param>
        /// <param name="model">Instância do modelo de dados utilizado na renderização.</param>
        /// <returns>Conteúdo renderizado do template.</returns>
        Task<string> RenderAsync<T>(string templateKey, T model);
    }
}
