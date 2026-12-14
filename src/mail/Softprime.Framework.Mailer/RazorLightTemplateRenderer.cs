using System;
using System.Threading.Tasks;
using RazorLight;

namespace Softprime.Framework.Mailer
{
    /// <summary>
    /// Implementação de <see cref="ITemplateRenderer"/> baseada em <see cref="RazorLightEngine"/>.
    /// </summary>
    public class RazorLightTemplateRenderer : ITemplateRenderer
    {
        private readonly RazorLightEngine _engine;

        /// <summary>
        /// Inicializa uma nova instância de <see cref="RazorLightTemplateRenderer"/> para templates embutidos a partir de um tipo âncora.
        /// </summary>
        /// <param name="templateRootType">Tipo utilizado como raiz para localizar os templates embutidos no assembly.</param>
        public RazorLightTemplateRenderer(Type templateRootType)
            : this(CreateDefaultEngine(templateRootType))
        {
        }

        /// <summary>
        /// Inicializa uma nova instância de <see cref="RazorLightTemplateRenderer"/> com uma engine <see cref="RazorLightEngine"/> configurada.
        /// </summary>
        /// <param name="engine">Instância de <see cref="RazorLightEngine"/> usada para compilação e renderização dos templates.</param>
        public RazorLightTemplateRenderer(RazorLightEngine engine)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        }

        /// <summary>
        /// Renderiza o template Razor identificado pela chave informada com o modelo fornecido.
        /// </summary>
        /// <typeparam name="T">Tipo do modelo de dados passado ao template.</typeparam>
        /// <param name="templateKey">Chave do template a ser compilado e renderizado.</param>
        /// <param name="model">Instância do modelo de dados utilizado na renderização.</param>
        /// <returns>Conteúdo HTML/textual renderizado.</returns>
        public Task<string> RenderAsync<T>(string templateKey, T model)
        {
            return _engine.CompileRenderAsync(templateKey, model);
        }

        private static RazorLightEngine CreateDefaultEngine(Type templateRootType)
        {
            if (templateRootType == null)
            {
                throw new ArgumentNullException(nameof(templateRootType));
            }

            return new RazorLightEngineBuilder()
                .UseEmbeddedResourcesProject(templateRootType)
                .SetOperatingAssembly(templateRootType.Assembly)
                .UseMemoryCachingProvider()
                .Build();
        }
    }
}
