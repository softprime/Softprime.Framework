using System;
using System.Net.Mail;
using System.Threading.Tasks;
using Softprime.Framework.Mailer.Models;

namespace Softprime.Framework.Mailer
{
    public class SoftprimeMailer : ISoftprimeMailer
    {
        private readonly ISoftprimeMailerDispatcher _dispatcher;
        private readonly SoftprimeMailerSettings _settings;
        private readonly ITemplateRenderer _templateRenderer;

        /// <summary>
        /// Inicializa uma nova instância de <see cref="SoftprimeMailer"/> utilizando <see cref="RazorLightTemplateRenderer"/> para templates embutidos.
        /// </summary>
        /// <param name="settings">Configurações padrão de envio de e-mail.</param>
        /// <param name="dispatcher">Responsável pelo despacho da mensagem renderizada.</param>
        /// <param name="templateRootType">Tipo âncora utilizado para localizar os templates embutidos no assembly.</param>
        protected SoftprimeMailer(SoftprimeMailerSettings settings, ISoftprimeMailerDispatcher dispatcher, Type templateRootType)
            : this(settings, dispatcher, new RazorLightTemplateRenderer(templateRootType))
        {
        }

        /// <summary>
        /// Inicializa uma nova instância de <see cref="SoftprimeMailer"/> com o renderizador de templates informado.
        /// </summary>
        /// <param name="settings">Configurações padrão de envio de e-mail.</param>
        /// <param name="dispatcher">Responsável pelo despacho da mensagem renderizada.</param>
        /// <param name="templateRenderer">Renderizador responsável por transformar o template e o modelo em conteúdo HTML.</param>
        public SoftprimeMailer(SoftprimeMailerSettings settings, ISoftprimeMailerDispatcher dispatcher, ITemplateRenderer templateRenderer)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _templateRenderer = templateRenderer ?? throw new ArgumentNullException(nameof(templateRenderer));
        }

        public virtual async Task<MailerResponse> Send<T>(string templateKey, T model, string subject, string plainTextContent = null, Attachment[] attachments = null) where T : MailerModelBase
        {
            var result = await _templateRenderer.RenderAsync(templateKey, model);
            return await _dispatcher.Send(new MailAddress(_settings.DefaultFromEmail, _settings.DefaultFromName), model.To, subject, result, plainTextContent, attachments);
        }

    }
}
